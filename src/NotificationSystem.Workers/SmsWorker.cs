using NotificationSystem.Application.UseCases;
using NotificationSystem.Domain.Entities;
using NotificationSystem.Domain.Interfaces;
using System.Text.Json;

namespace NotificationSystem.Workers;

/// <summary>
/// Worker that processes SMS notifications from the queue.
/// </summary>
public class SmsWorker : BackgroundService
{
    private readonly ILogger<SmsWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private IMessageQueueConsumer? _consumer;
    private const string QueueName = "notifications-sms";

    public SmsWorker(
        ILogger<SmsWorker> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SMS Worker started. Listening to queue: {QueueName}", QueueName);

        using var scope = _serviceProvider.CreateScope();
        _consumer = scope.ServiceProvider.GetRequiredService<IMessageQueueConsumer>();

        await _consumer.StartAsync(QueueName, ProcessMessageAsync, stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task ProcessMessageAsync(QueueMessage message, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Processing SMS notification. MessageId: {MessageId}, DeliveryCount: {DeliveryCount}",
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
            var smsProvider = scope.ServiceProvider.GetRequiredService<ISmsProvider>();

            var success = await processUseCase.ExecuteAsync(
                notification,
                async (notif, ct) => await smsProvider.SendSmsAsync(
                    notif.Recipient,
                    notif.Body,
                    notif.CorrelationId,
                    ct),
                cancellationToken);

            if (success)
            {
                _logger.LogInformation(
                    "SMS notification processed successfully. NotificationId: {NotificationId}",
                    notification.Id);
            }
            else
            {
                _logger.LogWarning(
                    "SMS notification processing failed. NotificationId: {NotificationId}",
                    notification.Id);
                throw new Exception("SMS delivery failed");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error processing SMS message. MessageId: {MessageId}",
                message.MessageId);
            throw;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("SMS Worker stopping...");

        if (_consumer != null)
        {
            await _consumer.StopAsync(cancellationToken);
        }

        await base.StopAsync(cancellationToken);
    }
}
