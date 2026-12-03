using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EduHub.Services.Events;

/// <summary>
/// Dispatches to every registered observer in registration order. Failures are logged and swallowed so that
/// one broken observer cannot undo a committed change or stop the others (architecture §2).
/// </summary>
public sealed class DomainEventPublisher : IEventPublisher
{
    private readonly IServiceProvider _services;
    private readonly ILogger<DomainEventPublisher> _logger;

    public DomainEventPublisher(IServiceProvider services, ILogger<DomainEventPublisher> logger)
    {
        _services = services;
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) where TEvent : IDomainEvent
    {
        foreach (var observer in _services.GetServices<IEventObserver<TEvent>>())
        {
            try
            {
                await observer.OnEventAsync(domainEvent, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Observer {Observer} failed for {Event}", observer.GetType().Name, typeof(TEvent).Name);
            }
        }
    }
}
