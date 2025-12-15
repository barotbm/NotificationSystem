using NotificationSystem.Domain.Entities;
using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.Text.Json;

namespace NotificationSystem.Infrastructure.Services;

/// <summary>
/// Redis-based idempotency service for fast duplicate detection.
/// 
/// Key design:
/// - Redis SET with NX (only set if not exists) for atomic lock acquisition
/// - TTL for automatic cleanup
/// - Stores processing result for client retry scenarios
/// 
/// Tradeoffs:
/// - Redis required (added infrastructure dependency)
/// - TTL tradeoff: 24h default balances memory vs duplicate prevention
/// - No persistent storage (if Redis fails, might process duplicates)
/// </summary>
public class RedisIdempotencyService : IIdempotencyService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisIdempotencyService> _logger;
    private const int DefaultTtlSeconds = 86400; // 24 hours

    public RedisIdempotencyService(
        IConnectionMultiplexer redis,
        ILogger<RedisIdempotencyService> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<bool> TryAcquireLockAsync(
        string idempotencyKey,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var key = GetRedisKey(idempotencyKey);

        var record = new IdempotencyRecord
        {
            IdempotencyKey = idempotencyKey,
            NotificationId = notificationId,
            ProcessedAt = DateTime.UtcNow,
            IsSuccess = false, // Will be updated on success
            TtlSeconds = DefaultTtlSeconds
        };

        var value = JsonSerializer.Serialize(record);

        // SET with NX (only if not exists) provides atomic lock acquisition
        var acquired = await db.StringSetAsync(
            key,
            value,
            TimeSpan.FromSeconds(DefaultTtlSeconds),
            When.NotExists);

        if (acquired)
        {
            _logger.LogDebug(
                "Acquired idempotency lock. Key: {IdempotencyKey}, NotificationId: {NotificationId}",
                idempotencyKey, notificationId);
        }
        else
        {
            _logger.LogWarning(
                "Failed to acquire idempotency lock. Key already exists: {IdempotencyKey}",
                idempotencyKey);
        }

        return acquired;
    }

    public async Task RecordSuccessAsync(
        string idempotencyKey,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var key = GetRedisKey(idempotencyKey);

        var record = new IdempotencyRecord
        {
            IdempotencyKey = idempotencyKey,
            NotificationId = notificationId,
            ProcessedAt = DateTime.UtcNow,
            IsSuccess = true,
            TtlSeconds = DefaultTtlSeconds
        };

        var value = JsonSerializer.Serialize(record);

        await db.StringSetAsync(
            key,
            value,
            TimeSpan.FromSeconds(DefaultTtlSeconds));

        _logger.LogDebug(
            "Recorded successful processing. Key: {IdempotencyKey}",
            idempotencyKey);
    }

    public async Task RecordFailureAsync(
        string idempotencyKey,
        Guid notificationId,
        string errorMessage,
        CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var key = GetRedisKey(idempotencyKey);

        var record = new IdempotencyRecord
        {
            IdempotencyKey = idempotencyKey,
            NotificationId = notificationId,
            ProcessedAt = DateTime.UtcNow,
            IsSuccess = false,
            ErrorMessage = errorMessage,
            TtlSeconds = DefaultTtlSeconds
        };

        var value = JsonSerializer.Serialize(record);

        await db.StringSetAsync(
            key,
            value,
            TimeSpan.FromSeconds(DefaultTtlSeconds));

        _logger.LogDebug(
            "Recorded failed processing. Key: {IdempotencyKey}, Error: {Error}",
            idempotencyKey, errorMessage);
    }

    public async Task<IdempotencyRecord?> GetRecordAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var key = GetRedisKey(idempotencyKey);

        var value = await db.StringGetAsync(key);

        if (value.IsNullOrEmpty)
        {
            return null;
        }

        return JsonSerializer.Deserialize<IdempotencyRecord>(value!);
    }

    private static string GetRedisKey(string idempotencyKey)
    {
        return $"idempotency:{idempotencyKey}";
    }
}
