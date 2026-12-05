using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Exceptions;
using EduHub.Services.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public partial class MediaSecurityTests
{
    [Fact]
    public async Task Reviews_require_progress_and_preserve_aggregates_ownership_and_unique_votes()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var course = await SeedCourseAsync(owner.Id,CourseStatus.Published);
        var author = await _factory.CreateUserAsync($"review-{Guid.NewGuid():N}@eduhub.test",RoleNames.Student,true);
        var voter = await _factory.CreateUserAsync($"vote-{Guid.NewGuid():N}@eduhub.test",RoleNames.Student,true);
        Task Save(int stars,string body) => _factory.RunAsync(sp => sp.GetRequiredService<ReviewService>()
            .SaveAsync(author,course.CourseId,stars,body,default));
        await Assert.ThrowsAsync<ForbiddenException>(() => Save(5,"Great"));
        await _factory.RunAsync(async sp =>
        {
            var db=sp.GetRequiredService<ApplicationDbContext>();
            var enrollment=db.Add(new Enrollment { StudentId=author,CourseId=course.CourseId,EnrolledAtUtc=DateTime.UtcNow }).Entity;
            await db.SaveChangesAsync();
            await Assert.ThrowsAsync<ForbiddenException>(() => Save(5,"Too early"));
            db.Add(new LessonProgress { EnrollmentId=enrollment.EnrollmentId,LessonId=course.LessonA1,CompletedAtUtc=DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        await Save(5,"Original review");
        await Save(3,"<em>Updated review</em>");
        var id=await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Set<CourseReview>()
            .Where(r=>r.CourseId==course.CourseId).Select(r=>r.Id).SingleAsync());
        Task Vote(int user) => _factory.RunAsync(sp=>sp.GetRequiredService<ReviewService>().VoteAsync(user,course.CourseId,id,true,default));
        await Task.WhenAll(Vote(voter),Vote(voter));
        await Assert.ThrowsAsync<ForbiddenException>(()=>Vote(author));
        await Assert.ThrowsAsync<NotFoundException>(()=>_factory.RunAsync(sp=>sp.GetRequiredService<ReviewService>().RemoveAsync(voter,course.CourseId,id,false,default)));
        var html=await NewClient().GetStringAsync($"/courses/{course.CourseId}");
        Assert.Contains("&lt;em&gt;Updated review&lt;/em&gt;",html);
        Assert.Contains("Helpful (1)",html);
        await _factory.RunAsync(async sp =>
        {
            var db=sp.GetRequiredService<ApplicationDbContext>();
            var row=await db.Courses.SingleAsync(c=>c.CourseId==course.CourseId);
            Assert.Equal(1,row.ReviewCount);
            Assert.Equal(3m,row.AverageRating);
            await sp.GetRequiredService<ReviewService>().RemoveAsync(author,course.CourseId,id,false,default);
            await db.Entry(row).ReloadAsync();
            Assert.Equal(0,row.ReviewCount);
            Assert.Equal(0m,row.AverageRating);
        });
    }
}
