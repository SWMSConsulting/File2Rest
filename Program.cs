using System.Net;
using System.Net.Http;
using FileWatcherService.Jobs;
using FileWatcherService.Models;
using FileWatcherService.Services;
using Quartz;
using Quartz.Impl;
using CommandLine;

namespace FileWatcherService;

/// <summary>
/// File2Rest - Cross-platform file watcher and REST sync console application.
/// Watches a directory, uploads new files via POST, and periodically polls a GET endpoint for downloads.
/// </summary>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        // Parse command line arguments using CommandLineParser
        var parserResult = Parser.Default.ParseArguments<CliOptions>(args);

        return await parserResult.MapResult(
            (CliOptions options) => RunAsync(options),
            (errors) =>
            {
                foreach (var error in errors)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[ERROR] {error.Tag}: {error.ToString()}");
                    Console.ResetColor();
                }
                return Task.FromResult(1);
            }
        );
    }

    private static async Task<int> RunAsync(CliOptions options)
    {
        var logger = new ConsoleLogger(options.Verbose);

        Console.WriteLine("================================================");
        Console.WriteLine("  File2Rest - File Watcher & REST Sync Service");
        Console.WriteLine("================================================");

        // Build AppSettings from CLI options
        var settings = new AppSettings
        {
            WatchFolder = options.WatchFolder ?? string.Empty,
            UploadEndpoint = options.UploadEndpoint ?? string.Empty,
            DownloadEndpoint = options.DownloadEndpoint ?? string.Empty,
            ImportFolder = options.ImportFolder ?? string.Empty,
            AuthMode = options.AuthMode,
            ApiKey = options.ApiKey ?? string.Empty,
            ApiKeyName = options.ApiKeyName ?? "X-API-Key",
            CustomHeaderName = options.CustomHeaderName ?? string.Empty,
            CustomHeaderValue = options.CustomHeaderValue ?? string.Empty,
            BasicUsername = options.BasicUsername ?? string.Empty,
            BasicPassword = options.BasicPassword ?? string.Empty,
            CronExpression = options.CronExpression ?? "0 */5 * * * ?",
            PollingIntervalSeconds = options.PollingIntervalSeconds,
            SourceIdentifier = options.SourceIdentifier ?? string.Empty,
            SkipTlsVerify = options.SkipTlsVerify
        };

        // Move uploaded files option
        settings.MoveUploadedTo = options.MoveUploadedTo ?? string.Empty;

        // Parse category=path mappings from CLI into settings.CategoryImportFolders
        if (options.CategoryPaths != null)
        {
            foreach (var mapping in options.CategoryPaths)
            {
                if (string.IsNullOrWhiteSpace(mapping))
                    continue;

                var idx = mapping.IndexOf('=');
                if (idx <= 0 || idx == mapping.Length - 1)
                {
                    logger.Warn($"Invalid category-path mapping: '{mapping}'. Expected format 'category=path'.");
                    continue;
                }

                var category = mapping.Substring(0, idx).Trim();
                var path = mapping.Substring(idx + 1).Trim();
                if (string.IsNullOrEmpty(category) || string.IsNullOrEmpty(path))
                {
                    logger.Warn($"Invalid category-path mapping: '{mapping}'. Category or path empty.");
                    continue;
                }

                settings.CategoryImportFolders[category] = path;
            }
        }

        // Validate required options
        if (string.IsNullOrEmpty(settings.WatchFolder) && string.IsNullOrEmpty(settings.DownloadEndpoint))
        {
            logger.Error("At least one of --watch-folder or --download-endpoint is required.");
            DisplayHelp();
            return 1;
        }

        if (!string.IsNullOrEmpty(settings.WatchFolder) && string.IsNullOrEmpty(settings.UploadEndpoint))
        {
            logger.Error("--upload-endpoint is required when --watch-folder is specified.");
            return 1;
        }

        if (!string.IsNullOrEmpty(settings.DownloadEndpoint) && string.IsNullOrEmpty(settings.ImportFolder))
        {
            logger.Error("--import-folder is required when --download-endpoint is specified.");
            return 1;
        }

        // Validate watch folder exists
        if (!string.IsNullOrEmpty(settings.WatchFolder) && !Directory.Exists(settings.WatchFolder))
        {
            logger.Error($"Watch folder does not exist: {settings.WatchFolder}");
            return 1;
        }

        // Determine cron expression from polling interval if default
        string cronExpr = settings.CronExpression;
        if (cronExpr == "0 */5 * * * ?" && settings.PollingIntervalSeconds != 300)
        {
            // Convert polling interval to a simple cron expression (seconds-based)
            cronExpr = $"*/{settings.PollingIntervalSeconds} * * * * ?";
        }

        logger.Info($"Configuration:");
        logger.Info($"  Watch Folder:      {settings.WatchFolder}");
        logger.Info($"  Upload Endpoint:   {settings.UploadEndpoint}");
        logger.Info($"  Download Endpoint: {settings.DownloadEndpoint}");
        logger.Info($"  Import Folder:     {settings.ImportFolder}");
        if (settings.CategoryImportFolders != null && settings.CategoryImportFolders.Count > 0)
        {
            logger.Info("  Category mappings:");
            foreach (var kv in settings.CategoryImportFolders)
            {
                logger.Info($"    {kv.Key} => {kv.Value}");
            }
        }
        logger.Info($"  Auth Mode:         {settings.AuthMode}");
        logger.Info($"  Cron Expression:   {cronExpr}");
        logger.Info($"  Source ID:         {settings.SourceIdentifier}");
        logger.Info($"  Skip TLS Verify:   {settings.SkipTlsVerify}");

        // Create HTTP handler with optional TLS skip
        var httpClientHandler = new HttpClientHandler();
        if (settings.SkipTlsVerify)
        {
#if !NETCOREAPP3_0_OR_GREATER
            httpClientHandler.ServerCertificateCustomValidationCallback =
                (message, cert, chain, errors) => true;
#else
            httpClientHandler.ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
#endif
        }

        // --- Setup Upload Service & Directory Watcher ---
        DirectoryWatcherService? directoryWatcher = null;
        FileUploadService? uploadService = null;

        if (!string.IsNullOrEmpty(settings.WatchFolder))
        {
            var uploadHttpClient = new HttpClient(httpClientHandler)
            {
                BaseAddress = new Uri(settings.UploadEndpoint),
                Timeout = TimeSpan.FromMinutes(5)
            };

            // Apply authentication
            if (settings.AuthMode != AuthMode.None)
            {
                // We apply auth per-request, not as default headers, to support different endpoints
                AuthHandler.ApplyAuth(uploadHttpClient, settings);
            }

            uploadService = new FileUploadService(uploadHttpClient, settings, logger);
            directoryWatcher = new DirectoryWatcherService(settings.WatchFolder, uploadService, logger, moveUploadedTo: settings.MoveUploadedTo);
        }

        // --- Setup Download Service & Quartz Scheduler ---
        IScheduler? scheduler = null;
        FileDownloadService? downloadService = null;

        if (!string.IsNullOrEmpty(settings.DownloadEndpoint))
        {
            var downloadHttpClient = new HttpClient()
            {
                BaseAddress = new Uri(settings.DownloadEndpoint),
                Timeout = TimeSpan.FromMinutes(5)
            };

            if (settings.SkipTlsVerify)
            {
                downloadHttpClient = new HttpClient(new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                })
                {
                    Timeout = TimeSpan.FromMinutes(5)
                };
            }

            // Apply authentication
            if (settings.AuthMode != AuthMode.None)
            {
                AuthHandler.ApplyAuth(downloadHttpClient, settings);
            }

            downloadService = new FileDownloadService(downloadHttpClient, settings, logger);

            // Setup Quartz.NET scheduler
            var schedulerFactory = new StdSchedulerFactory();
            scheduler = await schedulerFactory.GetScheduler();
            await scheduler.Start();

            var job = JobBuilder.Create<DownloadPollJob>()
                .WithIdentity("DownloadPollJob", "FileDownloadGroup")
                .Build();

            // Store services in job data map for dependency injection
            job.JobDataMap["DownloadService"] = downloadService;
            job.JobDataMap["Logger"] = logger;

            var trigger = TriggerBuilder.Create()
                .WithIdentity("DownloadPollTrigger", "FileDownloadGroup")
                .WithCronSchedule(cronExpr, x => x.WithMisfireHandlingInstructionDoNothing())
                .Build();

            await scheduler.ScheduleJob(job, trigger);
            logger.Info($"Quartz scheduler started. Next trigger: {trigger.GetNextFireTimeUtc()}");

            // Also run immediately on start
            logger.Info("Running initial download poll...");
            await downloadService.PollAndDownloadFilesAsync();
        }

        logger.Info("File2Rest service is running. Press Ctrl+C to stop.");

        // Wait for cancellation
        var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (sender, e) =>
        {
            e.Cancel = true;
            logger.Info("Received shutdown signal. Stopping services...");
            cts.Cancel();
        };

        try
        {
            await Task.Delay(int.MaxValue, cts.Token);
        }
        catch (TaskCanceledException)
        {
            // Expected on cancellation
        }
        finally
        {
            // Cleanup
            if (scheduler != null)
            {
                try
                {
                    await scheduler.Shutdown(false);
                    logger.Info("Quartz scheduler stopped.");
                }
                catch (Exception ex)
                {
                    logger.Error($"Error stopping scheduler: {ex.Message}");
                }
            }

            directoryWatcher?.Dispose();
            uploadService?.Dispose();
            downloadService?.Dispose();

            logger.Info("File2Rest service stopped.");
        }

        return 0;
    }

    private static void DisplayHelp()
    {
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  FileWatcherService [options]");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  -w, --watch-folder        Directory to watch for new files (required for upload)");
        Console.WriteLine("  -u, --upload-endpoint     REST endpoint to POST new files to");
        Console.WriteLine("  -d, --download-endpoint   REST endpoint to GET files for download");
        Console.WriteLine("  -i, --import-folder       Directory to save downloaded files to");
        Console.WriteLine("  -a, --auth-mode           Authentication mode: None, ApiKey, Header, Basic");
        Console.WriteLine("  -k, --api-key             API key value (for ApiKey auth mode)");
        Console.WriteLine("      --api-key-name        Header name for API key (default: X-API-Key)");
        Console.WriteLine("      --header-name         Custom header name (for Header auth mode)");
        Console.WriteLine("      --header-value        Custom header value (for Header auth mode)");
        Console.WriteLine("      --basic-user          Username for Basic authentication");
        Console.WriteLine("      --basic-pass          Password for Basic authentication");
        Console.WriteLine("  -c, --cron                Cron expression for download polling");
        Console.WriteLine("  -p, --polling-interval    Polling interval in seconds (default: 300)");
        Console.WriteLine("  -s, --source-id           Source identifier for upload metadata");
        Console.WriteLine("  -v, --verbose             Enable verbose/debug output");
        Console.WriteLine("      --skip-tls-verify     Skip TLS certificate validation");
        Console.WriteLine("  -h, --help                Show help information");
        Console.WriteLine();
        Console.WriteLine("Examples:");
        Console.WriteLine("  # Watch folder and upload files with API key auth:");
        Console.WriteLine("  FileWatcherService -w /path/to/watch -u https://api.example.com/upload -a ApiKey -k my-secret-key");
        Console.WriteLine();
        Console.WriteLine("  # Poll for downloads with Basic auth:");
        Console.WriteLine("  FileWatcherService -d https://api.example.com/files -i /path/to/import --basic-user admin --basic-pass secret");
        Console.WriteLine();
        Console.WriteLine("  # Both upload and download with custom polling interval:");
        Console.WriteLine("  FileWatcherService -w /watch -u https://api.example.com/upload -d https://api.example.com/files -i /import -p 60 -a Basic --basic-user user --basic-pass pass");
    }
}