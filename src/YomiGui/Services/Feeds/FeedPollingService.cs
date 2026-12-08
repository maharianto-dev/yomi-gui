namespace YomiGui.Services.Feeds;

/// <summary>Checks all feeds at startup and then once per hour for as long as the app runs.</summary>
public sealed class FeedPollingService(FeedChecker checker, TimeProvider time) : BackgroundService
{
    /// <summary>Runs the first check immediately, then repeats every hour until shutdown.</summary>
    /// <param name="stoppingToken">Signalled when the application shuts down.</param>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await checker.CheckAllAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await checker.CheckAllAsync(stoppingToken);
        }
    }
}
