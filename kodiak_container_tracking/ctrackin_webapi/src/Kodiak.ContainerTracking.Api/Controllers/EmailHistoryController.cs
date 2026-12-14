using Kodiak.ContainerTracking.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Kodiak.ContainerTracking.Api.Controllers;

[Route("api/email/history"), Authorize(Policy="UsersManage")]
public sealed class EmailHistoryController(EmailHistoryService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct, int page=1, int pageSize=25, string? status=null, string? search=null)
    {
        Response.Headers.CacheControl="no-store";
        return Ok(await service.ListAsync(ct,page,pageSize,status,search));
    }
    [HttpPost("{id:long}/resend")]
    public async Task<IActionResult> Resend(long id,CancellationToken ct)
    {
        Response.Headers.CacheControl="no-store";
        return Ok(await service.ResendAsync(id,ct));
    }
}
