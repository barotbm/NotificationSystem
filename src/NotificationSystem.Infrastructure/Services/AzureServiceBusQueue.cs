using Azure.Messaging.ServiceBus;
using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace NotificationSystem.Infrastructure.Services;

/// <summary>
/// Azure Service Bus implementation of message queue.
/// Abstraction allows swapping to RabbitMQ, AWS SQS, etc. without changing business logic.
/// 
/// Key features:
/// - At-least-once delivery (messages redelivered on failure)
/// - Dead-letter queue for poison messages
/// - Scheduled delivery support
/// - Message deduplication (session-based)
/// 
/// Configuration considerations:
/// - Max delivery count: 5-10 typical
/// - Lock duration: 5 minutes typical
/// - Message TTL: Depends on use case
/// - Separate queues per channel for isolation
/// </summary>
public class AzureServiceBusQueue : IMessageQueue
{
    private readonly ServiceBusClient _client;
    private readonly ILogger<AzureServiceBusQueue> _logger;

    public AzureServiceBusQueue(
        ServiceBusClient client,
        ILogger<AzureServiceBusQueue> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task PublishAsync<T>(
        string queueName,
        T message,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default) where T : class
    {
        var sender = _client.CreateSender(queueName);

        try
        {
            var messageBody = JsonSerializer.Serialize(message);
            var serviceBusMessage = new ServiceBusMessage(messageBody)
            {
                ContentType = "application/json",
                MessageId = Guid.NewGuid().ToString()
            };

            // Schedule for later delivery if delay specified
            if (delay.HasValue && delay.Value > TimeSpan.Zero)
            {
                serviceBusMessage.ScheduledEnqueueTime = DateTimeOffset.UtcNow.Add(delay.Value);
            }

            await sender.SendMessageAsync(serviceBusMessage, cancellationToken);

            _logger.LogDebug(
                "Published message to queue. Queue: {QueueName}, MessageId: {MessageId}, Delay: {Delay}",
                queueName, serviceBusMessage.MessageId, delay);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to publish message to queue. Queue: {QueueName}",
                queueName);
            throw;
        }
        finally
        {
            await sender.DisposeAsync();
        }
    }

    public async Task PublishBatchAsync<T>(
        string queueName,
        IEnumerable<T> messages,
        CancellationToken cancellationToken = default) where T : class
    {
        var sender = _client.CreateSender(queueName);

        try
        {
            var serviceBusMessages = messages.Select(msg =>
            {
                var messageBody = JsonSerializer.Serialize(msg);
                return new ServiceBusMessage(messageBody)
                {
                    ContentType = "application/json",
                    MessageId = Guid.NewGuid().ToString()
                };
            }).ToList();

            // Send in batches (Service Bus has batch size limits)
            const int batchSize = 100;
            for (int i = 0; i < serviceBusMessages.Count; i += batchSize)
            {
                var batch = serviceBusMessages.Skip(i).Take(batchSize).ToList();
                await sender.SendMessagesAsync(batch, cancellationToken);
            }

            _logger.LogInformation(
                "Published batch of messages to queue. Queue: {QueueName}, Count: {Count}",
                queueName, serviceBusMessages.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to publish batch to queue. Queue: {QueueName}",
                queueName);
            throw;
        }
        finally
        {
            await sender.DisposeAsync();
        }
    }
}

/// <summary>
/// Consumer for Azure Service Bus messages
/// </summary>
public class AzureServiceBusConsumer : IMessageQueueConsumer
{
    private readonly ServiceBusClient _client;
    private readonly ILogger<AzureServiceBusConsumer> _logger;
    private ServiceBusProcessor? _processor;

    public AzureServiceBusConsumer(
        ServiceBusClient client,
        ILogger<AzureServiceBusConsumer> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task StartAsync(
        string queueName,
        Func<QueueMessage, CancellationToken, Task> messageHandler,
        CancellationToken cancellationToken = default)
    {
        var options = new ServiceBusProcessorOptions
        {
            MaxConcurrentCalls = 10, // Process 10 messages concurrently
            AutoCompleteMessages = false, // Manual completion for reliability
            MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(5)
        };

        _processor = _client.CreateProcessor(queueName, options);

        _processor.ProcessMessageAsync += async args =>
        {
            try
            {
                var queueMessage = new QueueMessage
                {
                    MessageId = args.Message.MessageId,
                    Body = args.Message.Body.ToString(),
                    DeliveryCount = args.Message.DeliveryCount,
                    Properties = args.Message.ApplicationProperties
                        .ToDictionary(kvp => kvp.Key, kvp => kvp.Value?.ToString() ?? string.Empty)
                };

                await messageHandler(queueMessage, args.CancellationToken);

                // Complete message on success
                await args.CompleteMessageAsync(args.Message, args.CancellationToken);

                _logger.LogDebug(
                    "Message processed successfully. MessageId: {MessageId}",
                    args.Message.MessageId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error processing message. MessageId: {MessageId}, DeliveryCount: {DeliveryCount}",
                    args.Message.MessageId, args.Message.DeliveryCount);

                // Message will be redelivered automatically (at-least-once)
                // After max delivery count, it goes to dead-letter queue
                await args.AbandonMessageAsync(args.Message);
            }
        };

        _processor.ProcessErrorAsync += args =>
        {
            _logger.LogError(args.Exception,
                "Error in message processor. Queue: {QueueName}, ErrorSource: {ErrorSource}",
                queueName, args.ErrorSource);

            return Task.CompletedTask;
        };

        await _processor.StartProcessingAsync(cancellationToken);

        _logger.LogInformation(
            "Started processing messages from queue. Queue: {QueueName}",
            queueName);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_processor != null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
            _logger.LogInformation("Stopped message processor");
        }
    }
}
