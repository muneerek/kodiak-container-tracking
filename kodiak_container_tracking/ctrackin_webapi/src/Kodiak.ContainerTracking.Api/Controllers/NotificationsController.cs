using Kodiak.ContainerTracking.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Kodiak.ContainerTracking.Api.Controllers;
[Route("api/notifications"),Authorize]
public sealed class NotificationsController(NotificationService service):ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NotificationPage>> List(CancellationToken ct,[FromQuery]int page=1,[FromQuery]int pageSize=10,[FromQuery]bool unreadOnly=false){Response.Headers.CacheControl="no-store";return Ok(await service.ListAsync(page,pageSize,unreadOnly,ct));}
    [HttpGet("unread-count")]
    public async Task<IActionResult> Count(CancellationToken ct){Response.Headers.CacheControl="no-store";return Ok(new{unreadCount=await service.CountAsync(ct)});}
    [HttpPut("{id:long:min(1)}/read")]
    public async Task<IActionResult> Read(long id,CancellationToken ct){await service.ReadAsync(id,ct);return NoContent();}
    [HttpPut("read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken ct){await service.ReadAllAsync(ct);return NoContent();}
}
