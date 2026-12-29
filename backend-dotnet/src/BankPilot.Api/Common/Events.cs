namespace BankPilot.Common;

/// <summary>Synchronous in-process replacement for Spring's ApplicationEventPublisher.</summary>
public interface IEventPublisher
{
    void Publish<TEvent>(TEvent @event);
}

public interface IEventHandler<in TEvent>
{
    void Handle(TEvent @event);
}

public sealed class EventPublisher(IServiceProvider services) : IEventPublisher
{
    public void Publish<TEvent>(TEvent @event)
    {
        foreach (var handler in services.GetServices<IEventHandler<TEvent>>())
        {
            handler.Handle(@event);
        }
    }
}
