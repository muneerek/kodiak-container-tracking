using Kodiak.ContainerTracking.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Kodiak.ContainerTracking.Api.Controllers;
[Route("api/settings/email"),Authorize(Policy="UsersManage")]
public sealed class EmailSettingsController(EmailSettingsService service):ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<EmailSettingsResponse>> Get(CancellationToken ct){Response.Headers.CacheControl="no-store";return Ok(await service.GetAsync(ct));}
    [HttpPut]
    public async Task<ActionResult<EmailSettingsResponse>> Save(EmailSettingsRequest request,CancellationToken ct){
        Response.Headers.CacheControl="no-store";
        // Version zero represents a not-yet-created configuration.
        var version=Request.Headers.IfMatch.ToString()=="\"0\""?0:ExpectedVersion();
        return Ok(await service.SaveAsync(request,version,ct));
    }
}
