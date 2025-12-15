using NotificationSystem.Application.UseCases;

namespace NotificationSystem.Scheduler;

/// <summary>
/// Background worker that periodically scans for scheduled notifications.
/// Runs every minute to find notifications ready for delivery.
/// 
/// Production considerations:
/// - Use distributed locking (Redis) to prevent duplicate processing across instances
/// - Consider using Quartz.NET for more sophisticated scheduling
/// - Monitor for drift and missed schedules
/// </summary>
public class SchedulerWorker : BackgroundService
{
    private readonly ILogger<SchedulerWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(1);

    public SchedulerWorker(
        ILogger<SchedulerWorker> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Scheduler Worker started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogDebug("Starting scheduled notifications scan");

                using var scope = _serviceProvider.CreateScope();
                var scheduleUseCase = scope.ServiceProvider
                    .GetRequiredService<ScheduleNotificationsUseCase>();

                await scheduleUseCase.ExecuteAsync(stoppingToken);

                _logger.LogDebug("Completed scheduled notifications scan");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in scheduler worker");
            }

            // Wait before next scan
            await Task.Delay(ScanInterval, stoppingToken);
        }

        _logger.LogInformation("Scheduler Worker stopped");
    }
}
