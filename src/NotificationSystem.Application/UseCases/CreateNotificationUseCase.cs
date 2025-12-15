using NotificationSystem.Application.DTOs;
using NotificationSystem.Domain.Entities;
using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace NotificationSystem.Application.UseCases;

/// <summary>
/// Use case for creating and scheduling notifications.
/// Implements at-least-once delivery pattern with idempotency.
/// 
/// Flow:
/// 1. Check idempotency (prevent duplicates)
/// 2. Persist notification
/// 3. Publish to appropriate queue
/// 4. Return immediately (async processing)
/// </summary>
public class CreateNotificationUseCase
{
    private readonly INotificationRepository _notificationRepository;
    private readonly IIdempotencyService _idempotencyService;
    private readonly IMessageQueue _messageQueue;
    private readonly ILogger<CreateNotificationUseCase> _logger;

    public CreateNotificationUseCase(
        INotificationRepository notificationRepository,
        IIdempotencyService idempotencyService,
        IMessageQueue messageQueue,
        ILogger<CreateNotificationUseCase> logger)
    {
        _notificationRepository = notificationRepository;
        _idempotencyService = idempotencyService;
        _messageQueue = messageQueue;
        _logger = logger;
    }

    public async Task<NotificationResponse> ExecuteAsync(
        CreateNotificationRequest request, 
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        // Step 1: Check idempotency - prevent duplicate processing
        var existingRecord = await _idempotencyService.GetRecordAsync(
            request.IdempotencyKey, 
            cancellationToken);

        if (existingRecord != null)
        {
            _logger.LogInformation(
                "Duplicate notification request detected. IdempotencyKey: {IdempotencyKey}, CorrelationId: {CorrelationId}",
                request.IdempotencyKey, correlationId);

            return new NotificationResponse
            {
                NotificationId = existingRecord.NotificationId,
                Status = existingRecord.IsSuccess ? NotificationStatus.Pending : NotificationStatus.Failed,
                Message = existingRecord.IsSuccess 
                    ? "Notification already queued" 
                    : $"Previous attempt failed: {existingRecord.ErrorMessage}"
            };
        }

        // Step 2: Create notification entity
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Channel = request.Channel,
            Recipient = request.Recipient,
            Subject = request.Subject,
            Body = request.Body,
            Metadata = request.Metadata ?? new Dictionary<string, string>(),
            IdempotencyKey = request.IdempotencyKey,
            ScheduledAt = request.ScheduledAt ?? DateTime.UtcNow,
            Status = NotificationStatus.Pending,
            CorrelationId = correlationId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        try
        {
            // Step 3: Acquire idempotency lock
            var lockAcquired = await _idempotencyService.TryAcquireLockAsync(
                request.IdempotencyKey, 
                notification.Id, 
                cancellationToken);

            if (!lockAcquired)
            {
                _logger.LogWarning(
                    "Failed to acquire idempotency lock. Race condition detected. IdempotencyKey: {IdempotencyKey}",
                    request.IdempotencyKey);

                return new NotificationResponse
                {
                    NotificationId = notification.Id,
                    Status = NotificationStatus.Failed,
                    Message = "Duplicate request in progress"
                };
            }

            // Step 4: Persist notification
            await _notificationRepository.CreateAsync(notification, cancellationToken);

            // Step 5: Publish to channel-specific queue
            var queueName = GetQueueNameForChannel(request.Channel);
            await _messageQueue.PublishAsync(queueName, notification, cancellationToken: cancellationToken);

            // Step 6: Record success in idempotency store
            await _idempotencyService.RecordSuccessAsync(
                request.IdempotencyKey, 
                notification.Id, 
                cancellationToken);

            _logger.LogInformation(
                "Notification created and queued. NotificationId: {NotificationId}, Channel: {Channel}, CorrelationId: {CorrelationId}",
                notification.Id, request.Channel, correlationId);

            return new NotificationResponse
            {
                NotificationId = notification.Id,
                Status = NotificationStatus.Pending,
                Message = "Notification queued successfully"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to create notification. IdempotencyKey: {IdempotencyKey}, CorrelationId: {CorrelationId}",
                request.IdempotencyKey, correlationId);

            await _idempotencyService.RecordFailureAsync(
                request.IdempotencyKey, 
                notification.Id, 
                ex.Message, 
                cancellationToken);

            throw;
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
