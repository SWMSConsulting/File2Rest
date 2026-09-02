using CommandLine;

namespace FileWatcherService.Models;

/// <summary>
/// Command-line options parsed by CommandLineParser.
/// </summary>
public class CliOptions
{
    [Option('w', "watch-folder", Required = false, HelpText = "Directory to watch for new files to upload.")]
    public string? WatchFolder { get; set; }

    [Option('u', "upload-endpoint", Required = false, HelpText = "REST endpoint to POST new files to.")]
    public string? UploadEndpoint { get; set; }

    [Option('d', "download-endpoint", Required = false, HelpText = "REST endpoint to GET files for download.")]
    public string? DownloadEndpoint { get; set; }

    [Option('i', "import-folder", Required = false, HelpText = "Directory to save downloaded files to.")]
    public string? ImportFolder { get; set; }

    [Option('a', "auth-mode", Required = false, Default = AuthMode.None, HelpText = "Authentication mode: None, ApiKey, Header, Basic.")]
    public AuthMode AuthMode { get; set; }

    [Option('k', "api-key", Required = false, Default = null, HelpText = "API key value (used when auth-mode is ApiKey).")]
    public string? ApiKey { get; set; }

    [Option("api-key-name", Required = false, Default = "X-API-Key", HelpText = "Header name for the API key. Default: X-API-Key")]
    public string ApiKeyName { get; set; } = "X-API-Key";

    [Option("header-name", Required = false, Default = null, HelpText = "Custom header name (used when auth-mode is Header).")]
    public string? CustomHeaderName { get; set; }

    [Option("header-value", Required = false, Default = null, HelpText = "Custom header value (used when auth-mode is Header).")]
    public string? CustomHeaderValue { get; set; }

    [Option("basic-user", Required = false, Default = null, HelpText = "Username for Basic authentication.")]
    public string? BasicUsername { get; set; }

    [Option("basic-pass", Required = false, Default = null, HelpText = "Password for Basic authentication.")]
    public string? BasicPassword { get; set; }

    [Option('c', "cron", Required = false, Default = "0 */5 * * * ?", HelpText = "Cron expression for download polling. Default: every 5 minutes.")]
    public string CronExpression { get; set; } = "0 */5 * * * ?";

    [Option('p', "polling-interval", Required = false, Default = 300, HelpText = "Polling interval in seconds (alternative to cron). Default: 300.")]
    public int PollingIntervalSeconds { get; set; }

    [Option("category-path", Required = false, HelpText = "Mapping of file category to import path in the form 'category=path'. Can be specified multiple times.")]
    public IEnumerable<string>? CategoryPaths { get; set; }

    [Option("move-uploaded-to", Required = false, HelpText = "Move successfully uploaded files to this folder. If relative, treated as a subfolder of the watch folder.")]
    public string? MoveUploadedTo { get; set; }

    [Option('s', "source-id", Required = false, Default = null, HelpText = "Optional source identifier included in upload metadata.")]
    public string? SourceIdentifier { get; set; }

    [Option('v', "verbose", Required = false, Default = false, HelpText = "Enable verbose/debug output.")]
    public bool Verbose { get; set; }

    [Option("skip-tls-verify", Required = false, Default = false, HelpText = "Skip TLS certificate validation (self-signed certs).")]
    public bool SkipTlsVerify { get; set; }
}

/// <summary>
/// Application configuration built from CLI options.
/// </summary>
public class AppSettings
{
    public string WatchFolder { get; set; } = string.Empty;
    public string UploadEndpoint { get; set; } = string.Empty;
    public string DownloadEndpoint { get; set; } = string.Empty;
    public string ImportFolder { get; set; } = string.Empty;
    // Mapping from file category to folder path. Values may be absolute or relative to ImportFolder.
    public Dictionary<string, string> CategoryImportFolders { get; set; } = new();
    // Optional folder to move successfully uploaded files to. If empty, files are left in place.
    public string MoveUploadedTo { get; set; } = string.Empty;
    public AuthMode AuthMode { get; set; } = AuthMode.None;
    public string ApiKey { get; set; } = string.Empty;
    public string ApiKeyName { get; set; } = "X-API-Key";
    public string CustomHeaderName { get; set; } = string.Empty;
    public string CustomHeaderValue { get; set; } = string.Empty;
    public string BasicUsername { get; set; } = string.Empty;
    public string BasicPassword { get; set; } = string.Empty;
    public string CronExpression { get; set; } = "0 */5 * * *";
    public int PollingIntervalSeconds { get; set; } = 300;
    public string UserName { get; set; } = Environment.UserName;
    public string HostName { get; set; } = Environment.MachineName;
    public string SourceIdentifier { get; set; } = string.Empty;
    public bool SkipTlsVerify { get; set; } = false;
}

public enum AuthMode
{
    None = 0,
    ApiKey = 1,
    Header = 2,
    Basic = 3
}