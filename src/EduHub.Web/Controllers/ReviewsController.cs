using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Exceptions;
using EduHub.Services.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Controllers;

[Authorize]
public sealed class ReviewsController(ReviewService reviews, ICurrentUser user) : Controller
{
    [HttpPost, Authorize(Policy = Policies.StudentOnly)]
    public Task<IActionResult> Save(int courseId,int stars,string? body,CancellationToken ct) =>
        Change(courseId,() => reviews.SaveAsync(user.UserId!.Value,courseId,stars,body,ct));

    [HttpPost]
    public Task<IActionResult> Vote(int courseId,int id,bool helpful,CancellationToken ct) =>
        Change(courseId,() => reviews.VoteAsync(user.UserId!.Value,courseId,id,helpful,ct));

    [HttpPost]
    public Task<IActionResult> Remove(int courseId,int id,CancellationToken ct) =>
        Change(courseId,() => reviews.RemoveAsync(user.UserId!.Value,courseId,id,User.IsInRole(Roles.Admin),ct));

    private async Task<IActionResult> Change(int courseId,Func<Task> action)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await action(); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        catch (ValidationException ex) { TempData["Error"] = ex.Message; }
        return Redirect(Url.Action("Details","Catalog",new { id=courseId }) + "#reviews");
    }
}
