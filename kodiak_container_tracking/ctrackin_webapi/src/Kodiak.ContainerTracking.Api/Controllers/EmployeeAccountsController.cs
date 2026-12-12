using Kodiak.ContainerTracking.Api.Infrastructure;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Kodiak.ContainerTracking.Api.Controllers;
[Route("api/employees"),Authorize(Policy="UsersManage")]
public sealed class EmployeeAccountsController(EmployeeAccountService service,LoginEmailDelivery delivery):ApiControllerBase
{
    [HttpPost("with-login")]
    public async Task<ActionResult<EmployeeAccountDelivery>> Create(CreateEmployeeWithLoginRequest request,CancellationToken ct)=>Ok(await Deliver(await service.CreateAsync(request,ct),request.Login,ct));
    [HttpGet("{id:int:min(1)}/logins")]
    public async Task<ActionResult<IReadOnlyList<EmployeeLoginResponse>>> List(int id,CancellationToken ct){
        Response.Headers.CacheControl="no-store";var accounts=await service.ListAsync(id,ct);var result=new List<EmployeeLoginResponse>();
        foreach(var account in accounts)result.Add(account with {Email=await delivery.StatusAsync(account.AppUserId,ct)});return Ok(result);
    }
    [HttpPost("{id:int:min(1)}/logins/{userId:int:min(1)}/resend")]
    public async Task<ActionResult<EmailDelivery>> Resend(int id,int userId,CancellationToken ct){
        Response.Headers.CacheControl="no-store";return Ok(await delivery.SendAsync(id,userId,ct,Kodiak.ContainerTracking.DataAccess.Entities.PartyType.Employee));
    }
    [HttpPost("{id:int:min(1)}/login")]
    public async Task<ActionResult<EmployeeAccountDelivery>> Add(int id,EmployeeLoginRequest request,CancellationToken ct)=>Ok(await Deliver(await service.AddLoginAsync(id,request,ct),request,ct));
    [HttpPut("{id:int:min(1)}/logins/{userId:int:min(1)}")]
    public async Task<ActionResult<EmployeeAccountDelivery>> Reset(int id,int userId,EmployeeLoginRequest request,CancellationToken ct)=>Ok(await Deliver(await service.ResetAsync(id,userId,ExpectedVersion(),request,ct),request,ct));
    private async Task<EmployeeAccountDelivery> Deliver(EmployeeAccountResult result,EmployeeLoginRequest request,CancellationToken ct){
        Response.Headers.CacheControl="no-store";
        var email=request.SendEmail?await delivery.SendAsync(result.Employee.UniqueId,result.Login.AppUserId,ct,Kodiak.ContainerTracking.DataAccess.Entities.PartyType.Employee):new EmailDelivery(false,"Login saved. Email delivery is pending; use Resend email when ready.","Pending");
        return new(result.Employee,result.Login with {Email=await delivery.StatusAsync(result.Login.AppUserId,ct)},email);
    }
}
