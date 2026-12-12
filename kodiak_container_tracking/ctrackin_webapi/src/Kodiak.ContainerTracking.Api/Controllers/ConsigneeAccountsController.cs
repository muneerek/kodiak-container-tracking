using Kodiak.ContainerTracking.Api.Infrastructure;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Kodiak.ContainerTracking.Api.Controllers;
[Route("api/consignees"),Authorize(Policy="UsersManage")]
public sealed class ConsigneeAccountsController(ConsigneeAccountService service,LoginEmailDelivery delivery):ApiControllerBase
{
    [HttpPost("with-login")]
    public async Task<ActionResult<ConsigneeAccountDelivery>> Create(CreateConsigneeWithLoginRequest request,CancellationToken ct)=>Ok(await Deliver(await service.CreateAsync(request,ct),request.Login,ct));
    [HttpGet("{id:int:min(1)}/logins")]
    public async Task<ActionResult<IReadOnlyList<ConsigneeLoginResponse>>> List(int id,CancellationToken ct){
        Response.Headers.CacheControl="no-store";var accounts=await service.ListAsync(id,ct);var result=new List<ConsigneeLoginResponse>();
        foreach(var account in accounts)result.Add(account with {Email=await delivery.StatusAsync(account.AppUserId,ct)});return Ok(result);
    }
    [HttpPost("{id:int:min(1)}/logins/{userId:int:min(1)}/resend")]
    public async Task<ActionResult<EmailDelivery>> Resend(int id,int userId,CancellationToken ct){
        Response.Headers.CacheControl="no-store";return Ok(await delivery.SendAsync(id,userId,ct));
    }
    [HttpPost("{id:int:min(1)}/login")]
    public async Task<ActionResult<ConsigneeAccountDelivery>> Add(int id,ConsigneeLoginRequest request,CancellationToken ct)=>Ok(await Deliver(await service.AddLoginAsync(id,request,ct),request,ct));
    [HttpPut("{id:int:min(1)}/logins/{userId:int:min(1)}")]
    public async Task<ActionResult<ConsigneeAccountDelivery>> Reset(int id,int userId,ConsigneeLoginRequest request,CancellationToken ct)=>Ok(await Deliver(await service.ResetAsync(id,userId,ExpectedVersion(),request,ct),request,ct));
    private async Task<ConsigneeAccountDelivery> Deliver(ConsigneeAccountResult result,ConsigneeLoginRequest request,CancellationToken ct){
        Response.Headers.CacheControl="no-store";
        var email=request.SendEmail?await delivery.SendAsync(result.Company.UniqueId,result.Login.AppUserId,ct):new EmailDelivery(false,"Login saved. Email delivery is pending; use Resend email when ready.","Pending");
        return new(result.Company,result.Login with {Email=await delivery.StatusAsync(result.Login.AppUserId,ct)},email);
    }
}
