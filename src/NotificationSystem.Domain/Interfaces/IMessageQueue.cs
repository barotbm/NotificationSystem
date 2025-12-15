namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Abstraction over message queue (Azure Service Bus, RabbitMQ, AWS SQS).
/// Enables at-least-once delivery semantics.
/// 
/// Design principles:
/// - Separate queues per channel for isolation
/// - Dead-letter queue for poison messages
/// - Visibility timeout for retry handling
/// </summary>
public interface IMessageQueue
{
    /// <summary>
    /// Publishes message to queue. Should be idempotent.
    /// </summary>
    Task PublishAsync<T>(string queueName, T message, TimeSpan? delay = null, CancellationToken cancellationToken = default) where T : class;
    
    /// <summary>
    /// Publishes batch of messages for efficiency
    /// </summary>
    Task PublishBatchAsync<T>(string queueName, IEnumerable<T> messages, CancellationToken cancellationToken = default) where T : class;
}

/// <summary>
/// Consumer interface for processing messages from queue
/// </summary>
public interface IMessageQueueConsumer
{
    /// <summary>
    /// Starts consuming messages from queue.
    /// Messages are auto-completed on success, moved to DLQ on failure after max retries.
    /// </summary>
    Task StartAsync(string queueName, Func<QueueMessage, CancellationToken, Task> messageHandler, CancellationToken cancellationToken = default);
    
    Task StopAsync(CancellationToken cancellationToken = default);
}

public class QueueMessage
{
    public string MessageId { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public int DeliveryCount { get; init; }
    public Dictionary<string, string> Properties { get; init; } = new();
}
