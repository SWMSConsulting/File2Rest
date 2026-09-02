using System.Net.Http.Json;
using System.Text.Json;
using FileWatcherService.Models;

namespace FileWatcherService.Services;

/// <summary>
/// Handles uploading files to the configured REST endpoint.
/// </summary>
public class FileUploadService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly AppSettings _settings;
    private readonly ILogger _logger;
    private readonly string _uploadEndpoint;

    public FileUploadService(HttpClient httpClient, AppSettings settings, ILogger logger)
    {
        _httpClient = httpClient;
        _settings = settings;
        _logger = logger;
        _uploadEndpoint = settings.UploadEndpoint;
    }

    public async Task<bool> UploadFileAsync(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                _logger.Warn($"File not found: {filePath}");
                return false;
            }

            var fileBytes = await File.ReadAllBytesAsync(filePath);
            var base64Content = Convert.ToBase64String(fileBytes);
            var extension = Path.GetExtension(filePath);

            var payload = new FileUploadPayload
            {
                FileName = Path.GetFileName(filePath),
                FilePath = filePath,
                FileSize = fileBytes.Length,
                Base64Content = base64Content,
                UploadedAt = DateTime.UtcNow.ToString("o"),
                UserName = _settings.UserName,
                HostName = _settings.HostName,
                SourceIdentifier = _settings.SourceIdentifier,
                MimeType = GetMimeType(extension),
                Extension = extension
            };

            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            _logger.Info($"Uploading file: {payload.FileName} ({fileBytes.Length} bytes) to {_uploadEndpoint}");

            var response = await _httpClient.PostAsync(_uploadEndpoint, content);

            if (response.IsSuccessStatusCode)
            {
                _logger.Info($"Successfully uploaded: {payload.FileName}");
                return true;
            }
            else
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                _logger.Error($"Upload failed for {payload.FileName}. Status: {response.StatusCode}, Body: {errorBody}");
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Exception while uploading {filePath}: {ex.Message}");
            return false;
        }
    }

    private static string GetMimeType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".txt" => "text/plain",
            ".csv" => "text/csv",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "application/octet-stream"
        };
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}