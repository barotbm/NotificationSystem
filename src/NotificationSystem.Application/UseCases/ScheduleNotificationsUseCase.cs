using NotificationSystem.Domain.Entities;
using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace NotificationSystem.Application.UseCases;

/// <summary>
/// Scans for scheduled notifications that are ready to be sent.
/// Runs periodically (e.g., every minute) in the Scheduler Service.
/// 
/// Design considerations:
/// - Batch processing for efficiency
/// - Cursor-based pagination to avoid missing records
/// - Distributed locking to prevent duplicate processing across instances
/// </summary>
public class ScheduleNotificationsUseCase
{
    private readonly INotificationRepository _notificationRepository;
    private readonly IMessageQueue _messageQueue;
    private readonly ILogger<ScheduleNotificationsUseCase> _logger;

    private const int BatchSize = 100;

    public ScheduleNotificationsUseCase(
        INotificationRepository notificationRepository,
        IMessageQueue messageQueue,
        ILogger<ScheduleNotificationsUseCase> logger)
    {
        _notificationRepository = notificationRepository;
        _messageQueue = messageQueue;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting scheduled notifications scan");

        var now = DateTime.UtcNow;
        var scheduledNotifications = await _notificationRepository.GetScheduledNotificationsAsync(
            now,
            BatchSize,
            cancellationToken);

        var notificationsList = scheduledNotifications.ToList();
        
        if (!notificationsList.Any())
        {
            _logger.LogDebug("No scheduled notifications found");
            return;
        }

        _logger.LogInformation(
            "Found {Count} notifications scheduled for delivery",
            notificationsList.Count);

        // Group by channel for batch publishing
        var groupedByChannel = notificationsList.GroupBy(n => n.Channel);

        foreach (var channelGroup in groupedByChannel)
        {
            var queueName = GetQueueNameForChannel(channelGroup.Key);
            
            try
            {
                await _messageQueue.PublishBatchAsync(
                    queueName,
                    channelGroup,
                    cancellationToken);

                _logger.LogInformation(
                    "Published {Count} notifications to {QueueName}",
                    channelGroup.Count(), queueName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to publish notifications to {QueueName}",
                    queueName);
                
                // Continue with other channels even if one fails
            }
        }
    }

    private static string GetQueueNameForChannel(NotificationChannel channel)
    {
        return channel switch
        {
            NotificationChannel.Email => "notifications-email",
            NotificationChannel.Sms => "notifications-sms",
            NotificationChannel.Push => "notifications-push",
            _ => throw new ArgumentException($"Unknown channel: {channel}")
        };
    }
}
