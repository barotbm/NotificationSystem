using NotificationSystem.Application.UseCases;
using NotificationSystem.Domain.Entities;
using NotificationSystem.Domain.Interfaces;
using System.Text.Json;

namespace NotificationSystem.Workers;

/// <summary>
/// Worker that processes push notifications from the queue.
/// </summary>
public class PushWorker : BackgroundService
{
    private readonly ILogger<PushWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private IMessageQueueConsumer? _consumer;
    private const string QueueName = "notifications-push";

    public PushWorker(
        ILogger<PushWorker> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Push Worker started. Listening to queue: {QueueName}", QueueName);

        using var scope = _serviceProvider.CreateScope();
        _consumer = scope.ServiceProvider.GetRequiredService<IMessageQueueConsumer>();

        await _consumer.StartAsync(QueueName, ProcessMessageAsync, stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task ProcessMessageAsync(QueueMessage message, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Processing push notification. MessageId: {MessageId}, DeliveryCount: {DeliveryCount}",
            message.MessageId, message.DeliveryCount);

        try
        {
            var notification = JsonSerializer.Deserialize<Notification>(message.Body);
            if (notification == null)
            {
                _logger.LogError("Failed to deserialize notification. MessageId: {MessageId}", message.MessageId);
                return;
            }

            using var scope = _serviceProvider.CreateScope();
            var processUseCase = scope.ServiceProvider.GetRequiredService<ProcessNotificationUseCase>();
            var pushProvider = scope.ServiceProvider.GetRequiredService<IPushProvider>();

            var success = await processUseCase.ExecuteAsync(
                notification,
                async (notif, ct) => await pushProvider.SendPushAsync(
                    notif.Recipient,
                    notif.Subject,
                    notif.Body,
                    notif.Metadata,
                    notif.CorrelationId,
                    ct),
                cancellationToken);

            if (success)
            {
                _logger.LogInformation(
                    "Push notification processed successfully. NotificationId: {NotificationId}",
                    notification.Id);
            }
            else
            {
                _logger.LogWarning(
                    "Push notification processing failed. NotificationId: {NotificationId}",
                    notification.Id);
                throw new Exception("Push delivery failed");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error processing push message. MessageId: {MessageId}",
                message.MessageId);
            throw;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Push Worker stopping...");

        if (_consumer != null)
        {
            await _consumer.StopAsync(cancellationToken);
        }

        await base.StopAsync(cancellationToken);
    }
}
