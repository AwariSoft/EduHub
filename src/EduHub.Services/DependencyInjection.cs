using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Abstractions;
using EduHub.Services.Accounts;
using EduHub.Services.Announcements;
using EduHub.Services.Courses;
using EduHub.Services.Catalog;
using EduHub.Services.Curriculum;
using EduHub.Services.Authorization;
using EduHub.Services.Commerce;
using EduHub.Services.Commerce.Pricing;
using EduHub.Services.Email;
using EduHub.Services.Enrollments;
using EduHub.Services.Events;
using EduHub.Services.Notifications;
using EduHub.Services.Payments;
using EduHub.Services.Profiles;
using EduHub.Services.Qa;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Threading.RateLimiting;

namespace EduHub.Services;

public static class DependencyInjection
{
    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddEduHubServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEduHubData(configuration);

        services.AddSingleton<IClock, Abstractions.SystemClock>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddOptions<InstructorVerification.InstructorDocumentOptions>()
            .Configure(o => configuration.GetSection(InstructorVerification.InstructorDocumentOptions.Section).Bind(o));
        services.AddScoped<InstructorVerification.InstructorDocumentService>();
        services.AddOptions<InstructorVerification.InstructorApplicationOptions>()
            .Configure(o => configuration.GetSection(InstructorVerification.InstructorApplicationOptions.Section).Bind(o));
        services.AddScoped<InstructorVerification.InstructorApplicationService>();
        services.AddScoped<InstructorVerification.InstructorReviewService>();
        services.AddScoped<InstructorVerification.InstructorApplicationNotifications>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ICourseService, CourseService>();
        services.AddScoped<CourseOverviewService>();
        services.AddScoped<InstructorStudentsService>();
        services.AddScoped<InstructorAnalyticsService>();
        services.AddScoped<InstructorPersonalProfileService>();
        services.AddScoped<ILandingCatalogService, LandingCatalogService>();
        services.AddScoped<IPublicCatalogService, PublicCatalogService>();
        services.AddScoped<CategoryAdminService>();
        services.AddScoped<EduHub.Services.Paths.LearningPathService>();
        services.AddScoped<ICurriculumService, CurriculumService>();

        services.AddEduHubEvents();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<Media.StudentPlaybackService>();
        services.AddScoped<Learning.StudentLearningService>();
        services.AddScoped<Reviews.ReviewService>();
        services.AddScoped<Courses.CourseApprovalService>();
        services.AddScoped<PlatformReportingService>();
        services.AddScoped<Certificates.CertificateService>();
        services.AddSingleton<Certificates.ICertificatePdfRenderer, Certificates.CertificatePdfRenderer>();
        services.AddScoped<IEventObserver<Quizzes.CourseCompleted>, Certificates.CertificateService>();
        services.AddScoped<Quizzes.QuizAuthoringService>();
        services.AddScoped<Quizzes.StudentQuizService>();
        services.AddSingleton<Quizzes.IQuestionGrader, Quizzes.ChoiceGrader>();
        services.AddSingleton<Quizzes.IQuestionGrader, Quizzes.FillBlankGrader>();
        services.AddScoped<IEventObserver<Learning.LessonCompleted>, Quizzes.CourseCompletionObserver>();
        services.AddScoped<IEventObserver<Quizzes.QuizPassed>, Quizzes.CourseCompletionObserver>();
        services.AddScoped<IEventObserver<Quizzes.CourseCompleted>, NotificationObserver>();
        services.AddScoped<IQaService, QaService>();
        services.AddScoped<IAnnouncementService, AnnouncementService>();

        services.AddSingleton<IPricingStrategy, PromotionStrategy>();
        services.AddSingleton<IPricingStrategy, CouponStrategy>();
        services.AddSingleton<PricingEngine>();
        // Commission and currency are configuration, never hardcoded; invalid values fail at startup.
        services.AddOptions<CommerceOptions>()
            .Configure(o => configuration.GetSection(CommerceOptions.Section).Bind(o))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<CommerceOptions>, CommerceOptionsValidator>();
        services.AddScoped<CartPricer>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IOrderService, OrderService>();

        // Stripe keys are secrets: supplied via user-secrets (dev) or the production secret store, never committed.
        services.AddOptions<StripeOptions>()
            .Configure(o => configuration.GetSection(StripeOptions.Section).Bind(o))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<StripeOptions>, StripeOptionsValidator>();
        services.AddSingleton<IPaymentGateway, StripePaymentGateway>();
        services.AddScoped<IPaymentCheckoutService, PaymentCheckoutService>();
        services.AddScoped<IPaymentSettlementService, PaymentSettlementService>();
        services.AddScoped<IPaymentRefundService, PaymentRefundService>();
        services.AddScoped<IPaymentRecoveryService, PaymentRecoveryService>();
        services.AddScoped<IPaymentWebhookService, PaymentWebhookService>();
        services.AddHostedService<PaymentReconciliationWorker>();

        services.AddEduHubIdentity();
        services.AddEduHubEmail(configuration);
        services.AddEduHubAuthorization();
        services.AddEduHubRateLimiting(configuration);

        return services;
    }

    /// <summary>Observer wiring (ADR-0006): publisher plus one registration per observer per event type.</summary>
    private static void AddEduHubEvents(this IServiceCollection services)
    {
        services.AddScoped<IEventPublisher, DomainEventPublisher>();
        services.AddScoped<IEventObserver<EnrollmentCreated>, NotificationObserver>();
        services.AddScoped<IEventObserver<Learning.LessonCompleted>, NotificationObserver>();
        services.AddScoped<IEventObserver<QaAnswerPosted>, NotificationObserver>();
        services.AddScoped<IEventObserver<AnnouncementPublished>, NotificationObserver>();
    }

    private static void AddEduHubIdentity(this IServiceCollection services)
    {
        services.AddIdentity<ApplicationUser, IdentityRole<int>>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 1;

                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

                o.User.RequireUniqueEmail = true;
                o.SignIn.RequireConfirmedEmail = true;

                o.Tokens.PasswordResetTokenProvider = ResetTokenProviderName;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<ResetPasswordTokenProvider>(ResetTokenProviderName);

        // Email confirmation tokens: 3 days. Password reset tokens: 1 hour.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromDays(3));
        services.Configure<ResetTokenProviderOptions>(o =>
        {
            o.Name = ResetTokenProviderName;
            o.TokenLifespan = TimeSpan.FromHours(1);
        });

        // Deactivation / role changes must take effect immediately.
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);

        services.ConfigureApplicationCookie(o =>
        {
            o.LoginPath = "/Account/Login";
            o.AccessDeniedPath = "/Account/AccessDenied";
            o.ExpireTimeSpan = TimeSpan.FromDays(14);
            o.SlidingExpiration = true;
            o.Cookie.Name = "EduHub.Auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            // Lax (not Strict): Stripe Checkout returns via a cross-site top-level navigation.
            o.Cookie.SameSite = SameSiteMode.Lax;
        });
    }

    private const string ResetTokenProviderName = "EduHubPasswordReset";

    private static void AddEduHubEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.Section));
        services.AddScoped<IEmailSender>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<EmailOptions>>();
            return string.Equals(options.Value.Provider, "Smtp", StringComparison.OrdinalIgnoreCase)
                ? ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp)
                : ActivatorUtilities.CreateInstance<FileEmailSender>(sp);
        });
    }

    private static void AddEduHubAuthorization(this IServiceCollection services)
    {
        services.AddScoped<IAuthorizationHandler, ApprovedInstructorHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.StudentOnly, p => p.RequireRole(Roles.Student))
            .AddPolicy(Policies.InstructorOnly, p => p.RequireAuthenticatedUser()
                .RequireRole(Roles.Instructor).AddRequirements(new ApprovedInstructorRequirement()))
            .AddPolicy(Policies.AdminOnly, p => p.RequireRole(Roles.Admin));
    }

    private static void AddEduHubRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permit = configuration.GetValue("RateLimiting:PermitLimit", 20);
        var window = TimeSpan.FromSeconds(configuration.GetValue("RateLimiting:WindowSeconds", 60));

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(AuthRateLimitPolicy, http =>
                RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = window, QueueLimit = 0 }));
        });
    }

    /// <summary>Optionally migrates (Database:AutoMigrate=true) and seeds roles and the configured admin.</summary>
    public static async Task InitializeEduHubAsync(this IServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        if (config.GetValue<bool>("Database:AutoMigrate"))
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        }

        if (config.GetValue("Seed:Enabled", true))
        {
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        }
    }
}

public class ResetTokenProviderOptions : DataProtectionTokenProviderOptions { }

/// <summary>Separate lifespan for password-reset tokens.</summary>
public class ResetPasswordTokenProvider : DataProtectorTokenProvider<ApplicationUser>
{
    public ResetPasswordTokenProvider(
        Microsoft.AspNetCore.DataProtection.IDataProtectionProvider dataProtection,
        IOptions<ResetTokenProviderOptions> options,
        Microsoft.Extensions.Logging.ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
        : base(dataProtection, options, logger) { }
}
