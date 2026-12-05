using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Commerce;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public partial class MediaSecurityTests
{
    [Fact]
    public async Task Reports_count_settlements_and_refunds_on_separate_days_without_merging_currencies()
    {
        var instructor=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var course=await SeedCourseAsync(instructor.Id,CourseStatus.Published);
        var student=await _factory.CreateUserAsync($"report-{Guid.NewGuid():N}@eduhub.test",RoleNames.Student,true);
        var day=new DateTime(2035,1,7,12,0,0,DateTimeKind.Utc);
        await _factory.RunAsync(async sp =>
        {
            var db=sp.GetRequiredService<ApplicationDbContext>();
            foreach (var currency in new[]{"USD","EUR"})
            {
                var order=db.Add(new Order { StudentId=student,ReceiptNumber="EH-"+Guid.NewGuid().ToString("N")[..10],
                    Currency=currency,Total=100,ListTotal=100,CommissionPercent=20,CreatedAtUtc=day,PaidAtUtc=day,
                    Status=currency=="USD"?OrderStatus.PartiallyRefunded:OrderStatus.Paid,RefundedTotal=currency=="USD"?20:0 }).Entity;
                var item=new OrderItem { CourseId=course.CourseId,CourseTitle="Report course",InstructorProfileId=instructor.Id,
                    LineNumber=1,ListPrice=100,PricePaid=100,CommissionPercent=20,PlatformFee=20,InstructorEarning=80 };
                order.Items.Add(item);
                if(currency=="USD")
                    db.Add(new OrderRefund { Order=order,Amount=20,Currency=currency,CreatedAtUtc=day.AddDays(1),
                        StripeRefundId="re_"+Guid.NewGuid().ToString("N"),
                        ItemRefunds=[new OrderItemRefund { OrderItem=item,Amount=20,PlatformFeeReversed=4,InstructorEarningReversed=16 }] });
            }
            var enrollment=db.Add(new Enrollment { StudentId=student,CourseId=course.CourseId,EnrolledAtUtc=day }).Entity;
            await db.SaveChangesAsync();
            db.Add(new LessonProgress { EnrollmentId=enrollment.EnrollmentId,LessonId=course.LessonA1,CompletedAtUtc=day });
            await db.SaveChangesAsync();
        });

        var from=DateOnly.FromDateTime(day);
        var report=await _factory.QueryAsync(sp=>sp.GetRequiredService<PlatformReportingService>().GetAsync(from,from.AddDays(1),default));
        Assert.Equal(3,report.Revenue.Count);
        Assert.Equal(100,report.Revenue.Single(x=>x.Currency=="EUR").Net);
        Assert.Equal(-20,report.Revenue.Single(x=>x.Date==day.Date.AddDays(1)).Net);
        Assert.Equal(80,report.Courses.Single(x=>x.Currency=="USD").Net);
        Assert.Equal(64,report.Earnings.Single(x=>x.Currency=="USD").Earnings);
        Assert.Equal(1,Assert.Single(report.Completion).Enrolled);
        Assert.Equal(1,Assert.Single(report.Engagement).Students);
    }
}
