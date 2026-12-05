using System.Net;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public partial class MediaSecurityTests
{
    [Fact]
    public async Task Course_review_requires_owner_and_admin_and_preserves_decision_history()
    {
        var owner=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var course=await SeedCourseAsync(owner.Id);
        await SeedReadyVideoAsync(course);
        var admin=await _factory.QueryAsync(async sp =>
        {
            var accounts=sp.GetRequiredService<UserManager<ApplicationUser>>();
            var account=await accounts.FindByEmailAsync(EduHubWebFactory.AdminEmail);
            Assert.NotNull(account);
            return account.Id;
        });
        var otherEmail=$"approval-{Guid.NewGuid():N}@eduhub.test";
        var other=await _factory.CreateUserAsync(otherEmail,RoleNames.Student,true);
        using var student=await SignInAsync(new Account(other,otherEmail));
        using var teacher=await SignInAsync(owner);
        using var browser=NewClient();
        var token=await AntiforgeryTokenAsync(browser,LoginPath);
        await browser.PostAsync(LoginPath,new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["Email"]=EduHubWebFactory.AdminEmail,["Password"]=EduHubWebFactory.AdminPassword,
            ["__RequestVerificationToken"]=token
        }));
        foreach (var (path, marker) in new[] { ("/Admin", "Recently submitted courses awaiting approval"), ("/Admin/CourseApprovals", "Courses and submissions"), ("/Admin/Users", "Platform users"), ("/Admin/Payments", "Payment records") })
        {
            using var pageResponse = await browser.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK,pageResponse.StatusCode);
            Assert.Contains(marker,await pageResponse.Content.ReadAsStringAsync());
        }
        var edit=$"/Instructor/Courses/Edit/{course.CourseId}";
        var detail=$"/Admin/CourseApprovals/Details/{course.CourseId}";
        Denied(await student.GetAsync(detail),"/Account/AccessDenied");
        await _factory.RunAsync(sp=>sp.GetRequiredService<ApplicationDbContext>().Courses.Where(c=>c.CourseId==course.CourseId)
            .ExecuteUpdateAsync(s=>s.SetProperty(c=>c.ThumbnailPath,"qa.jpg")));
        async Task Transition(string transition, string returnTo = "edit")
        {
            var csrf=await AntiforgeryTokenAsync(teacher,edit);
            var response=await teacher.PostAsync($"/Instructor/Courses/ReviewAction/{course.CourseId}",new FormUrlEncodedContent(new Dictionary<string,string>
            {
                ["transition"]=transition,["returnTo"]=returnTo,["__RequestVerificationToken"]=csrf
            }));
            Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        }
        async Task Decide(string decision,string? reason=null)
        {
            var version=await _factory.QueryAsync(sp=>sp.GetRequiredService<ApplicationDbContext>().Courses
                .Where(c=>c.CourseId==course.CourseId).Select(c=>c.RowVersion).SingleAsync());
            var csrf=await AntiforgeryTokenAsync(browser,detail);
            var response=await browser.PostAsync($"/Admin/CourseApprovals/Decide/{course.CourseId}",new FormUrlEncodedContent(new Dictionary<string,string>
            {
                ["decision"]=decision,["reason"]=reason??"",["version"]=Convert.ToBase64String(version),["__RequestVerificationToken"]=csrf
            }));
            Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        }
        await Transition("submit", "curriculum");
        Assert.Equal(HttpStatusCode.NotFound,(await student.GetAsync($"/courses/{course.CourseId}")).StatusCode);
        Assert.Contains("Withdraw Submission", await teacher.GetStringAsync(edit));
        await Transition("withdraw");
        Assert.Equal(CourseStatus.Draft, await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Courses
            .Where(c => c.CourseId == course.CourseId).Select(c => c.Status).SingleAsync()));
        Assert.Contains("Submit for Admin Approval", await teacher.GetStringAsync($"/Instructor/Curriculum/Index?courseId={course.CourseId}"));
        await Transition("submit", "curriculum");
        await Decide("reject","Improve the introduction");
        Assert.Contains("Improve the introduction",await teacher.GetStringAsync(edit));
        await Transition("revise");
        await Transition("submit");
        await Decide("approve");
        Assert.Equal(HttpStatusCode.OK,(await student.GetAsync($"/courses/{course.CourseId}")).StatusCode);
        var history=await _factory.QueryAsync(sp=>sp.GetRequiredService<ApplicationDbContext>().Set<AdminAuditEntry>()
            .Where(e=>e.Subject=="Course:"+course.CourseId && e.ActorId==admin).OrderBy(e=>e.Id).Select(e=>e.Action).ToListAsync());
        Assert.Equal(new[]{"reject","approve"},history);
    }
}
