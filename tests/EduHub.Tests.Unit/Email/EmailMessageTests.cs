using EduHub.Services.Email;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EduHub.Tests.Unit.Email;

public class EmailMessageTests
{
    [Fact]
    public async Task FileSender_WritesHtmlAndPlainTextAlternatives()
    {
        var directory = Path.Combine(Path.GetTempPath(), "eduhub-mail-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sender = new FileEmailSender(Options.Create(new EmailOptions { FileDirectory = directory }));
            var message = new EmailMessage("student@example.test", "Confirm your EduHub account", "<p>Confirm email</p>")
            { TextBody = "Confirm email" };
            await sender.SendAsync(message);
            using var stream = File.OpenRead(Assert.Single(Directory.GetFiles(directory, "*.eml")));
            var mime = MimeMessage.Load(stream);

            var body = Assert.IsType<MultipartAlternative>(mime.Body);

            Assert.Equal("multipart/alternative", body.ContentType.MimeType);
            Assert.Equal("Confirm email", mime.TextBody);

            var html = Assert.IsType<string>(mime.HtmlBody);
            Assert.Contains("<p>Confirm email</p>", html);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
