using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SeaweedWebhook.Api.Configuration;

namespace SeaweedWebhook.Api.Middleware;

/// <summary>
/// Middleware for authenticating webhook requests using HMAC signature or API key
/// </summary>
public class WebhookAuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<WebhookAuthenticationMiddleware> _logger;
    private readonly WebhookOptions _options;

    // Paths that require authentication
    private static readonly string[] ProtectedPaths = { "/api/seaweedfs/webhook" };

    public WebhookAuthenticationMiddleware(
        RequestDelegate next,
        ILogger<WebhookAuthenticationMiddleware> logger,
        IOptions<WebhookOptions> options)
    {
        _next = next;
        _logger = logger;
        _options = options.Value;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;

        // Check if this path requires authentication
        if (!ProtectedPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        // Skip validation if disabled
        if (!_options.ValidateSignature)
        {
            _logger.LogWarning("Webhook signature validation is disabled");
            await _next(context);
            return;
        }

        // Try multiple authentication methods
        var isAuthenticated = await ValidateRequestAsync(context);

        if (!isAuthenticated)
        {
            _logger.LogWarning("Webhook authentication failed from {IP}", 
                context.Connection.RemoteIpAddress);
            
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized", message = "Invalid or missing authentication" });
            return;
        }

        await _next(context);
    }

    private async Task<bool> ValidateRequestAsync(HttpContext context)
    {
        // Method 1: Check X-Webhook-Secret header (simple API key)
        if (context.Request.Headers.TryGetValue("X-Webhook-Secret", out var secretHeader))
        {
            if (secretHeader == _options.SecretKey)
            {
                _logger.LogDebug("Authenticated via X-Webhook-Secret header");
                return true;
            }
        }

        // Method 2: Check Authorization header (Bearer token)
        if (context.Request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            var authValue = authHeader.ToString();
            if (authValue.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                var token = authValue.Substring(7);
                if (token == _options.SecretKey)
                {
                    _logger.LogDebug("Authenticated via Bearer token");
                    return true;
                }
            }
        }

        // Method 3: Check X-Hub-Signature-256 (HMAC signature like GitHub webhooks)
        if (context.Request.Headers.TryGetValue("X-Hub-Signature-256", out var signatureHeader))
        {
            return await ValidateHmacSignatureAsync(context, signatureHeader!);
        }

        // Method 4: Check X-Signature header (alternative HMAC)
        if (context.Request.Headers.TryGetValue("X-Signature", out var altSignatureHeader))
        {
            return await ValidateHmacSignatureAsync(context, altSignatureHeader!);
        }

        // Method 5: Check query parameter (for SeaweedFS which doesn't support custom headers natively)
        if (context.Request.Query.TryGetValue("secret", out var querySecret))
        {
            if (querySecret == _options.SecretKey)
            {
                _logger.LogDebug("Authenticated via query parameter");
                return true;
            }
        }

        return false;
    }

    private async Task<bool> ValidateHmacSignatureAsync(HttpContext context, string signatureHeader)
    {
        try
        {
            // Enable buffering to read the body multiple times
            context.Request.EnableBuffering();

            // Read the raw body
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
            var body = await reader.ReadToEndAsync();

            // Reset the stream position for downstream handlers
            context.Request.Body.Position = 0;

            // Parse the signature header (format: sha256=<signature>)
            var expectedSignature = signatureHeader;
            if (expectedSignature.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
            {
                expectedSignature = expectedSignature.Substring(7);
            }

            // Calculate HMAC
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_options.SecretKey));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
            var calculatedSignature = Convert.ToHexString(hash).ToLowerInvariant();

            // Constant-time comparison to prevent timing attacks
            var isValid = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(calculatedSignature),
                Encoding.UTF8.GetBytes(expectedSignature.ToLowerInvariant()));

            if (isValid)
            {
                _logger.LogDebug("Authenticated via HMAC signature");
            }

            return isValid;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating HMAC signature");
            return false;
        }
    }
}

/// <summary>
/// Extension methods for webhook authentication
/// </summary>
public static class WebhookAuthenticationExtensions
{
    /// <summary>
    /// Generate HMAC-SHA256 signature for a payload
    /// </summary>
    public static string GenerateSignature(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return $"sha256={Convert.ToHexString(hash).ToLowerInvariant()}";
    }
}
