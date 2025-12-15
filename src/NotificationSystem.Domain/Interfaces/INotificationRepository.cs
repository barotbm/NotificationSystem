using NotificationSystem.Domain.Entities;

namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Repository for notification persistence.
/// Implementation should use optimistic locking to prevent race conditions.
/// </summary>
public interface INotificationRepository
{
    Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Notification?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);
    Task<IEnumerable<Notification>> GetPendingNotificationsAsync(int batchSize, CancellationToken cancellationToken = default);
    Task CreateAsync(Notification notification, CancellationToken cancellationToken = default);
    Task UpdateAsync(Notification notification, CancellationToken cancellationToken = default);
    Task<IEnumerable<Notification>> GetScheduledNotificationsAsync(DateTime upToTime, int batchSize, CancellationToken cancellationToken = default);
}
