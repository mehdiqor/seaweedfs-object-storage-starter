using System.Text.Json.Serialization;

namespace SeaweedWebhook.Api.Models;

/// <summary>
/// Represents a SeaweedFS filer notification event
/// </summary>
public class SeaweedFilerEvent
{
    /// <summary>
    /// The directory path where the event occurred
    /// </summary>
    [JsonPropertyName("directory")]
    public string Directory { get; set; } = string.Empty;

    /// <summary>
    /// The name of the file
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Indicates if this is a directory
    /// </summary>
    [JsonPropertyName("isDirectory")]
    public bool IsDirectory { get; set; }

    /// <summary>
    /// Event type: "create", "update", "delete"
    /// </summary>
    [JsonPropertyName("eventType")]
    public string? EventType { get; set; }

    /// <summary>
    /// Old entry (for update/delete events)
    /// </summary>
    [JsonPropertyName("oldEntry")]
    public SeaweedEntry? OldEntry { get; set; }

    /// <summary>
    /// New entry (for create/update events)
    /// </summary>
    [JsonPropertyName("newEntry")]
    public SeaweedEntry? NewEntry { get; set; }

    /// <summary>
    /// Array of file chunks (for direct event format)
    /// </summary>
    [JsonPropertyName("chunks")]
    public List<SeaweedChunk>? Chunks { get; set; }

    /// <summary>
    /// File attributes
    /// </summary>
    [JsonPropertyName("attributes")]
    public SeaweedAttributes? Attributes { get; set; }

    /// <summary>
    /// Get the full file path
    /// </summary>
    public string FullPath => Path.Combine(Directory, Name).Replace("\\", "/");

    /// <summary>
    /// Determine the operation type from the event
    /// </summary>
    public SeaweedEventType GetEventType()
    {
        if (!string.IsNullOrEmpty(EventType))
        {
            return EventType.ToLowerInvariant() switch
            {
                "create" => SeaweedEventType.Create,
                "update" => SeaweedEventType.Update,
                "delete" => SeaweedEventType.Delete,
                _ => SeaweedEventType.Unknown
            };
        }

        // Infer from old/new entry presence
        if (OldEntry == null && NewEntry != null)
            return SeaweedEventType.Create;
        if (OldEntry != null && NewEntry != null)
            return SeaweedEventType.Update;
        if (OldEntry != null && NewEntry == null)
            return SeaweedEventType.Delete;

        return SeaweedEventType.Unknown;
    }
}

public class SeaweedEntry
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("isDirectory")]
    public bool IsDirectory { get; set; }

    [JsonPropertyName("chunks")]
    public List<SeaweedChunk>? Chunks { get; set; }

    [JsonPropertyName("attributes")]
    public SeaweedAttributes? Attributes { get; set; }

    [JsonPropertyName("extended")]
    public Dictionary<string, string>? Extended { get; set; }
}

public class SeaweedChunk
{
    [JsonPropertyName("file_id")]
    public string FileId { get; set; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("mtime")]
    public long ModifiedTime { get; set; }

    [JsonPropertyName("e_tag")]
    public string? ETag { get; set; }

    [JsonPropertyName("fid")]
    public SeaweedFileId? Fid { get; set; }

    [JsonPropertyName("offset")]
    public long Offset { get; set; }

    [JsonPropertyName("is_compressed")]
    public bool IsCompressed { get; set; }
}

public class SeaweedFileId
{
    [JsonPropertyName("volume_id")]
    public int VolumeId { get; set; }

    [JsonPropertyName("file_key")]
    public long FileKey { get; set; }

    [JsonPropertyName("cookie")]
    public long Cookie { get; set; }
}

public class SeaweedAttributes
{
    [JsonPropertyName("mtime")]
    public long ModifiedTime { get; set; }

    [JsonPropertyName("crtime")]
    public long CreatedTime { get; set; }

    [JsonPropertyName("mode")]
    public int Mode { get; set; }

    [JsonPropertyName("uid")]
    public int Uid { get; set; }

    [JsonPropertyName("gid")]
    public int Gid { get; set; }

    [JsonPropertyName("mime")]
    public string? MimeType { get; set; }

    [JsonPropertyName("replication")]
    public string? Replication { get; set; }

    [JsonPropertyName("collection")]
    public string? Collection { get; set; }

    [JsonPropertyName("ttlSec")]
    public int TtlSeconds { get; set; }

    [JsonPropertyName("userName")]
    public string? UserName { get; set; }

    [JsonPropertyName("groupName")]
    public string[]? GroupNames { get; set; }

    [JsonPropertyName("fileSize")]
    public long FileSize { get; set; }

    [JsonPropertyName("md5")]
    public string? Md5 { get; set; }

    public DateTime GetModifiedDateTime() =>
        DateTimeOffset.FromUnixTimeSeconds(ModifiedTime).DateTime;

    public DateTime GetCreatedDateTime() =>
        DateTimeOffset.FromUnixTimeSeconds(CreatedTime).DateTime;
}

public enum SeaweedEventType
{
    Unknown,
    Create,
    Update,
    Delete
}

/// <summary>
/// Response model for webhook endpoints
/// </summary>
public class WebhookResponse
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? EventId { get; set; }
}
