using System.Globalization;
using Kodiak.ContainerTracking.Business.Configuration;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Repositories;
using Microsoft.Extensions.Options;
namespace Kodiak.ContainerTracking.Business.Services;
public interface ICredentialMailer {
    Task<EmailDelivery> SendAsync(string recipient,string company,string userName,string password,CancellationToken ct);
}
public interface ILoginEmailQueue {
    Task EnqueueAsync(ApplicationUser user,string password,CancellationToken ct);
}
public sealed class ConsigneeAccountService(IPartyRepository parties,IUserManagementRepository users,IAuthenticationRepository authentication,IMasterRepository masters,
    IUnitOfWork work,IPasswordService passwords,ICurrentActor actor,IOptions<UniqueCodeOptions> codes,ILoginEmailQueue emailQueue)
{
    private void RequireAdmin(){if(!actor.IsAdmin)throw new BusinessException(403,"forbidden","Administrator access is required.");}
    private static void Validate(ConsigneeLoginRequest request){
        ServiceValidation.Validate(request);
        if(request.Password!=request.ConfirmPassword)throw new BusinessException(400,"password_mismatch","Password and confirmation must match.");
    }
    private async Task<Consignee> Find(int id,CancellationToken ct)=>
        (await parties.GetReferenceAsync(id,ct))?.Consignee??throw new BusinessException(404,"consignee_not_found","Consignee was not found.");
    public async Task<IReadOnlyList<ConsigneeLoginResponse>> ListAsync(int id,CancellationToken ct){RequireAdmin();await Find(id,ct);return (await users.GetLinkedUsersAsync(id,ct)).Where(x=>x.UserType==UserType.Consignee).Select(Map).ToArray();}
    public Task<ConsigneeAccountResult> CreateAsync(CreateConsigneeWithLoginRequest request,CancellationToken ct){
        RequireAdmin();ServiceValidation.Validate(request);ServiceValidation.Validate(request.Company);Validate(request.Login);
        if(request.Company.Status!=BusinessStatus.Active)throw new BusinessException(400,"inactive_consignee","A new login requires an active consignee.");
        if(request.Company.Logo!=null)throw new BusinessException(400,"logo_endpoint_required","Upload the logo after creating the consignee.");
        return work.InTransactionAsync(async()=>{
            if(request.Company.CountryId is int country && await masters.GetAsync(MasterKind.Countries,country,ct) is not {IsActive:true})throw new BusinessException(400,"invalid_country","Select an active country.");
            var company=new Consignee{Name=request.Company.CompanyName.Trim(),LastName=ServiceValidation.Optional(request.Company.LastName),EmailId=request.Company.EmailId.Trim(),PhoneNumber=ServiceValidation.Optional(request.Company.PhoneNumber),Address=request.Company.Address.Trim(),CountryId=request.Company.CountryId,Status=BusinessStatus.Active,PartyType=PartyType.Consignee};
            company.UniqueCode=codes.Value.ConsigneePrefix+(await parties.NextCodeNumberAsync(PartyType.Consignee,ct)).ToString($"D{codes.Value.Padding}",CultureInfo.InvariantCulture);
            company.Reference=new PartyReference{PartyType=PartyType.Consignee,UniqueCode=company.UniqueCode};parties.Add(company);
            var account=await AddAsync(company,request.Login,ct);
            await work.SaveAsync(actor.UserId,actor.Subject,"Create consignee and login",ct);
            return new ConsigneeAccountResult(company.ToResponse(),Map(account));
        },ct);
    }
    public Task<ConsigneeAccountResult> AddLoginAsync(int id,ConsigneeLoginRequest request,CancellationToken ct){
        RequireAdmin();Validate(request);
        return work.InTransactionAsync(async()=>{
            var company=await Find(id,ct);
            if((await users.GetLinkedUsersAsync(id,ct)).Any(x=>x.UserType==UserType.Consignee))throw new BusinessException(409,"login_exists","This consignee already has a login. Reset the existing login if needed.");
            var account=await AddAsync(company,request,ct);await work.SaveAsync(actor.UserId,actor.Subject,"Create consignee login",ct);
            return new ConsigneeAccountResult(company.ToResponse(),Map(account));
        },ct);
    }
    public Task<ConsigneeAccountResult> ResetAsync(int id,int userId,long version,ConsigneeLoginRequest request,CancellationToken ct){
        RequireAdmin();Validate(request);
        return work.InTransactionAsync(async()=>{
            var company=await Find(id,ct);var account=await users.GetUserAsync(userId,ct);
            if(account==null||account.UserType!=UserType.Consignee||account.LinkedUniqueId!=id)throw new BusinessException(404,"login_not_found","The selected consignee login was not found.");
            ServiceValidation.Version(version,account.Version);
            if(company.Status!=BusinessStatus.Active||!account.IsActive)throw new BusinessException(409,"inactive_account","Activate the consignee and its account before sending login details.");
            if(account.UserName!=request.UserName.Trim())throw new BusinessException(400,"username_immutable","Resetting a password does not change the username.");
            account.UserPassword=passwords.Hash(account,request.Password);account.Version++;await users.RevokeTokensAsync(account.AppUserId,ct);await authentication.CloseLoginsAsync(account.AppUserId,ct);
            await emailQueue.EnqueueAsync(account,request.Password,ct);
            await work.SaveAsync(actor.UserId,actor.Subject,"Reset consignee login password",ct);
            return new ConsigneeAccountResult(company.ToResponse(),Map(account));
        },ct);
    }
    private async Task<ApplicationUser> AddAsync(Consignee company,ConsigneeLoginRequest request,CancellationToken ct){
        if(company.Status!=BusinessStatus.Active)throw new BusinessException(409,"inactive_consignee","Activate the consignee before creating a login.");
        var name=ServiceValidation.Required(request.UserName,"Username");
        if(await users.UserNameExistsAsync(name.ToUpperInvariant(),null,ct))throw new BusinessException(409,"duplicate_username","This username is already in use.");
        var role=await users.GetRolesByCodeAsync("CONSIGNEE",ct);
        if(role==null){role=new UserRole{Code="CONSIGNEE",NormalizedCode="CONSIGNEE",RoleName="Consignee"};users.AddRole(role);}
        if(!role.IsActive)throw new BusinessException(409,"inactive_role","The consignee role is inactive.");
        var user=new ApplicationUser{UserName=name,NormalizedUserName=name.ToUpperInvariant(),UserType=UserType.Consignee,Reference=company.Reference,LinkedUniqueCode=company.UniqueCode,IsActive=true};
        user.UserPassword=passwords.Hash(user,request.Password);user.RoleMappings.Add(new UserRoleMapping{User=user,Role=role});users.AddUser(user);await emailQueue.EnqueueAsync(user,request.Password,ct);return user;
    }
    private static ConsigneeLoginResponse Map(ApplicationUser user)=>new(user.AppUserId,user.UserName,(int)user.UserType,user.IsActive,user.Version.ToString());
}
