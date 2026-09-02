using System.Text.Json;
using FileWatcherService.Models;

namespace FileWatcherService.Services;

/// <summary>
/// Downloads files from a GET endpoint and saves them to the import folder.
/// </summary>
public class FileDownloadService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly AppSettings _settings;
    private readonly ILogger _logger;
    private readonly string _downloadEndpoint;
    private readonly string _importFolder;
    private readonly IReadOnlyDictionary<string, string> _categoryFolders;

    public FileDownloadService(HttpClient httpClient, AppSettings settings, ILogger logger)
    {
        _httpClient = httpClient;
        _settings = settings;
        _logger = logger;
        _downloadEndpoint = settings.DownloadEndpoint;
        _importFolder = settings.ImportFolder;
        _categoryFolders = settings.CategoryImportFolders ?? new Dictionary<string, string>();
    }

    public async Task PollAndDownloadFilesAsync()
    {
        try
        {
            _logger.Info($"Polling download endpoint: {_downloadEndpoint}");

            var response = await _httpClient.GetAsync(_downloadEndpoint);

            if (!response.IsSuccessStatusCode)
            {
                _logger.Warn($"Download endpoint returned status: {response.StatusCode}");
                return;
            }

            var responseContent = await response.Content.ReadAsStringAsync();

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var fileEntries = JsonSerializer.Deserialize<List<FileEntry>>(responseContent, options);

            if (fileEntries == null || fileEntries.Count == 0)
            {
                _logger.Info("No files to download.");
                return;
            }

            _logger.Info($"Received {fileEntries.Count} file(s) to download.");

            // Ensure import folder exists
            Directory.CreateDirectory(_importFolder);

            int successCount = 0;
            int failCount = 0;

            foreach (var entry in fileEntries)
            {
                try
                {
                    if (string.IsNullOrEmpty(entry.FileName))
                    {
                        _logger.Warn("Skipping file entry with missing fileName.");
                        failCount++;
                        continue;
                    }

                    if (string.IsNullOrEmpty(entry.Base64Content))
                    {
                        _logger.Warn($"Skipping file '{entry.FileName}' with missing base64Content.");
                        failCount++;
                        continue;
                    }

                    var fileBytes = Convert.FromBase64String(entry.Base64Content);

                    // Determine destination folder based on file category mapping (if any)
                    var destFolder = _importFolder;
                    if (!string.IsNullOrEmpty(entry.FileCategory))
                    {
                        if (_categoryFolders.TryGetValue(entry.FileCategory, out var mappedPath) && !string.IsNullOrEmpty(mappedPath))
                        {
                            // If mapping is absolute use it, otherwise treat as relative to base import folder
                            destFolder = Path.IsPathRooted(mappedPath) ? mappedPath : Path.Combine(_importFolder, mappedPath);
                        }
                        else
                        {
                            // If no explicit mapping provided, create a subfolder named after the category
                            destFolder = Path.Combine(_importFolder, entry.FileCategory);
                        }
                    }
                    Directory.CreateDirectory(destFolder);

                    var destinationPath = Path.Combine(destFolder, entry.FileName);

                    // Handle duplicate filenames by appending timestamp
                    if (File.Exists(destinationPath))
                    {
                        var extension = Path.GetExtension(entry.FileName);
                        var nameWithoutExt = Path.GetFileNameWithoutExtension(entry.FileName);
                        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmssfff");
                        var uniqueName = $"{nameWithoutExt}_{timestamp}{extension}";
                        destinationPath = Path.Combine(destFolder, uniqueName);
                        _logger.Warn($"File '{entry.FileName}' already exists, saving as '{Path.GetFileName(destinationPath)}'");
                    }

                    await File.WriteAllBytesAsync(destinationPath, fileBytes);
                    _logger.Info($"Downloaded: {entry.FileName} ({fileBytes.Length} bytes) -> {destinationPath}");
                    successCount++;
                }
                catch (Exception ex)
                {
                    _logger.Error($"Failed to save file '{entry.FileName}': {ex.Message}");
                    failCount++;
                }
            }

            _logger.Info($"Download complete. Success: {successCount}, Failed: {failCount}");
        }
        catch (JsonException ex)
        {
            _logger.Error($"Failed to parse JSON response: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.Error($"Exception during file download: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}