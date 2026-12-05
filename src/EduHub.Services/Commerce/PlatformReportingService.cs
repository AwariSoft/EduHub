using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Commerce;

public record RevenueDay(DateTime Date,string Currency,decimal Sales,decimal Refunds,int Orders)
{
    public decimal Net => Sales-Refunds;
}
public record CourseSales(string Course,string Currency,int Sales,decimal Net);
public record InstructorNet(string Instructor,string Currency,decimal Earnings);
public record CourseCompletion(string Course,int Enrolled,int Completed)
{
    public decimal Percent => Enrolled==0 ? 0 : Math.Round(100m*Completed/Enrolled,1);
}
public record EngagementDay(DateTime Date,int Students,int Lessons);
public record PlatformReport(DateOnly From,DateOnly To,List<RevenueDay> Revenue,List<CourseSales> Courses,
    List<InstructorNet> Earnings,List<CourseCompletion> Completion,List<EngagementDay> Engagement);

public sealed class PlatformReportingService(ApplicationDbContext db)
{
    public async Task<PlatformReport> GetAsync(DateOnly from,DateOnly to,CancellationToken ct)
    {
        var start=from.ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc);
        var end=to.AddDays(1).ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc);
        var orders=db.Orders.AsNoTracking().Where(o=>o.PaidAtUtc>=start && o.PaidAtUtc<end && o.Total>0 &&
            (o.Status==OrderStatus.Paid || o.Status==OrderStatus.Refunded || o.Status==OrderStatus.PartiallyRefunded));
        var refunds=db.OrderRefunds.AsNoTracking().Where(r=>r.CreatedAtUtc>=start && r.CreatedAtUtc<end);
        var dailySales=await orders.GroupBy(o=>new{Date=o.PaidAtUtc!.Value.Date,o.Currency})
            .Select(g=>new RevenueDay(g.Key.Date,g.Key.Currency,g.Sum(o=>o.Total),0,g.Count())).ToListAsync(ct);
        var dailyRefunds=await refunds.GroupBy(r=>new{Date=r.CreatedAtUtc.Date,r.Currency})
            .Select(g=>new RevenueDay(g.Key.Date,g.Key.Currency,0,g.Sum(r=>r.Amount),0)).ToListAsync(ct);
        var days=dailySales.Concat(dailyRefunds).GroupBy(x=>new{x.Date,x.Currency}).OrderBy(g=>g.Key.Date).ThenBy(g=>g.Key.Currency)
            .Select(g=>new RevenueDay(g.Key.Date,g.Key.Currency,g.Sum(x=>x.Sales),g.Sum(x=>x.Refunds),g.Sum(x=>x.Orders))).ToList();

        var lines=db.OrderItems.IgnoreQueryFilters().AsNoTracking().Where(i=>orders.Any(o=>o.OrderId==i.OrderId));
        var reversals=db.OrderItemRefunds.IgnoreQueryFilters().AsNoTracking()
            .Where(r=>refunds.Any(x=>x.OrderRefundId==r.OrderRefundId));
        var sold=await lines.GroupBy(i=>new{i.CourseId,i.CourseTitle,i.Order.Currency})
            .Select(g=>new {g.Key.CourseId,g.Key.CourseTitle,g.Key.Currency,Units=g.Count(),Net=g.Sum(i=>i.PricePaid)}).ToListAsync(ct);
        var returned=await reversals.GroupBy(r=>new{r.OrderItem.CourseId,r.OrderItem.CourseTitle,r.OrderRefund.Currency})
            .Select(g=>new {g.Key.CourseId,g.Key.CourseTitle,g.Key.Currency,Units=0,Net=-g.Sum(r=>r.Amount)}).ToListAsync(ct);
        var courseSales=sold.Concat(returned).GroupBy(x=>new{x.CourseId,x.Currency})
            .Select(g=>new CourseSales(g.First().CourseTitle,g.Key.Currency,g.Sum(x=>x.Units),g.Sum(x=>x.Net)))
            .OrderByDescending(x=>x.Sales).ThenBy(x=>x.Course).ToList();

        var earned=await lines.GroupBy(i=>new{i.InstructorProfileId,i.InstructorProfile.User.DisplayName,i.Order.Currency})
            .Select(g=>new {g.Key.InstructorProfileId,g.Key.DisplayName,g.Key.Currency,Net=g.Sum(i=>i.InstructorEarning)}).ToListAsync(ct);
        var reversed=await reversals.GroupBy(r=>new{r.OrderItem.InstructorProfileId,r.OrderItem.InstructorProfile.User.DisplayName,r.OrderRefund.Currency})
            .Select(g=>new {g.Key.InstructorProfileId,g.Key.DisplayName,g.Key.Currency,Net=-g.Sum(r=>r.InstructorEarningReversed)}).ToListAsync(ct);
        var earnings=earned.Concat(reversed).GroupBy(x=>new{x.InstructorProfileId,x.Currency})
            .Select(g=>new InstructorNet(g.First().DisplayName,g.Key.Currency,g.Sum(x=>x.Net))).OrderBy(x=>x.Instructor).ToList();

        var completion=await db.Enrollments.AsNoTracking()
            .Where(e=>e.EnrolledAtUtc>=start && e.EnrolledAtUtc<end && (e.Status==EnrollmentStatus.Active || e.Status==EnrollmentStatus.Completed))
            .GroupBy(e=>new{e.CourseId,e.Course.Title})
            .Select(g=>new CourseCompletion(g.Key.Title,g.Count(),g.Count(e=>e.Status==EnrollmentStatus.Completed))).ToListAsync(ct);
        var engagement=await db.LessonProgresses.AsNoTracking().Where(p=>p.CompletedAtUtc>=start && p.CompletedAtUtc<end)
            .GroupBy(p=>p.CompletedAtUtc.Date).OrderBy(g=>g.Key)
            .Select(g=>new EngagementDay(g.Key,g.Select(p=>p.Enrollment.StudentId).Distinct().Count(),g.Count())).ToListAsync(ct);
        return new(from,to,days,courseSales,earnings,completion,engagement);
    }
}
