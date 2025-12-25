using Microsoft.AspNetCore.Mvc;
using SeaweedWebhook.Api.Models;
using SeaweedWebhook.Api.Services;

namespace SeaweedWebhook.Api.Controllers;

[ApiController]
[Route("api/seaweedfs")]
public class SeaweedFsWebhookController : ControllerBase
{
    private readonly ILogger<SeaweedFsWebhookController> _logger;
    private readonly ISeaweedEventHandler _eventHandler;
    private readonly IRabbitMQService _rabbitMQService;

    public SeaweedFsWebhookController(
        ILogger<SeaweedFsWebhookController> logger,
        ISeaweedEventHandler eventHandler,
        IRabbitMQService rabbitMQService)
    {
        _logger = logger;
        _eventHandler = eventHandler;
        _rabbitMQService = rabbitMQService;
    }

    /// <summary>
    /// Receives webhook notifications from SeaweedFS filer
    /// This endpoint is called by SeaweedFS when files are created, updated, or deleted
    /// </summary>
    /// <remarks>
    /// SeaweedFS sends notifications in the following format:
    /// - directory: The parent directory path
    /// - name: The file name
    /// - oldEntry: Previous state (for updates and deletes)
    /// - newEntry: New state (for creates and updates)
    /// 
    /// Authentication: Requires X-Webhook-Secret header or ?secret= query parameter
    /// </remarks>
    [HttpPost("webhook")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(WebhookResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> HandleWebhook(
        [FromBody] SeaweedFilerEvent seaweedEvent,
        CancellationToken cancellationToken)
    {
        var eventId = Guid.NewGuid().ToString("N");

        _logger.LogInformation(
            "Received webhook event {EventId}: {EventType} for {Directory}/{Name}",
            eventId,
            seaweedEvent.GetEventType(),
            seaweedEvent.Directory,
            seaweedEvent.Name);

        try
        {
            // Option 1: Process synchronously (simple, but blocks)
            await _eventHandler.HandleEventAsync(seaweedEvent, cancellationToken);

            // Option 2: Also publish to RabbitMQ for async processing
            // This allows other services to also consume the events
            await _rabbitMQService.PublishEventAsync(seaweedEvent, cancellationToken);

            return Ok(new WebhookResponse
            {
                Success = true,
                Message = "Event processed successfully",
                EventId = eventId
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing webhook event {EventId}", eventId);

            return StatusCode(500, new WebhookResponse
            {
                Success = false,
                Message = "Internal server error",
                EventId = eventId
            });
        }
    }

    /// <summary>
    /// Receives batch webhook notifications from SeaweedFS
    /// Some configurations may send multiple events at once
    /// </summary>
    [HttpPost("webhook/batch")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(WebhookResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> HandleBatchWebhook(
        [FromBody] List<SeaweedFilerEvent> events,
        CancellationToken cancellationToken)
    {
        var batchId = Guid.NewGuid().ToString("N");
        
        _logger.LogInformation(
            "Received batch webhook {BatchId} with {Count} events",
            batchId, events.Count);

        var processedCount = 0;
        var failedCount = 0;

        foreach (var seaweedEvent in events)
        {
            try
            {
                await _eventHandler.HandleEventAsync(seaweedEvent, cancellationToken);
                await _rabbitMQService.PublishEventAsync(seaweedEvent, cancellationToken);
                processedCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing event in batch {BatchId} for {Path}",
                    batchId, seaweedEvent.FullPath);
                failedCount++;
            }
        }

        return Ok(new WebhookResponse
        {
            Success = failedCount == 0,
            Message = $"Processed {processedCount}/{events.Count} events ({failedCount} failed)",
            EventId = batchId
        });
    }

    /// <summary>
    /// Health check endpoint for the webhook service
    /// SeaweedFS can use this to verify the webhook endpoint is available
    /// </summary>
    [HttpGet("webhook/health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult HealthCheck()
    {
        return Ok(new { status = "healthy", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Test endpoint to verify webhook authentication
    /// Returns information about the authenticated request
    /// </summary>
    [HttpPost("webhook/test")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult TestAuthentication()
    {
        return Ok(new
        {
            authenticated = true,
            timestamp = DateTime.UtcNow,
            remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString(),
            headers = Request.Headers
                .Where(h => !h.Key.StartsWith("X-Webhook-Secret", StringComparison.OrdinalIgnoreCase) 
                         && !h.Key.StartsWith("Authorization", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(h => h.Key, h => h.Value.ToString())
        });
    }
}
