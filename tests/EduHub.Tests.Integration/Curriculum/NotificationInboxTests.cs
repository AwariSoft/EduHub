using System.Net;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public partial class MediaSecurityTests
{
    [Fact]
    public async Task Inbox_lists_and_updates_only_the_signed_in_users_notifications()
    {
        var email = $"inbox-{Guid.NewGuid():N}@eduhub.test";
        var student = await _factory.CreateUserAsync(email, RoleNames.Student, true);
        var other = await _factory.CreateUserAsync($"other-{Guid.NewGuid():N}@eduhub.test", RoleNames.Student, true);
        var ids = await _factory.QueryAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var mine = db.Add(new Notification { UserId = student, Title = "My milestone", CreatedAtUtc = DateTime.UtcNow }).Entity;
            var theirs = db.Add(new Notification { UserId = other, Title = "Private milestone", CreatedAtUtc = DateTime.UtcNow }).Entity;
            await db.SaveChangesAsync();
            return (Mine: mine.NotificationId, Theirs: theirs.NotificationId);
        });
        using var client = await SignInAsync(new Account(student,email));
        const string path = "/Notifications";
        var html = await client.GetStringAsync(path);
        Assert.Contains("My milestone",html);
        Assert.Contains("All (1)", html);
        Assert.Contains("Unread (1)", html);
        Assert.Contains("eh-notification-row is-unread", html);
        Assert.DoesNotContain("Private milestone",html);
        var token = await AntiforgeryTokenAsync(client,path);
        foreach (var id in new[] { ids.Theirs, ids.Mine })
        {
            var response = await client.PostAsync(path+"/Read",new FormUrlEncodedContent(new Dictionary<string,string>
            {
                ["__RequestVerificationToken"]=token, ["id"]=id.ToString()
            }));
            Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        }
        var empty = await client.GetStringAsync(path+"?unread=true");
        Assert.DoesNotContain("My milestone", empty);
        Assert.Contains("Unread (0)", empty);
        Assert.Contains("eh-notification-empty", empty);
        Assert.Null(await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Notifications
            .Where(n => n.NotificationId == ids.Theirs).Select(n => n.ReadAtUtc).SingleAsync()));
    }
}
