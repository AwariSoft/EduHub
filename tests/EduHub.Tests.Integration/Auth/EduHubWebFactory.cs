using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Data.Storage;
using EduHub.Services.Payments;
using EduHub.Services.Email;
using EduHub.Tests.Integration.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Auth;

/// <summary>
/// Runs the real app against a throwaway LocalDB database that is created (via migrations) and
/// dropped per test class. The developer database is never touched. Credentials are generated per run.
/// </summary>
public sealed class EduHubWebFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@eduhub.test";
    public static readonly string AdminPassword = $"Adm-{Guid.NewGuid():N}!9";
    public static readonly string TestPassword = $"Usr-{Guid.NewGuid():N}!9";

    public string ConnectionString { get; }
    public RecordingMediaStorage Media { get; } = new();
    public bool InstructorVerificationEnabled { get; init; }
    public IEmailSender? EmailSenderOverride { get; init; }
    public string EmailPublicBaseUrl { get; init; } = "";
    public string MailDirectory => _mailDirectory;
    public IInstructorDocumentStorage? InstructorEvidenceStorage { get; init; }
    public FakePaymentGateway PaymentGateway { get; } = new();
    private readonly string _mailDirectory;

    public EduHubWebFactory()
    {
        var dbName = $"EduHub_Test_{Guid.NewGuid():N}";
        ConnectionString = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;" +
                           "TrustServerCertificate=True;MultipleActiveResultSets=True";
        _mailDirectory = Path.Combine(Path.GetTempPath(), "eduhub-tests", dbName);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("Database:AutoMigrate", "true");
        builder.UseSetting("Seed:Enabled", "true");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Email:Provider", "File");
        builder.UseSetting("Email:FileDirectory", _mailDirectory);
        builder.UseSetting("Email:PublicBaseUrl", EmailPublicBaseUrl);
        builder.UseSetting("InstructorVerification:Enabled", InstructorVerificationEnabled ? "true" : "false");
        builder.UseSetting("InstructorDocuments:Enabled", InstructorEvidenceStorage is null ? "false" : "true");
        builder.UseSetting("InstructorDocuments:TrustDefenderIndexTags", InstructorEvidenceStorage is null ? "false" : "true");
        builder.UseSetting("CourseThumbnails:Provider", "Local");
        builder.UseSetting("CourseThumbnails:Root", Path.Combine(_mailDirectory, "thumbnails"));
        // Tests issue many requests from one IP; the rate limiter is covered by its own configuration.
        builder.UseSetting("RateLimiting:PermitLimit", "10000");
        // Constructing the client does not connect. Tests that touch blobs must replace IMediaStorage with a fake.
        builder.UseSetting("Media:ConnectionString", "UseDevelopmentStorage=true");
        builder.UseSetting("Media:WorkerEnabled", "false");
	// Keep media authoring tests independent of developer configuration.
	builder.UseSetting("Media:AuthoringEnabled", "true");
        // Tests drive reconciliation explicitly; the background pass must not race them.
        builder.UseSetting("Commerce:ReconciliationEnabled", "false");
        // Stripe test-mode placeholders only. The fake gateway below replaces the real provider, so no key is ever used.
        builder.UseSetting("Stripe:Enabled", "true");
        builder.UseSetting("Stripe:SecretKey", "sk_test_placeholder_not_a_real_key");
        builder.UseSetting("Stripe:WebhookSecret", "whsec_placeholder_not_a_real_secret");
        builder.UseSetting("Stripe:PublicBaseUrl", "https://eduhub.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IMediaStorage>(Media);
            if (EmailSenderOverride is { } sender) services.AddSingleton<IEmailSender>(sender);
            if (InstructorEvidenceStorage is { } evidence) services.AddSingleton<IInstructorDocumentStorage>(evidence);
            // Registered after the production IPaymentGateway, so this instance is the one resolved.
            services.AddSingleton<IPaymentGateway>(PaymentGateway);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;

        // Drop only the database this factory created. EF clears pooled connections before deleting.
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options;
        using (var db = new ApplicationDbContext(options))
        {
            db.Database.EnsureDeleted();
        }

        if (Directory.Exists(_mailDirectory))
        {
            Directory.Delete(_mailDirectory, recursive: true);
        }
    }

    public async Task RunAsync(Func<IServiceProvider, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider);
    }

    public async Task<T> QueryAsync<T>(Func<IServiceProvider, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider);
    }

    public Task<int> CreateUserAsync(string email, string role, bool confirmed) => QueryAsync(async sp =>
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = $"Test {role}",
            CreatedAtUtc = DateTime.UtcNow,
            IsActive = true,
            EmailConfirmed = confirmed
        };

        var create = await users.CreateAsync(user, TestPassword);
        if (!create.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", create.Errors.Select(e => e.Code)));
        }

        await users.AddToRoleAsync(user, role);
        if (role == RoleNames.Student)
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.StudentProfiles.Add(new EduHub.Data.Entities.StudentProfile { StudentId = user.Id });
            await db.SaveChangesAsync();
        }

        return user.Id;
    });

    public Task SetActiveAsync(string email, bool active) => RunAsync(async sp =>
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("Missing user");
        user.IsActive = active;
        await users.UpdateAsync(user);
    });

    public Task<AccountState> GetStateAsync(string email) => QueryAsync(async sp =>
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("Missing user");
        return new AccountState(user.Id, user.DisplayName, user.EmailConfirmed, user.IsActive,
            await users.GetRolesAsync(user));
    });
}

public sealed record AccountState(int Id, string DisplayName, bool EmailConfirmed, bool IsActive, IList<string> Roles);
