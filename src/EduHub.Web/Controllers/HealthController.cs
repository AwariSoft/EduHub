using Microsoft.AspNetCore.Mvc;
using EduHub.Data;

namespace EduHub.Web.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    [HttpGet("ready")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Ready([FromServices] ApplicationDbContext database,CancellationToken ct)
    {
        if (await database.Database.CanConnectAsync(ct))
            return Ok(new { status = "Ready" });
        return StatusCode(StatusCodes.Status503ServiceUnavailable,new { status = "Unavailable" });
    }

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            status = "Healthy",
            timestamp = DateTime.UtcNow
        });
    }
}
