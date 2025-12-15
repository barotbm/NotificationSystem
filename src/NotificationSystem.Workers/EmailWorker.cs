using NotificationSystem.Application.UseCases;
using NotificationSystem.Domain.Entities;
using NotificationSystem.Domain.Interfaces;
using System.Text.Json;

namespace NotificationSystem.Workers;

/// <summary>
/// Worker that processes email notifications from the queue.
/// Implements at-least-once delivery with idempotency, retry, and circuit breaker patterns.
/// 
/// Key patterns:
/// - Consumes from dedicated email queue
/// - Delegates to ProcessNotificationUseCase for business logic
/// - Auto-completes messages on success, requeues on transient failure
/// - Moves to DLQ after max retries
/// </summary>
public class EmailWorker : BackgroundService
{
    private readonly ILogger<EmailWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private IMessageQueueConsumer? _consumer;
    private const string QueueName = "notifications-email";

    public EmailWorker(
        ILogger<EmailWorker> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Email Worker started. Listening to queue: {QueueName}", QueueName);

        using var scope = _serviceProvider.CreateScope();
        _consumer = scope.ServiceProvider.GetRequiredService<IMessageQueueConsumer>();

        await _consumer.StartAsync(QueueName, ProcessMessageAsync, stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task ProcessMessageAsync(QueueMessage message, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Processing email notification. MessageId: {MessageId}, DeliveryCount: {DeliveryCount}",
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
            var emailProvider = scope.ServiceProvider.GetRequiredService<IEmailProvider>();

            // Process with provider-specific logic
            var success = await processUseCase.ExecuteAsync(
                notification,
                async (notif, ct) => await emailProvider.SendEmailAsync(
                    notif.Recipient,
                    notif.Subject,
                    notif.Body,
                    notif.CorrelationId,
                    ct),
                cancellationToken);

            if (success)
            {
                _logger.LogInformation(
                    "Email notification processed successfully. NotificationId: {NotificationId}",
                    notification.Id);
            }
            else
            {
                _logger.LogWarning(
                    "Email notification processing failed. NotificationId: {NotificationId}",
                    notification.Id);
                
                // Message will be requeued by message queue infrastructure
                throw new Exception("Email delivery failed");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error processing email message. MessageId: {MessageId}",
                message.MessageId);
            throw; // Rethrow to trigger requeue or DLQ
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Email Worker stopping...");

        if (_consumer != null)
        {
            await _consumer.StopAsync(cancellationToken);
        }

        await base.StopAsync(cancellationToken);
    }
}
