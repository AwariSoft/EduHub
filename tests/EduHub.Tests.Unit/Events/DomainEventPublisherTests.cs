using EduHub.Services.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace EduHub.Tests.Unit.Events;

public class DomainEventPublisherTests
{
    private sealed class ThrowingObserver : IEventObserver<EnrollmentCreated>
    {
        public Task OnEventAsync(EnrollmentCreated domainEvent, CancellationToken ct) =>
            throw new InvalidOperationException("observer failure");
    }

    private sealed class RecordingObserver : IEventObserver<EnrollmentCreated>
    {
        public List<EnrollmentCreated> Seen { get; } = [];

        public Task OnEventAsync(EnrollmentCreated domainEvent, CancellationToken ct)
        {
            Seen.Add(domainEvent);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task FailingObserver_DoesNotStopLaterObservers()
    {
        var recorder = new RecordingObserver();
        var services = new ServiceCollection();
        services.AddScoped<IEventObserver<EnrollmentCreated>>(_ => new ThrowingObserver());
        services.AddScoped<IEventObserver<EnrollmentCreated>>(_ => recorder);
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var publisher = new DomainEventPublisher(scope.ServiceProvider, Substitute.For<ILogger<DomainEventPublisher>>());
        var evt = new EnrollmentCreated(1, 2, 3, "Course", DateTime.UtcNow);

        await publisher.PublishAsync(evt, CancellationToken.None);

        Assert.Single(recorder.Seen);
        Assert.Equal(evt, recorder.Seen[0]);
    }
}
