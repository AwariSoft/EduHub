using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Areas.Admin.Controllers;

public record PaymentRow(int Id,string Receipt,string Student,OrderStatus Status,string Currency,decimal Total,
    decimal Refunded,DateTime Created,DateTime? Paid, int StudentId = 0, string? StudentEmail = null);
public record PaymentLine(string Title,decimal Amount,decimal Commission,decimal Earnings);
public record PaymentRefund(string Reference,decimal Amount,DateTime Date);
public record PaymentDetails(PaymentRow Order,string? ProviderReference,List<PaymentLine> Items,List<PaymentRefund> Refunds);

public sealed class PaymentsController(ApplicationDbContext db) : AdminAreaController
{
    private IQueryable<Order> Orders => db.Orders.AsNoTracking();

    [HttpGet]
    public async Task<IActionResult> Index(string? q,OrderStatus? status,int page=1,CancellationToken ct=default, DateTime? since=null)
    {
        if (!ModelState.IsValid) return BadRequest();
        ViewData["Counts"] = await Orders.GroupBy(x=>x.Status).Select(g=>new { Status=g.Key, Count=g.Count() }).ToDictionaryAsync(x=>x.Status,x=>x.Count,ct);
        var orders = Orders;
        if (since.HasValue) orders = orders.Where(o => o.CreatedAtUtc >= since.Value);
        ViewData["Since"] = since?.ToString("yyyy-MM-dd");
        if (status.HasValue) orders = orders.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(q)) orders = orders.Where(o => o.ReceiptNumber.Contains(q) || o.Student.User.DisplayName.Contains(q) || db.OrderItems.IgnoreQueryFilters().Any(i=>i.OrderId==o.OrderId && i.CourseTitle.Contains(q)));
        page = Math.Clamp(page,1,10000);
        ViewData["Page"]=page;
        ViewData["Status"]=status;
        ViewData["Search"]=q;
        var rows = await orders.OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.OrderId).Skip((page-1)*25).Take(26)
            .Select(o => new PaymentRow(o.OrderId,o.ReceiptNumber,o.Student.User.DisplayName,o.Status,o.Currency,o.Total,o.RefundedTotal,o.CreatedAtUtc,o.PaidAtUtc,o.StudentId,o.Student.User.Email)).ToListAsync(ct);
        var ids = rows.Select(x=>x.Id).ToList();
        var titles = await db.OrderItems.IgnoreQueryFilters().AsNoTracking().Where(x=>ids.Contains(x.OrderId)).OrderBy(x=>x.LineNumber).Select(x=>new {x.OrderId,x.CourseTitle}).ToListAsync(ct);
        ViewData["CourseTitles"] = titles.GroupBy(x=>x.OrderId).ToDictionary(g=>g.Key,g=>string.Join(", ",g.Select(x=>x.CourseTitle)));
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var order = await Orders.Where(o => o.OrderId == id).Select(o => new
        {
            Header = new PaymentRow(o.OrderId,o.ReceiptNumber,o.Student.User.DisplayName,o.Status,o.Currency,o.Total,o.RefundedTotal,o.CreatedAtUtc,o.PaidAtUtc,o.StudentId,o.Student.User.Email),
            o.StripePaymentIntentId
        }).SingleOrDefaultAsync(ct);
        if (order == null) return NotFound();
        var items = await db.OrderItems.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrderId == id).OrderBy(i => i.LineNumber)
            .Select(i => new PaymentLine(i.CourseTitle,i.PricePaid,i.PlatformFee,i.InstructorEarning)).ToListAsync(ct);
        var refunds = await db.OrderRefunds.AsNoTracking().Where(r => r.OrderId == id).OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new PaymentRefund(r.StripeRefundId,r.Amount,r.CreatedAtUtc)).ToListAsync(ct);
        return View(new PaymentDetails(order.Header,order.StripePaymentIntentId,items,refunds));
    }
}
