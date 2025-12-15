using NotificationSystem.Domain.Entities;
using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace NotificationSystem.Application.UseCases;

/// <summary>
/// Processes a notification from the queue with retry logic.
/// Implements exponential backoff with jitter and circuit breaker pattern.
/// 
/// Reliability patterns:
/// - Exponential backoff: 2^n seconds with jitter to prevent thundering herd
/// - Circuit breaker: Fail fast when provider is down
/// - Idempotency: Only process once even if dequeued multiple times
/// - Dead letter queue: Move to DLQ after max retries
/// </summary>
public class ProcessNotificationUseCase
{
    private readonly INotificationRepository _notificationRepository;
    private readonly IDeliveryAttemptRepository _deliveryAttemptRepository;
    private readonly IIdempotencyService _idempotencyService;
    private readonly IRateLimiter _rateLimiter;
    private readonly ICircuitBreaker _circuitBreaker;
    private readonly ILogger<ProcessNotificationUseCase> _logger;

    private const int MaxRetries = 5;
    private const int BaseDelaySeconds = 2;

    public ProcessNotificationUseCase(
        INotificationRepository notificationRepository,
        IDeliveryAttemptRepository deliveryAttemptRepository,
        IIdempotencyService idempotencyService,
        IRateLimiter rateLimiter,
        ICircuitBreaker circuitBreaker,
        ILogger<ProcessNotificationUseCase> logger)
    {
        _notificationRepository = notificationRepository;
        _deliveryAttemptRepository = deliveryAttemptRepository;
        _idempotencyService = idempotencyService;
        _rateLimiter = rateLimiter;
        _circuitBreaker = circuitBreaker;
        _logger = logger;
    }

    public async Task<bool> ExecuteAsync(
        Notification notification,
        Func<Notification, CancellationToken, Task<ProviderResult>> sendFunction,
        CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;

        // Step 1: Check idempotency - prevent duplicate processing
        var idempotencyRecord = await _idempotencyService.GetRecordAsync(
            $"process_{notification.IdempotencyKey}_{notification.RetryCount}",
            cancellationToken);

        if (idempotencyRecord != null)
        {
            _logger.LogInformation(
                "Notification already processed. NotificationId: {NotificationId}, Attempt: {AttemptNumber}",
                notification.Id, notification.RetryCount);
            return idempotencyRecord.IsSuccess;
        }

        // Step 2: Check rate limits
        var rateLimitKey = $"notification:{notification.Channel}:{notification.UserId}";
        var isAllowed = await _rateLimiter.TryAcquireAsync(
            rateLimitKey,
            maxRequests: 100, // 100 notifications per minute per user per channel
            window: TimeSpan.FromMinutes(1),
            cancellationToken);

        if (!isAllowed)
        {
            _logger.LogWarning(
                "Rate limit exceeded. NotificationId: {NotificationId}, UserId: {UserId}, Channel: {Channel}",
                notification.Id, notification.UserId, notification.Channel);

            // Will retry later when rate limit resets
            return false;
        }

        try
        {
            // Step 3: Execute with circuit breaker protection
            var circuitKey = $"provider:{notification.Channel}";
            var result = await _circuitBreaker.ExecuteAsync(
                circuitKey,
                async () => await sendFunction(notification, cancellationToken),
                cancellationToken);

            var responseTime = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;

            // Step 4: Record delivery attempt
            var attempt = new DeliveryAttempt
            {
                Id = Guid.NewGuid(),
                NotificationId = notification.Id,
                AttemptNumber = notification.RetryCount + 1,
                AttemptedAt = DateTime.UtcNow,
                IsSuccess = result.IsSuccess,
                ErrorMessage = result.ErrorMessage,
                ProviderResponse = result.ProviderId,
                ProviderId = result.ProviderId ?? "unknown",
                ResponseTimeMs = responseTime,
                CorrelationId = notification.CorrelationId
            };

            await _deliveryAttemptRepository.CreateAsync(attempt, cancellationToken);

            // Step 5: Update notification status
            if (result.IsSuccess)
            {
                notification.MarkAsSent();
                await _notificationRepository.UpdateAsync(notification, cancellationToken);

                await _idempotencyService.RecordSuccessAsync(
                    $"process_{notification.IdempotencyKey}_{notification.RetryCount}",
                    notification.Id,
                    cancellationToken);

                _logger.LogInformation(
                    "Notification sent successfully. NotificationId: {NotificationId}, Provider: {Provider}, ResponseTime: {ResponseTime}ms",
                    notification.Id, result.ProviderId, responseTime);

                return true;
            }
            else
            {
                // Step 6: Handle failure with retry logic
                return await HandleFailureAsync(notification, result, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Unexpected error processing notification. NotificationId: {NotificationId}",
                notification.Id);

            var result = new ProviderResult(
                false,
                ex.Message,
                IsTransientError: true);

            return await HandleFailureAsync(notification, result, cancellationToken);
        }
    }

    private async Task<bool> HandleFailureAsync(
        Notification notification,
        ProviderResult result,
        CancellationToken cancellationToken)
    {
        notification.IncrementRetryCount();

        if (notification.RetryCount >= MaxRetries || !result.IsTransientError)
        {
            // Permanent failure or max retries reached - move to dead letter
            notification.MarkAsFailed(result.ErrorMessage ?? "Max retries exceeded");
            await _notificationRepository.UpdateAsync(notification, cancellationToken);

            await _idempotencyService.RecordFailureAsync(
                $"process_{notification.IdempotencyKey}_{notification.RetryCount}",
                notification.Id,
                result.ErrorMessage ?? "Failed",
                cancellationToken);

            _logger.LogError(
                "Notification failed permanently. NotificationId: {NotificationId}, Retries: {Retries}, Error: {Error}",
                notification.Id, notification.RetryCount, result.ErrorMessage);

            return false;
        }

        // Transient failure - schedule retry with exponential backoff
        var delaySeconds = CalculateBackoffWithJitter(notification.RetryCount);

        notification.MarkAsPending();
        await _notificationRepository.UpdateAsync(notification, cancellationToken);

        _logger.LogWarning(
            "Notification delivery failed, will retry. NotificationId: {NotificationId}, Attempt: {Attempt}, NextRetryIn: {Delay}s, Error: {Error}",
            notification.Id, notification.RetryCount, delaySeconds, result.ErrorMessage);

        // Will be picked up by retry mechanism
        return false;
    }

    /// <summary>
    /// Calculates exponential backoff with jitter.
    /// Formula: min(max_delay, base * 2^attempt) + random_jitter
    /// 
    /// Jitter prevents thundering herd problem when many notifications fail simultaneously.
    /// </summary>
    private static int CalculateBackoffWithJitter(int retryCount)
    {
        var exponentialDelay = BaseDelaySeconds * Math.Pow(2, retryCount);
        var cappedDelay = Math.Min(exponentialDelay, 300); // Max 5 minutes
        
        // Add random jitter (0-25% of delay)
        var jitter = Random.Shared.Next(0, (int)(cappedDelay * 0.25));
        
        return (int)cappedDelay + jitter;
    }
}
