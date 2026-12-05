using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// Measures how EF Core 10 treats the Course soft-delete filter for required navigations. These probes record
/// evidence for the architectural decision in docs/PROJECT_STATUS.md; they do not define the application contract.
/// </summary>
public class QueryFilterProbeTests(PaymentSchemaFixture fixture, ITestOutputHelper output) : IClassFixture<PaymentSchemaFixture>
{
    private static readonly int Ef10622 = CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning.Id;

    private sealed class WarningCapture : ILoggerProvider, ILogger
    {
        public List<int> WarningIds { get; } = [];
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel < LogLevel.Warning) return;
            WarningIds.Add(eventId.Id);
            Messages.Add(formatter(state, exception));
        }

        public bool Has10622 => WarningIds.Contains(Ef10622);
    }

    private static ApplicationDbContext Probe(ScratchDatabase scratch, WarningCapture capture)
    {
        var factory = LoggerFactory.Create(b => b.ClearProviders().AddProvider(capture));
        return scratch.CreateContext(o => o.UseLoggerFactory(factory).EnableSensitiveDataLogging(false));
    }

    private async Task<(int CourseId, int OrderId)> SeedSoftDeletedAsync()
    {
        await using var seed = fixture.Scratch.CreateContext();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Paid);
        var course = await seed.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == g.CourseId);
        course.IsDeleted = true;
        await seed.SaveChangesAsync();
        return (g.CourseId, order.OrderId);
    }

    [Fact(DisplayName = "Probe: raw required navigation drops the row and logs 10622")]
    public async Task Probe_Raw_Required_Navigation()
    {
        var (_, orderId) = await SeedSoftDeletedAsync();
        var capture = new WarningCapture();
        await using var db = Probe(fixture.Scratch, capture);

        var outcome = await Record(() =>
            db.OrderItems.Include(oi => oi.Course).SingleAsync(oi => oi.OrderId == orderId));

        output.WriteLine($"raw: outcome='{outcome}' warningIds=[{string.Join(",", capture.WarningIds)}] has10622={capture.Has10622}");
        Assert.StartsWith("Sequence contains no elements", outcome);
    }

    [Fact(DisplayName = "Probe: named Course bypass returns the row")]
    public async Task Probe_Named_Bypass_Navigation()
    {
        var (courseId, orderId) = await SeedSoftDeletedAsync();
        var capture = new WarningCapture();
        await using var db = Probe(fixture.Scratch, capture);

        var item = await db.OrderItems
            .IgnoreQueryFilters([CourseQueryFilters.SoftDelete])
            .Include(oi => oi.Course)
            .SingleAsync(oi => oi.OrderId == orderId);

        output.WriteLine($"named: courseId={item.Course.CourseId} deleted={item.Course.IsDeleted} warningIds=[{string.Join(",", capture.WarningIds)}] has10622={capture.Has10622}");
        Assert.Equal(courseId, item.Course.CourseId);
        Assert.True(item.Course.IsDeleted);
    }

    [Fact(DisplayName = "Probe: model validation emits 10622 for the required Course navigations")]
    public void Probe_Model_Validation_Emits_10622()
    {
        // A fresh internal service provider forces a new model build, bypassing EF's per-process model cache.
        var capture = new WarningCapture();
        var factory = LoggerFactory.Create(b => b.ClearProviders().AddProvider(capture));
        var internalProvider = new ServiceCollection()
            .AddEntityFrameworkSqlServer()
            .AddSingleton<ILoggerFactory>(factory)
            .BuildServiceProvider();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(fixture.Scratch.ConnectionString)
            .UseInternalServiceProvider(internalProvider)
            .Options;

        using var db = new ApplicationDbContext(options);
        _ = db.Model;

        output.WriteLine($"model: warningIds=[{string.Join(",", capture.WarningIds)}] has10622={capture.Has10622}");
        foreach (var message in capture.Messages.Where(m => m.Contains("10622") || m.Contains("query filter")))
            output.WriteLine($"model message: {message}");
        // Residual warning: 10622 is a model-validation diagnostic for required navigations under a query filter.
        // The named bypass does not remove it; this assertion documents that it is still emitted.
        Assert.True(capture.Has10622);
    }

    private static async Task<string> Record(Func<Task> action)
    {
        try { await action(); return "ok"; }
        catch (InvalidOperationException ex) { return ex.Message; }
    }
}
