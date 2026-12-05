using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class TagsController(ApplicationDbContext db,ICurrentUser actor,IClock clock) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q,CancellationToken ct)
    {
        ViewData["Search"]=q;
        return View(await db.Tags.AsNoTracking().Where(t=>q==null || t.Name.Contains(q)).OrderBy(t=>t.Name).ToListAsync(ct));
    }

    [HttpPost]
    public async Task<IActionResult> Save(int id,string? name,CancellationToken ct)
    {
        name=name?.Trim();
        if (!ModelState.IsValid || id<0 || name is not { Length: >= 1 and <= 64 })
        {
            TempData["Error"]="Enter a tag name of up to 64 characters.";
            return RedirectToAction(nameof(Index));
        }
        var tag=id==0 ? db.Tags.Add(new Tag()).Entity : await db.Tags.FindAsync([id],ct);
        if (tag==null) return NotFound();
        tag.Name=name;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
            db.Add(new AdminAuditEntry { ActorId=actor.UserId!.Value,Action=id==0?"create tag":"rename tag",
                Subject="Tag:"+tag.TagId,Reason=name,OccurredAtUtc=clock.UtcNow });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            TempData["Success"]="Tag saved.";
        }
        catch (DbUpdateException) { TempData["Error"]="The tag could not be saved. Check that its name is unique and retry."; }
        return RedirectToAction(nameof(Index));
    }
}
