using System.Globalization;
using System.Text;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class ReportsController(PlatformReportingService reports,IClock clock) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Sales(DateOnly? from,DateOnly? to,CancellationToken ct) =>
        await RenderAsync(from,to,false,false,ct);

    [HttpGet]
    public async Task<IActionResult> Revenue(DateOnly? from,DateOnly? to,CancellationToken ct) =>
        await RenderAsync(from,to,true,false,ct);

    [HttpGet]
    public async Task<IActionResult> Export(DateOnly? from,DateOnly? to,CancellationToken ct) =>
        await RenderAsync(from,to,false,true,ct);

    private async Task<IActionResult> RenderAsync(DateOnly? from,DateOnly? to,bool revenue,bool export,CancellationToken ct)
    {
        var today=DateOnly.FromDateTime(clock.UtcNow);
        var end=to ?? today;
        if (!ModelState.IsValid || end==DateOnly.MaxValue) return BadRequest("Enter a valid date range.");
        var start=from ?? (end.DayNumber>=29 ? end.AddDays(-29) : DateOnly.MinValue);
        if (start>end || end.DayNumber-start.DayNumber>365) return BadRequest("Select a date range of up to 366 days.");
        var report=await reports.GetAsync(start,end,ct);
        if (!export)
        {
            ViewData["Revenue"]=revenue;
            return View("Index",report);
        }
        var csv=new StringBuilder("UTC date,Currency,Settled orders,Gross sales,Confirmed refunds,Net revenue\r\n");
        foreach (var day in report.Revenue)
            csv.AppendFormat(CultureInfo.InvariantCulture,"{0:yyyy-MM-dd},{1},{2},{3},{4},{5}\r\n",day.Date,
                day.Currency,day.Orders,day.Sales,day.Refunds,day.Net);
        return File(Encoding.UTF8.GetBytes(csv.ToString()),"text/csv",$"eduhub-sales-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
    }
}
