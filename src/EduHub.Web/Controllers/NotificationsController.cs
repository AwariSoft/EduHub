using EduHub.Data;
using EduHub.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController(ApplicationDbContext db, ICurrentUser current, IClock clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, bool unread = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest();
        page = Math.Clamp(page,1,10000);
        ViewData["Page"] = page;
        ViewData["Unread"] = unread;
        var owned = db.Notifications.AsNoTracking().Where(n => n.UserId == current.UserId);
        ViewData["TotalCount"] = await owned.CountAsync(ct);
        ViewData["UnreadCount"] = await owned.CountAsync(n => n.ReadAtUtc == null, ct);
        return View(await owned.Where(n => !unread || n.ReadAtUtc == null)
            .OrderByDescending(n => n.CreatedAtUtc).ThenByDescending(n => n.NotificationId)
            .Skip((page-1)*20).Take(21).ToListAsync(ct));
    }

    [HttpPost]
    public async Task<IActionResult> Read(int? id, CancellationToken ct, bool unread = false)
    {
        if (!ModelState.IsValid) return BadRequest();
        await db.Notifications.Where(n => n.UserId == current.UserId && n.ReadAtUtc == null
            && (!id.HasValue || n.NotificationId == id))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAtUtc, clock.UtcNow),ct);
        return RedirectToAction(nameof(Index), unread ? new { unread = true } : null);
    }
}
