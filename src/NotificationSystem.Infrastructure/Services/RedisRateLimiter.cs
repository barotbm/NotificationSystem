using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace NotificationSystem.Infrastructure.Services;

/// <summary>
/// Redis-based rate limiter using sliding window algorithm.
/// 
/// Algorithm: Sliding Window Counter
/// - Uses sorted set with timestamps as scores
/// - Removes expired entries
/// - Counts entries in current window
/// - Adds new entry if under limit
/// 
/// Advantages:
/// - Accurate rate limiting
/// - Smooth traffic distribution
/// - Works across distributed instances
/// 
/// Tradeoffs:
/// - Requires Redis
/// - More Redis operations than fixed window (but more accurate)
/// - Memory usage proportional to request rate
/// </summary>
public class RedisRateLimiter : IRateLimiter
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisRateLimiter> _logger;

    public RedisRateLimiter(
        IConnectionMultiplexer redis,
        ILogger<RedisRateLimiter> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<bool> TryAcquireAsync(
        string key,
        int maxRequests,
        TimeSpan window,
        CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var redisKey = GetRedisKey(key);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var windowStart = now - (long)window.TotalMilliseconds;

        // Remove expired entries
        await db.SortedSetRemoveRangeByScoreAsync(redisKey, 0, windowStart);

        // Count current entries in window
        var currentCount = await db.SortedSetLengthAsync(redisKey);

        if (currentCount >= maxRequests)
        {
            _logger.LogWarning(
                "Rate limit exceeded. Key: {Key}, Current: {Current}, Max: {Max}",
                key, currentCount, maxRequests);
            return false;
        }

        // Add new entry
        var memberId = $"{now}:{Guid.NewGuid()}"; // Unique member ID
        await db.SortedSetAddAsync(redisKey, memberId, now);

        // Set expiration on key for cleanup
        await db.KeyExpireAsync(redisKey, window);

        _logger.LogDebug(
            "Rate limit check passed. Key: {Key}, Current: {Current}, Max: {Max}",
            key, currentCount + 1, maxRequests);

        return true;
    }

    public async Task<int> GetRemainingAsync(
        string key,
        int maxRequests,
        TimeSpan window,
        CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var redisKey = GetRedisKey(key);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var windowStart = now - (long)window.TotalMilliseconds;

        // Remove expired entries
        await db.SortedSetRemoveRangeByScoreAsync(redisKey, 0, windowStart);

        // Count current entries
        var currentCount = await db.SortedSetLengthAsync(redisKey);

        return Math.Max(0, maxRequests - (int)currentCount);
    }

    private static string GetRedisKey(string key)
    {
        return $"ratelimit:{key}";
    }
}
