using Quartz;
using FileWatcherService.Services;

namespace FileWatcherService.Jobs;

/// <summary>
/// Quartz.NET job that periodically polls the download endpoint and saves files.
/// Receives dependencies via JobDataMap.
/// </summary>
[DisallowConcurrentExecution]
public class DownloadPollJob : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var downloadService = context.MergedJobDataMap["DownloadService"] as FileDownloadService;
        var logger = context.MergedJobDataMap["Logger"] as ILogger;

        if (downloadService == null)
        {
            Console.WriteLine("[ERROR] DownloadService not found in JobDataMap.");
            return;
        }

        logger?.Info("DownloadPollJob triggered.");
        await downloadService.PollAndDownloadFilesAsync();
        logger?.Info("DownloadPollJob finished.");
    }
}