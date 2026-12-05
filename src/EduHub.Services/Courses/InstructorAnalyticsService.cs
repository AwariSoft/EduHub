using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
namespace EduHub.Services.Courses;
public sealed record AnalyticsCourse(int Id,string Title,bool Published);
public sealed record AnalyticsPoint(string Label,decimal Value);
public sealed record AnalyticsSeries(string Name,IReadOnlyList<AnalyticsPoint> Points);
public sealed record AnalyticsComparison(string Title,int Count);
public sealed record InstructorAnalyticsDto(IReadOnlyList<AnalyticsCourse> Courses,int? CourseId,string Period,int Total,int Published,int Completed,int Started,int NotStarted,double? Completion,IReadOnlyList<InstructorEarningsDto> Earnings,IReadOnlyList<AnalyticsPoint> Enrollments,IReadOnlyList<AnalyticsSeries> Revenue,IReadOnlyList<AnalyticsComparison> Comparison,IReadOnlyList<DetailSectionCompletion> Sections);
public sealed class InstructorAnalyticsService(ApplicationDbContext db, ICourseService courses)
{
 public async Task<InstructorAnalyticsDto> GetAsync(int owner,int? courseId,string? period,CancellationToken ct)
 {
  await courses.ListOwnedAsync(owner,ct);
  if(courseId.HasValue) await courses.GetOwnedAsync(owner,courseId.Value,ct);
  period=period is "30" or "90" or "365" ? period : "all";
  var now=DateTime.UtcNow; var since=period=="all"?DateTime.MinValue:now.AddDays(-int.Parse(period,CultureInfo.InvariantCulture));
  var options=await db.Courses.AsNoTracking().Where(c=>c.InstructorProfileId==owner).OrderBy(c=>c.Title).Select(c=>new AnalyticsCourse(c.CourseId,c.Title,c.Status==CourseStatus.Published)).ToListAsync(ct);
  var selected=options.Where(c=>!courseId.HasValue||c.Id==courseId.Value).ToList();
  var access=db.Enrollments.AsNoTracking().Where(e=>e.Course.InstructorProfileId==owner && (e.Status==EnrollmentStatus.Active||e.Status==EnrollmentStatus.Completed) && (!courseId.HasValue||e.CourseId==courseId.Value) && e.EnrolledAtUtc>=since && e.EnrolledAtUtc<=now);
  var counts=await access.GroupBy(e=>new {e.CourseId,e.Status}).Select(g=>new {g.Key.CourseId,g.Key.Status,Count=g.Count()}).ToListAsync(ct);
  var total=counts.Sum(x=>x.Count); var completed=counts.Where(x=>x.Status==EnrollmentStatus.Completed).Sum(x=>x.Count);
  var started=await access.CountAsync(e=>e.Status==EnrollmentStatus.Active && db.LessonProgresses.Any(p=>p.EnrollmentId==e.EnrollmentId && p.Lesson.Section.CourseId==e.CourseId),ct);
  var ratios=selected.Where(c=>c.Published||courseId.HasValue).Select(c=>new {Total=counts.Where(x=>x.CourseId==c.Id).Sum(x=>x.Count),Done=counts.Where(x=>x.CourseId==c.Id&&x.Status==EnrollmentStatus.Completed).Sum(x=>x.Count)}).Where(x=>x.Total>0).Select(x=>100.0*x.Done/x.Total).ToList();
  var months=await access.GroupBy(e=>new {e.EnrolledAtUtc.Year,e.EnrolledAtUtc.Month}).Select(g=>new {g.Key.Year,g.Key.Month,Count=g.Count()}).ToListAsync(ct);
  var credits=await db.OrderItems.AsNoTracking().Where(i=>i.InstructorProfileId==owner&&(!courseId.HasValue||i.CourseId==courseId.Value)&&(i.Order.Status==OrderStatus.Paid||i.Order.Status==OrderStatus.PartiallyRefunded||i.Order.Status==OrderStatus.Refunded)&&(i.Order.PaidAtUtc??i.Order.CreatedAtUtc)>=since&&(i.Order.PaidAtUtc??i.Order.CreatedAtUtc)<=now).GroupBy(i=>new {i.Order.Currency,Year=(i.Order.PaidAtUtc??i.Order.CreatedAtUtc).Year,Month=(i.Order.PaidAtUtc??i.Order.CreatedAtUtc).Month}).Select(g=>new {g.Key.Currency,g.Key.Year,g.Key.Month,Amount=g.Sum(i=>i.InstructorEarning)}).ToListAsync(ct);
  var refunds=await db.OrderItemRefunds.AsNoTracking().Where(r=>r.OrderItem.InstructorProfileId==owner&&(!courseId.HasValue||r.OrderItem.CourseId==courseId.Value)&&(r.OrderItem.Order.Status==OrderStatus.Paid||r.OrderItem.Order.Status==OrderStatus.PartiallyRefunded||r.OrderItem.Order.Status==OrderStatus.Refunded)&&r.OrderRefund.CreatedAtUtc>=since&&r.OrderRefund.CreatedAtUtc<=now).GroupBy(r=>new {r.OrderRefund.Currency,r.OrderRefund.CreatedAtUtc.Year,r.OrderRefund.CreatedAtUtc.Month}).Select(g=>new {g.Key.Currency,g.Key.Year,g.Key.Month,Amount=-g.Sum(r=>r.InstructorEarningReversed)}).ToListAsync(ct);
  var money=credits.Concat(refunds).ToList();
  var dates=months.Select(x=>new DateTime(x.Year,x.Month,1)).Concat(money.Select(x=>new DateTime(x.Year,x.Month,1))).ToList();
  var end=new DateTime(now.Year,now.Month,1);var start=period=="all"?(dates.Count==0?end:dates.Min()):new DateTime(since.Year,since.Month,1);
  var axis=new List<DateTime>();for(var month=start;month<=end;month=month.AddMonths(1))axis.Add(month);
  string Label(DateTime d)=>d.ToString("MMM yyyy",CultureInfo.InvariantCulture);
  var enrollment=months.Count==0?new List<AnalyticsPoint>():axis.Select(d=>new AnalyticsPoint(Label(d),months.Where(x=>x.Year==d.Year&&x.Month==d.Month).Sum(x=>x.Count))).ToList();
  var revenue=money.GroupBy(x=>x.Currency).OrderBy(g=>g.Key).Select(g=>new AnalyticsSeries(g.Key,axis.Select(d=>new AnalyticsPoint(Label(d),g.Where(x=>x.Year==d.Year&&x.Month==d.Month).Sum(x=>x.Amount))).ToList())).ToList();
  var totals=money.GroupBy(x=>x.Currency).OrderBy(g=>g.Key).Select(g=>new InstructorEarningsDto(g.Key,g.Sum(x=>x.Amount))).ToList();
  var comparison=selected.Select(c=>new AnalyticsComparison(c.Title,counts.Where(x=>x.CourseId==c.Id).Sum(x=>x.Count))).ToList();
  var sections=new List<DetailSectionCompletion>();
  if(courseId.HasValue){var sectionRows=await db.Sections.AsNoTracking().Where(s=>s.CourseId==courseId.Value&&s.Course.InstructorProfileId==owner).OrderBy(s=>s.OrderIndex).Select(s=>new {s.SectionId,s.Title,Count=s.Lessons.Count}).ToListAsync(ct);foreach(var module in sectionRows){var done=module.Count==0?0:await access.CountAsync(e=>db.LessonProgresses.Count(p=>p.EnrollmentId==e.EnrollmentId&&p.Lesson.SectionId==module.SectionId)==module.Count,ct);sections.Add(new DetailSectionCompletion(module.Title,total==0||module.Count==0?null:(int)Math.Round(100.0*done/total)));}}
  return new InstructorAnalyticsDto(options,courseId,period,total,selected.Count(c=>c.Published),completed,started,total-completed-started,ratios.Count==0?null:ratios.Average(),totals,enrollment,revenue,comparison,sections);
 }
}
