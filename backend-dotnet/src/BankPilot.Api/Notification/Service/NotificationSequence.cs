using BankPilot.Notification.Repository;

namespace BankPilot.Notification.Service;

public class NotificationSequence(IServiceScopeFactory scopeFactory) : INotificationSequence
{
    private readonly object _lock = new();
    private long _current = -1;

    public long Next()
    {
        lock (_lock)
        {
            if (_current < 0)
            {
                using var scope = scopeFactory.CreateScope();
                _current = scope.ServiceProvider.GetRequiredService<INotificationRepository>().FindMaxSeq();
            }

            _current++;
            return _current;
        }
    }
}
