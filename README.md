# File2Rest

Cross-platform .NET 8.0 LTS console application that watches a directory for new files, uploads them via REST, and periodically polls a GET endpoint for file downloads.

## Features

- **Directory Watching**: Monitors a specified folder for new files using `FileSystemWatcher`
- **File Upload**: Sends files as Base64-encoded JSON payloads to a REST endpoint
- **Scheduled Downloads**: Uses Quartz.NET to periodically poll a GET endpoint for files to download
- **Multiple Auth Modes**: Supports API Key, Custom Header, and Basic authentication
- **Cross-Platform**: Runs on both Windows and Linux
- **Flexible Scheduling**: Configurable cron expressions or polling intervals

## Prerequisites

- [.NET 8.0 Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (for runtime deployment)
- Or build from source with [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

## Building

```bash
dotnet restore
dotnet build -c Release
```

### Self-Contained Publish

For deployment on machines without .NET installed:

```bash
# Windows x64
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish-win

# Linux x64
dotnet publish -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o publish-linux

# macOS ARM64
dotnet publish -c Release -r osx-arm64 --self-contained -p:PublishSingleFile=true -o publish-mac
```

## Usage

```bash
dotnet run -- [options]
# or
./FileWatcherService [options]
```

### Options

| Short | Long | Description |
|-------|------|-------------|
| `-u` | `--upload-endpoint` | REST endpoint to POST new files to |
| `-w` | `--watch-folder` | Directory to watch for new files to upload |
| | `--move-uploaded-to` | Move successfully uploaded files to this folder. If relative, treated as a subfolder of the watch folder. |
| `-d` | `--download-endpoint` | REST endpoint to GET files for download |
| `-i` | `--import-folder` | Directory to save downloaded files to |
| | `--category-path` | Mapping of file category to import path in the form `category=path`. Can be specified multiple times. If relative, treated as a subfolder of the import folder. |
| `-a` | `--auth-mode` | Authentication mode: `None`, `ApiKey`, `Header`, `Basic` |
| `-k` | `--api-key` | API key value (for ApiKey auth mode) |
| | `--api-key-name` | Header name for API key (default: `X-API-Key`) |
| | `--header-name` | Custom header name (for Header auth mode) |
| | `--header-value` | Custom header value (for Header auth mode) |
| | `--basic-user` | Username for Basic authentication |
| | `--basic-pass` | Password for Basic authentication |
| `-c` | `--cron` | Cron expression for download polling (default: every 5 min) |
| `-p` | `--polling-interval` | Polling interval in seconds (default: 300) |
| `-s` | `--source-id` | Source identifier included in upload metadata |
| `-v` | `--verbose` | Enable verbose/debug output |
| | `--skip-tls-verify` | Skip TLS certificate validation |

### Examples

**Watch folder and upload files with API key auth:**

```bash
./FileWatcherService \
  -w /path/to/watch \
  -u https://api.example.com/upload \
  -a ApiKey \
  -k my-secret-key
```

**Poll for downloads with Basic auth:**

```bash
./FileWatcherService \
  -d https://api.example.com/files \
  -i /path/to/import \
  -a Basic \
  --basic-user admin \
  --basic-pass secret
```

**Both upload and download with custom polling interval:**

```bash
./FileWatcherService \
  -w /path/to/watch \
  -u https://api.example.com/upload \
  -d https://api.example.com/files \
  -i /path/to/import \
  -p 60 \
  -a Basic \
  --basic-user user \
  --basic-pass pass
```

**Custom header auth with custom cron:**

```bash
./FileWatcherService \
  -w /path/to/watch \
  -u https://api.example.com/upload \
  -a Header \
  --header-name X-Custom-Token \
  --header-value my-token-value \
  -c "0 0 */2 * * *"
```

## Upload Payload Format

When a new file is detected, the following JSON is POSTed to the upload endpoint:

```json
{
  "fileName": "document.pdf",
  "filePath": "/path/to/watch/document.pdf",
  "fileSize": 12345,
  "base64Content": "JVBERi0xLjQKJc...",
  "uploadedAt": "2026-07-06T11:30:00.000000+00:00",
  "userName": "marco",
  "hostName": "SERVER01",
  "sourceIdentifier": "my-source",
  "mimeType": "application/pdf",
  "extension": ".pdf"
}
```

## Download Response Format

The download endpoint is expected to return a JSON array:

```json
[
  {
    "fileName": "report.xlsx",
    "base64Content": "UEsDBB...",
    "fileSize": 67890,
    "description": "Monthly report"
  }
]
```

## Cron Expression Format

The application uses standard 6-field cron expressions (second minute hour day month weekday):

| Expression | Meaning |
|---