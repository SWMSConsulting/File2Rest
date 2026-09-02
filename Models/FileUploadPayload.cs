using System.Text.Json.Serialization;

namespace FileWatcherService.Models;

/// <summary>
/// Payload sent when uploading a file via POST.
/// </summary>
public class FileUploadPayload
{
    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("filePath")]
    public string FilePath { get; set; } = string.Empty;

    [JsonPropertyName("fileSize")]
    public long FileSize { get; set; }

    [JsonPropertyName("base64Content")]
    public string Base64Content { get; set; } = string.Empty;

    [JsonPropertyName("uploadedAt")]
    public string UploadedAt { get; set; } = DateTime.UtcNow.ToString("o");

    [JsonPropertyName("userName")]
    public string UserName { get; set; } = string.Empty;

    [JsonPropertyName("hostName")]
    public string HostName { get; set; } = string.Empty;

    [JsonPropertyName("sourceIdentifier")]
    public string SourceIdentifier { get; set; } = string.Empty;

    [JsonPropertyName("mimeType")]
    public string MimeType { get; set; } = "application/octet-stream";

    [JsonPropertyName("extension")]
    public string Extension { get; set; } = string.Empty;
}

/// <summary>
/// Single file entry returned by the download (GET) endpoint.
/// </summary>
public class FileEntry
{
    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("fileCategory")]
    public string FileCategory { get; set; } = string.Empty;

    [JsonPropertyName("base64Content")]
    public string Base64Content { get; set; } = string.Empty;

    [JsonPropertyName("fileSize")]
    public long? FileSize { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }
}