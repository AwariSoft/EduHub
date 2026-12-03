using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Paths;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
namespace EduHub.Tests.Integration.Catalog;
public sealed class LearningPathsRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    [Fact]
    public async Task Learning_paths_preserve_order_membership_visibility_and_course_access()
    {
        var instructor = await factory.CreateUserAsync("r51-instructor@eduhub.test",RoleNames.Instructor,true);
        var student = await factory.CreateUserAsync("r51-student@eduhub.test",RoleNames.Student,true);
        var other = await factory.CreateUserAsync("r51-other@eduhub.test",RoleNames.Student,true);
        var ids = await factory.QueryAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>(); var now=DateTime.UtcNow;
            db.InstructorProfiles.Add(new() { InstructorProfileId=instructor,ApprovalStatus=InstructorApprovalStatus.Approved,AppliedAtUtc=now });
            var category=new Category { Name="R51 category",Slug="r51-category" }; db.Categories.Add(category); await db.SaveChangesAsync();
            Course Make(string suffix,CourseStatus status) => new() { InstructorProfileId=instructor,CategoryId=category.CategoryId,Code="R51-"+suffix,Slug="r51-"+suffix,Title="R51 "+suffix,Description="R51 course metadata",Level=CourseLevel.Beginner,Status=status,Price=25m,CreatedAtUtc=now,UpdatedAtUtc=now,PublishedAtUtc=status==CourseStatus.Published?now:null };
            var first=Make("first",CourseStatus.Published); var second=Make("second",CourseStatus.Published); var hidden=Make("hidden",CourseStatus.Draft);
            db.Courses.AddRange(first,second,hidden); await db.SaveChangesAsync();
            return (First:first.CourseId,Second:second.CourseId,Hidden:hidden.CourseId);
        });
        PathEdit Edit(string courses,bool published=true) => new(){Title="R51 roadmap",Description="Practice and learn",Track="Development",Level=CourseLevel.Beginner,CourseIds=courses,IsPublished=published,Skills="HTML, CSS"};
        Assert.NotNull(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().SaveAsync(Edit($"{ids.First},{ids.First}"),default)));
        Assert.NotNull(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().SaveAsync(Edit($"{ids.Hidden}"),default)));
        Assert.Null(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().SaveAsync(Edit($"{ids.Second},{ids.First}"),default)));
        var path = Assert.Single((await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().BrowseAsync(null,q:"R51 roadmap"))).Paths);
        Assert.Equal(new[]{ids.Second,ids.First},path.Steps.Select(x=>x.Id).ToArray());
        Assert.False(path.Joined); Assert.Equal(0,path.Percent);
        Assert.True(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().MembershipAsync(path.Id,student,true)));
        Assert.True(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().MembershipAsync(path.Id,student,true)));
        Assert.True(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().SetSavedAsync(path.Id,student,true)));
        Assert.True(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().SetSavedAsync(path.Id,student,true)));
        var joined=Assert.Single((await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().BrowseAsync(student,tab:"mine"))).Paths);
        Assert.True(joined.Joined); Assert.True(joined.Saved); Assert.All(joined.Steps,x=>Assert.False(x.HasAccess));
        Assert.Empty((await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().BrowseAsync(other,tab:"saved"))).Paths);
        Assert.Single((await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().BrowseAsync(student,tab:"saved"))).Paths);
        Assert.Equal(0,await factory.QueryAsync(sp=>sp.GetRequiredService<ApplicationDbContext>().Enrollments.CountAsync(e=>e.StudentId==student)));
        var reordered=Edit($"{ids.First},{ids.Second}"); reordered.Id=path.Id;
        Assert.NotNull(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().SaveAsync(reordered,default)));
        await factory.RunAsync(async sp=>{var db=sp.GetRequiredService<ApplicationDbContext>();db.Enrollments.Add(new(){StudentId=student,CourseId=ids.Second,Status=EnrollmentStatus.Completed,PricePaid=25m,EnrolledAtUtc=DateTime.UtcNow,CompletedAtUtc=DateTime.UtcNow});await db.SaveChangesAsync();});
        Assert.Equal(50,(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().GetAsync(path.Id,student)))!.Percent);
        await factory.RunAsync(async sp=>{var db=sp.GetRequiredService<ApplicationDbContext>();var e=await db.Enrollments.SingleAsync(x=>x.StudentId==student&&x.CourseId==ids.Second);e.Status=EnrollmentStatus.Revoked;e.RevokedAtUtc=DateTime.UtcNow;e.RevokedReason="Test refund";await db.SaveChangesAsync();});
        Assert.Equal(0,(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().GetAsync(path.Id,student)))!.Percent);
        using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        var html=await client.GetStringAsync($"/learning-paths/{path.Id}"); Assert.Contains("R51 roadmap",html); Assert.Contains("R51 second",html);
        using var admin=await client.GetAsync("/Admin/LearningPaths"); Assert.Equal(HttpStatusCode.Redirect,admin.StatusCode);
        using var join=await client.PostAsync($"/learning-paths/{path.Id}/join",new FormUrlEncodedContent(Array.Empty<KeyValuePair<string,string>>())); Assert.True(join.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized);
        await factory.RunAsync(async sp=>{var db=sp.GetRequiredService<ApplicationDbContext>();var c=await db.Courses.SingleAsync(x=>x.CourseId==ids.First);c.IsDeleted=true;await db.SaveChangesAsync();});
        Assert.Null(await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().GetAsync(path.Id,student)));
        Assert.Empty((await factory.QueryAsync(sp=>sp.GetRequiredService<LearningPathService>().BrowseAsync(null,q:"R51 roadmap"))).Paths);
        using var missing=await client.GetAsync($"/learning-paths/{path.Id}"); Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
    }
}
