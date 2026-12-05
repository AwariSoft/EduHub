using System.ComponentModel.DataAnnotations;
using System.Net;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Exceptions;
using EduHub.Services.Quizzes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public partial class MediaSecurityTests
{
    [Fact]
    public async Task Authored_quizzes_grade_all_types_preserve_retries_and_gate_course_completion()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed = await SeedCourseAsync(owner.Id);
        var email = $"quiz-{Guid.NewGuid():N}@eduhub.test";
        var student = await _factory.CreateUserAsync(email, RoleNames.Student, true);
        var other = await _factory.CreateUserAsync($"other-{Guid.NewGuid():N}@eduhub.test", RoleNames.Student, true);
        using var instructor = await SignInAsync(owner);
        async Task Author(string action, int? section, params (string Key,string Value)[] fields)
        {
            var query = $"?courseId={seed.CourseId}" + (section.HasValue ? $"&sectionId={section}" : "");
            var data = fields.ToDictionary(f => f.Key,f => f.Value);
            data.Add("__RequestVerificationToken",await AntiforgeryTokenAsync(instructor,"/Instructor/Quizzes/Edit"+query));
            var response = await instructor.PostAsync("/Instructor/Quizzes/"+action+query,new FormUrlEncodedContent(data));
            Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        }
        await Author("Save",seed.SectionA,("title","Section check"),("threshold","70"),("required","true"));
        await Author("Question",seed.SectionA,("kind","TrueFalse"),("prompt","A test can verify a rule."),
            ("explanation","Rule explanation"),("points","1"),("correctChoice","1"));
        await Author("Save",null,("title","Final assessment"),("threshold","80"),("required","true"));
        await Author("Question",null,("kind","MultipleChoice"),("prompt","Select the first letter."),
            ("explanation","First letter explanation"),("points","1"),("choices","A\nB"),("correctChoice","1"));
        await Author("Question",null,("kind","FillInBlank"),("prompt","Enter the keyword."),("explanation","Keyword explanation"),
            ("points","2"),("choices","SecretWord\nAlternative"));
        var ids = await _factory.QueryAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var course = await db.Courses.SingleAsync(c => c.CourseId == seed.CourseId);
            course.Status = CourseStatus.Published;
            var enrollment = db.Enrollments.Add(new Enrollment { CourseId = seed.CourseId, StudentId = student, EnrolledAtUtc = DateTime.UtcNow }).Entity;
            await db.SaveChangesAsync();
            var quizzes = await db.Set<Quiz>().Where(q => q.CourseId == seed.CourseId).OrderBy(q => q.Id).ToListAsync();
            return (Section: quizzes[0].Id, Final: quizzes[1].Id, Enrollment: enrollment.EnrollmentId);
        });
        async Task<int> Start(int quiz) => await _factory.QueryAsync(sp =>
            sp.GetRequiredService<StudentQuizService>().StartAsync(student,seed.CourseId,quiz,default));
        async Task<AttemptPage> Read(int attempt) => await _factory.QueryAsync(sp =>
            sp.GetRequiredService<StudentQuizService>().ReadAsync(student,seed.CourseId,attempt,default));
        async Task Submit(int attempt, Dictionary<int,string> answers) => await _factory.RunAsync(sp =>
            sp.GetRequiredService<StudentQuizService>().SubmitAsync(student,seed.CourseId,attempt,answers,default));
        await Assert.ThrowsAsync<ValidationException>(() => Start(ids.Section));
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            foreach (var id in new[]{seed.LessonA1,seed.LessonA2,seed.LessonB1})
                db.LessonProgresses.Add(new LessonProgress { EnrollmentId=ids.Enrollment,LessonId=id,CompletedAtUtc=DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        await Assert.ThrowsAsync<ValidationException>(() => Start(ids.Final));
        var s = await Start(ids.Section);
        await Submit(s,new() { [(await Read(s)).Questions.Single().Id]="True" });
        var first = await Start(ids.Final);
        Assert.Equal(first, await Start(ids.Final));
        var questions = (await Read(first)).Questions;
        Assert.All(questions,q => { Assert.Null(q.Answer); Assert.Null(q.Explanation); });
        Assert.Empty(questions[1].Choices);
        using var client = await SignInAsync(new Account(student,email));
        var attemptHtml = await client.GetStringAsync($"/Student/Quizzes/Attempt?courseId={seed.CourseId}&id={first}");
        Assert.DoesNotContain("SecretWord",attemptHtml);
        var failing = new Dictionary<int,string>{[questions[0].Id]="B",[questions[1].Id]="wrong"};
        await Submit(first,failing);
        var result = await Read(first);
        Assert.False(result.Passed);
        Assert.Equal(0,result.Score);
        Assert.Equal("Keyword explanation", result.Questions[1].Explanation);
        await Assert.ThrowsAsync<NotFoundException>(() => _factory.QueryAsync(sp =>
            sp.GetRequiredService<StudentQuizService>().ReadAsync(other,seed.CourseId,first,default)));
        var second = await Start(ids.Final);
        var answers = new Dictionary<int,string>{[questions[0].Id]="A",[questions[1].Id]="  aLtErNaTiVe  "};
        await Assert.ThrowsAsync<NotFoundException>(() => _factory.RunAsync(sp =>
            sp.GetRequiredService<StudentQuizService>().SubmitAsync(other,seed.CourseId,second,answers,default)));
        await Submit(second,answers);
        await Submit(second,answers);
        var pass = await Read(second);
        Assert.True(pass.Passed);
        Assert.Equal(100,pass.Score);
        Assert.Equal(2,pass.History.Count);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var enrollment = await db.Enrollments.FindAsync(ids.Enrollment);
            Assert.Equal(EnrollmentStatus.Completed,enrollment!.Status);
            Assert.NotNull(enrollment.CompletedAtUtc);
            Assert.Equal(1,await db.Notifications.CountAsync(n => n.UserId==student && n.Type==NotificationType.CourseCompleted));
        });
    }
}
