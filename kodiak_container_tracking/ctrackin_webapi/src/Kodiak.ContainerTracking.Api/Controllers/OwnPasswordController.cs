using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
namespace Kodiak.ContainerTracking.Api.Controllers;
[Route("api/profile/password"),Authorize]
public sealed class OwnPasswordController(OwnPasswordService service):ApiControllerBase
{
    [HttpPut,EnableRateLimiting("auth")]
    public async Task<IActionResult> Change(ChangeOwnPasswordRequest request,CancellationToken ct){await service.ChangeAsync(request,ct);return NoContent();}
}
