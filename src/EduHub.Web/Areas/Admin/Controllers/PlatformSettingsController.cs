using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class PlatformSettingsController(ApplicationDbContext db,IOptions<CommerceOptions> defaults,ICurrentUser actor,IClock clock) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var setting=await db.Set<PlatformSetting>().AsNoTracking().SingleOrDefaultAsync(s=>s.Id==PlatformSetting.CurrentId,ct);
        ViewData["Currency"]=defaults.Value.Currency;
        return View(setting?.CommissionPercent ?? defaults.Value.CommissionPercent);
    }

    [HttpPost]
    public async Task<IActionResult> Save(decimal? commission,CancellationToken ct)
    {
        if (!ModelState.IsValid || commission is not (>= 0 and <= 100) || decimal.Round(commission.Value,2)!=commission)
        {
            TempData["Error"]="Enter a commission from 0 to 100 with at most two decimal places.";
            return RedirectToAction(nameof(Index));
        }
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await db.Set<PlatformSetting>().FromSqlInterpolated(
            $"SELECT * FROM dbo.PlatformSetting WITH (UPDLOCK,HOLDLOCK) WHERE Id = {PlatformSetting.CurrentId}").SingleOrDefaultAsync(ct)
            ?? db.Add(new PlatformSetting { Id=PlatformSetting.CurrentId }).Entity;
        row.CommissionPercent=commission.Value;
        db.Add(new AdminAuditEntry { ActorId=actor.UserId!.Value,Action="update commission",Subject="Platform:Commission",
            Reason=commission.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),OccurredAtUtc=clock.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["Success"]="Commission updated for new orders.";
        return RedirectToAction(nameof(Index));
    }
}
