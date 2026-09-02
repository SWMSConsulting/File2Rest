using System.IO;
using FileWatcherService.Models;

namespace FileWatcherService.Services;

/// <summary>
/// Watches a directory for new files and uploads them via the FileUploadService.
/// Uses a debounce mechanism to wait until file writing is complete.
/// </summary>
public class DirectoryWatcherService : IDisposable
{
    private readonly FileSystemWatcher _fileSystemWatcher;
    private readonly FileUploadService _uploadService;
    private readonly ILogger _logger;
    private readonly HashSet<string> _filesBeingProcessed = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private readonly int _debounceMilliseconds;
    private readonly string _watchFolder;
    private readonly string _moveUploadedTo;
    private bool _isDisposed;

    public DirectoryWatcherService(string watchFolder, FileUploadService uploadService, ILogger logger, int debounceMilliseconds = 3000, string moveUploadedTo = "")
    {
        _uploadService = uploadService;
        _logger = logger;
        _debounceMilliseconds = debounceMilliseconds;
        _watchFolder = watchFolder;
        _moveUploadedTo = moveUploadedTo ?? string.Empty;

        _fileSystemWatcher = new FileSystemWatcher(watchFolder)
        {
            EnableRaisingEvents = true,
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
        };

        _fileSystemWatcher.Created += OnFileCreated;
        _fileSystemWatcher.Changed += OnFileChanged;
        _fileSystemWatcher.Error += OnWatcherError;

        _logger.Info($"Directory watcher started for: {watchFolder}");
    }

    private async void OnFileCreated(object sender, FileSystemEventArgs e)
    {
        if (_isDisposed) return;
        await DebounceAndUpload(e.FullPath, "Created");
    }

    private async void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        if (_isDisposed) return;
        // FileChanged fires multiple times during write; debounce handles this
        await DebounceAndUpload(e.FullPath, "Changed");
    }

    private async Task DebounceAndUpload(string filePath, string eventType)
    {
        lock (_lock)
        {
            if (_filesBeingProcessed.Contains(filePath))
                return;
            _filesBeingProcessed.Add(filePath);
        }

        try
        {
            _logger.Debug($"[{eventType}] Debouncing file: {filePath} for {_debounceMilliseconds}ms");

            // Wait for file to be fully written
            await Task.Delay(_debounceMilliseconds);

            // Verify file still exists and is not locked
            if (!File.Exists(filePath))
            {
                _logger.Debug($"File no longer exists after debounce: {filePath}");
                return;
            }

            try
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    // If we can open it exclusively for read, it's fully written
                }

                var uploaded = await _uploadService.UploadFileAsync(filePath);
                if (uploaded && !string.IsNullOrEmpty(_moveUploadedTo))
                {
                    try
                    {
                        var destFolder = Path.IsPathRooted(_moveUploadedTo) ? _moveUploadedTo : Path.Combine(_watchFolder, _moveUploadedTo);
                        Directory.CreateDirectory(destFolder);

                        var destPath = Path.Combine(destFolder, Path.GetFileName(filePath));
                        if (File.Exists(destPath))
                        {
                            var ext = Path.GetExtension(destPath);
                            var name = Path.GetFileNameWithoutExtension(destPath);
                            var ts = DateTime.Now.ToString("yyyyMMddHHmmssfff");
                            destPath = Path.Combine(destFolder, $"{name}_{ts}{ext}");
                        }

                        File.Move(filePath, destPath);
                        _logger.Info($"Moved uploaded file '{Path.GetFileName(filePath)}' -> {destPath}");
                    }
                    catch (Exception ex)
                    {
                        _logger.Error($"Failed to move uploaded file '{filePath}': {ex.Message}");
                    }
                }
            }
            catch (IOException)
            {
                _logger.Warn($"File still in use, will retry on next change event: {filePath}");
            }
        }
        finally
        {
            lock (_lock)
            {
                _filesBeingProcessed.Remove(filePath);
            }
        }
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        var exception = e.GetException();
        if (exception != null)
        {
            _logger.Error($"FileSystemWatcher error: {exception.Message}");
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _fileSystemWatcher.EnableRaisingEvents = false;
        _fileSystemWatcher.Created -= OnFileCreated;
        _fileSystemWatcher.Changed -= OnFileChanged;
        _fileSystemWatcher.Error -= OnWatcherError;
        _fileSystemWatcher.Dispose();
        _logger.Info("Directory watcher disposed.");
    }
}