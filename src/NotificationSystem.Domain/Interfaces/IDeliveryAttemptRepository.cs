using NotificationSystem.Domain.Entities;

namespace NotificationSystem.Domain.Interfaces;

public interface IDeliveryAttemptRepository
{
    Task CreateAsync(DeliveryAttempt attempt, CancellationToken cancellationToken = default);
    Task<IEnumerable<DeliveryAttempt>> GetByNotificationIdAsync(Guid notificationId, CancellationToken cancellationToken = default);
}
