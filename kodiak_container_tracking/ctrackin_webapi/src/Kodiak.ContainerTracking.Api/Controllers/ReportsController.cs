using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Kodiak.ContainerTracking.Api.Controllers;
[Route("api/reports"),Authorize(Policy="ReportsAccess")]
public sealed class ReportsController(ReportService service):ApiControllerBase
{
    [HttpGet("options")]
    public async Task<ActionResult<ReportOptions>> Options(CancellationToken ct){Response.Headers.CacheControl="no-store";return Ok(await service.OptionsAsync(ct));}
    [HttpGet("{kind}")]
    public async Task<ActionResult<ReportResponse>> Read(string kind,[FromQuery] ReportFilters filters,CancellationToken ct,[FromQuery] int page=1,[FromQuery] int pageSize=25){
        Response.Headers.CacheControl="no-store";return Ok(await service.ReadAsync(kind,filters,page,pageSize,false,ct));
    }
    [HttpGet("{kind}/export")]
    public async Task<ActionResult<ReportResponse>> Export(string kind,[FromQuery] ReportFilters filters,CancellationToken ct){
        Response.Headers.CacheControl="no-store";return Ok(await service.ReadAsync(kind,filters,1,100,true,ct));
    }
}
