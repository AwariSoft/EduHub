using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Accounts;
using EduHub.Services.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduHub.Services.InstructorVerification;

/// <summary>Persist the inbox item with the application transition; email is best-effort after commit.</summary>
public sealed class InstructorApplicationNotifications(ApplicationDbContext db, IEmailSender email,
    IOptions<EmailOptions> options, ILogger<InstructorApplicationNotifications> logger)
{
    private const string ApplicationPath = "/InstructorApplication";

    // No SaveChanges here. The owning workflow saves this row atomically with the transition.
    internal void Add(InstructorApplication application)
    {
        var message = Describe(application.Status);
        db.Notifications.Add(new Notification
        {
            UserId = application.ApplicantUserId,
            Type = NotificationType.Approval,
            Title = message.Title,
            Body = $"Application revision {application.Revision}: {message.Body}",
            LinkUrl = ApplicationPath,
            CreatedAtUtc = application.UpdatedAtUtc
        });
    }

    // Never send before the commit. An SMTP outage or request cancellation must not turn a
    // committed decision into an apparent failed operation. No durable email retry is provided.
    internal async Task SendAfterCommitAsync(InstructorApplication application, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            var token = timeout.Token;
            var recipient = await db.ApplicationUsers.AsNoTracking()
                .Where(u => u.Id == application.ApplicantUserId && u.IsActive && u.EmailConfirmed)
                .Select(u => new { u.Email, u.DisplayName }).SingleOrDefaultAsync(token);
            if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email)) return;
            var message = Describe(application.Status);
            var link = TrustedApplicationLink();
            var action = link is null ? "Sign in to EduHub and open your instructor application." : "View instructor application";
            var body = $"Application revision {application.Revision}: {message.Body}";
            var mail = Templates.Build(recipient.Email, recipient.DisplayName, link, message.Title,
                message.Title, body, action, "For your privacy, detailed feedback is available only after signing in.", allowMissingLink: true);
            await email.SendAsync(mail, token);
        }
        catch (Exception ex)
        {
            // No recipient address, evidence, decision reason, message body or exception text in logs.
            logger.LogWarning("Instructor application {ApplicationId} email not confirmed sent ({ErrorType}). The saved application and inbox notification are unchanged.",
                application.Id, ex.GetType().Name);
        }
    }

    private string? TrustedApplicationLink()
    {
        var configured = options.Value.PublicBaseUrl;
        if (string.IsNullOrWhiteSpace(configured)) return null;
        if (Uri.TryCreate(configured, UriKind.Absolute, out var origin) && origin.Scheme == Uri.UriSchemeHttps &&
            !origin.IsLoopback && string.IsNullOrEmpty(origin.UserInfo) && origin.AbsolutePath == "/" &&
            string.IsNullOrEmpty(origin.Query) && string.IsNullOrEmpty(origin.Fragment))
            return new Uri(origin, ApplicationPath).AbsoluteUri;
        // Do not use request Host or applicant-supplied URLs as email destinations.
        logger.LogWarning("Invalid Email:PublicBaseUrl; instructor application email will omit its action link.");
        return null;
    }

    private static (string Title, string Body) Describe(InstructorApplicationStatus status) => status switch
    {
        InstructorApplicationStatus.Submitted => ("Instructor application received",
            "Your application has been submitted successfully and is awaiting administrative review. You retain Student access during review."),
        InstructorApplicationStatus.Approved => ("Instructor application approved",
            "Congratulations! Your instructor application has been approved. Sign out and sign in again to access your instructor workspace."),
        InstructorApplicationStatus.ChangesRequired => ("Instructor application needs changes",
            "Our review team has requested additional information. Sign in to read the feedback and start a revised application."),
        InstructorApplicationStatus.Rejected => ("Instructor application decision",
            "Your instructor application was not approved. Sign in to read the decision and feedback. Your Student access remains unchanged."),
        _ => throw new InvalidOperationException("This application status does not produce a notification.")
    };
}
