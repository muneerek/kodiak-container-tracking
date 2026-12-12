using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Kodiak.ContainerTracking.Api.Controllers;

[Route("api/consignees/{id:int:min(1)}/logo")]
[Authorize]
public sealed class ConsigneeLogosController(IPartyService consignees, IEmployeePhotoStorage storage, Kodiak.ContainerTracking.DataAccess.Repositories.IUserManagementRepository users, ICurrentActor actor) : ApiControllerBase
{
    private async Task RequireAccess(int id,CancellationToken ct){
        if(actor.IsAdmin)return;
        var user=actor.UserId is long userId?await users.GetUserAsync(userId,ct):null;
        if(user?.UserType!=Kodiak.ContainerTracking.DataAccess.Entities.UserType.Consignee || user.LinkedUniqueId!=id)throw new Kodiak.ContainerTracking.Business.Exceptions.BusinessException(403,"forbidden","Only your own company logo is available.");
    }
    [HttpGet]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        await RequireAccess(id,ct);
        var consignee = await consignees.GetAsync(Kodiak.ContainerTracking.DataAccess.Entities.PartyType.Consignee, id, ct);
        if (consignee.Logo?.StartsWith("consignees/", StringComparison.Ordinal) != true) return NotFound();
        var photo = await storage.OpenAsync(consignee.Logo, ct);
        if (photo == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store"; Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo.Content, photo.ContentType);
    }
    [HttpPut]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<ActionResult<PartyResponse>> Upload(int id, IFormFile photo, CancellationToken ct)
    {
        await RequireAccess(id,ct);
        var version = ExpectedVersion();
        await consignees.GetAsync(Kodiak.ContainerTracking.DataAccess.Entities.PartyType.Consignee, id, ct);
        await using var input = photo.OpenReadStream();
        var path = await storage.SaveAsync(input, ct, "consignees");
        try
        {
            var consignee = await consignees.SetConsigneeLogoAsync(id, version, path, ct);
            SetEtag(consignee.Version); return Ok(consignee);
        }
        catch { await storage.DeleteAsync(path, CancellationToken.None); throw; }
    }
    [HttpDelete]
    public async Task<ActionResult<PartyResponse>> Remove(int id, CancellationToken ct)
    {
        await RequireAccess(id,ct);
        var consignee = await consignees.SetConsigneeLogoAsync(id, ExpectedVersion(), null, ct);
        SetEtag(consignee.Version); return Ok(consignee);
    }
}
