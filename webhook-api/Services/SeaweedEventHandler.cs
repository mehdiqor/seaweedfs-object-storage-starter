using SeaweedWebhook.Api.Models;

namespace SeaweedWebhook.Api.Services;

public interface ISeaweedEventHandler
{
    Task HandleEventAsync(SeaweedFilerEvent seaweedEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Handles SeaweedFS filer events
/// </summary>
public class SeaweedEventHandler : ISeaweedEventHandler
{
    private readonly ILogger<SeaweedEventHandler> _logger;

    public SeaweedEventHandler(ILogger<SeaweedEventHandler> logger)
    {
        _logger = logger;
    }

    public async Task HandleEventAsync(SeaweedFilerEvent seaweedEvent, CancellationToken cancellationToken = default)
    {
        var eventType = seaweedEvent.GetEventType();
        var fullPath = seaweedEvent.FullPath;

        _logger.LogInformation(
            "Processing SeaweedFS event: {EventType} for {Path}",
            eventType, fullPath);

        switch (eventType)
        {
            case SeaweedEventType.Create:
                await HandleFileCreatedAsync(seaweedEvent, cancellationToken);
                break;

            case SeaweedEventType.Update:
                await HandleFileUpdatedAsync(seaweedEvent, cancellationToken);
                break;

            case SeaweedEventType.Delete:
                await HandleFileDeletedAsync(seaweedEvent, cancellationToken);
                break;

            default:
                _logger.LogWarning("Unknown event type for {Path}", fullPath);
                break;
        }
    }

    private async Task HandleFileCreatedAsync(SeaweedFilerEvent seaweedEvent, CancellationToken cancellationToken)
    {
        var entry = seaweedEvent.NewEntry;
        var attributes = entry?.Attributes ?? seaweedEvent.Attributes;

        _logger.LogInformation(
            "File created: {Path}, Size: {Size}, MimeType: {MimeType}",
            seaweedEvent.FullPath,
            attributes?.FileSize ?? 0,
            attributes?.MimeType ?? "unknown");

        // TODO: Implement your business logic here
        // Examples:
        // - Trigger image processing for uploaded images
        // - Send notifications
        // - Update database records
        // - Trigger virus scanning
        // - Generate thumbnails
        // - Index file content for search

        // Example: Check if it's an image and log accordingly
        var mimeType = attributes?.MimeType ?? string.Empty;
        if (mimeType.StartsWith("image/"))
        {
            _logger.LogInformation("Image uploaded: {Path} - could trigger thumbnail generation", 
                seaweedEvent.FullPath);
        }

        // Example: Check file extension for specific processing
        var extension = Path.GetExtension(seaweedEvent.Name)?.ToLowerInvariant();
        switch (extension)
        {
            case ".pdf":
                _logger.LogInformation("PDF uploaded: {Path} - could trigger OCR processing", 
                    seaweedEvent.FullPath);
                break;
            case ".zip":
            case ".rar":
                _logger.LogInformation("Archive uploaded: {Path} - could trigger extraction", 
                    seaweedEvent.FullPath);
                break;
            case ".mp4":
            case ".mov":
            case ".avi":
                _logger.LogInformation("Video uploaded: {Path} - could trigger transcoding", 
                    seaweedEvent.FullPath);
                break;
        }

        await Task.CompletedTask;
    }

    private async Task HandleFileUpdatedAsync(SeaweedFilerEvent seaweedEvent, CancellationToken cancellationToken)
    {
        var oldEntry = seaweedEvent.OldEntry;
        var newEntry = seaweedEvent.NewEntry;

        _logger.LogInformation(
            "File updated: {Path}, Old size: {OldSize}, New size: {NewSize}",
            seaweedEvent.FullPath,
            oldEntry?.Attributes?.FileSize ?? 0,
            newEntry?.Attributes?.FileSize ?? 0);

        // TODO: Implement your business logic here
        // Examples:
        // - Invalidate cache
        // - Update search index
        // - Version the file
        // - Notify subscribers of changes

        await Task.CompletedTask;
    }

    private async Task HandleFileDeletedAsync(SeaweedFilerEvent seaweedEvent, CancellationToken cancellationToken)
    {
        var oldEntry = seaweedEvent.OldEntry;

        _logger.LogInformation(
            "File deleted: {Path}, Size was: {Size}",
            seaweedEvent.FullPath,
            oldEntry?.Attributes?.FileSize ?? 0);

        // TODO: Implement your business logic here
        // Examples:
        // - Remove from search index
        // - Clean up related resources (thumbnails, etc.)
        // - Update database records
        // - Archive metadata
        // - Send notifications

        await Task.CompletedTask;
    }
}
