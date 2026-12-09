using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EduHub.Services.Email;

public sealed record EmailMessage(string To, string Subject, string HtmlBody)
{
    public string? TextBody { get; init; }
}

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public class EmailOptions
{
    public const string Section = "Email";

    /// <summary>"Smtp" (Mailpit locally, real server in production) or "File" (writes .eml files).</summary>
    public string Provider { get; set; } = "File";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public bool UseSsl { get; set; }
    public string? User { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "no-reply@eduhub.local";
    public string FromName { get; set; } = "EduHub";
    // Optional trusted HTTPS origin for account links. Empty retains the request origin.
    public string? PublicBaseUrl { get; set; }
    public string FileDirectory { get; set; } = "App_Data/outbox";
}

internal static class MimeFactory
{
    public static MimeMessage Create(EmailOptions o, EmailMessage m)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(o.FromName, o.FromAddress));
        mime.To.Add(MailboxAddress.Parse(m.To));
        mime.Subject = m.Subject;
        mime.Body = new BodyBuilder { HtmlBody = m.HtmlBody, TextBody = m.TextBody }.ToMessageBody();
        return mime;
    }
}

public class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        using var client = new SmtpClient();
        var security = _options.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
        await client.ConnectAsync(_options.Host, _options.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(_options.User))
        {
            await client.AuthenticateAsync(_options.User, _options.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(new SendRequest(MimeFactory.Create(_options, message)), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);

        // Never log the body: it contains single-use tokens.
        _logger.LogInformation("Email sent: {Subject}", message.Subject);
    }
}

/// <summary>Development fallback when no SMTP server is available.</summary>
public class FileEmailSender : IEmailSender
{
    private readonly EmailOptions _options;

    public FileEmailSender(IOptions<EmailOptions> options) => _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_options.FileDirectory);
        var path = Path.Combine(_options.FileDirectory, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.eml");
        await using var stream = File.Create(path);
        await MimeFactory.Create(_options, message).WriteToAsync(stream, cancellationToken);
    }
}
