using System.Globalization;
using Kodiak.ContainerTracking.Business.Configuration;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Repositories;
using Microsoft.Extensions.Options;
namespace Kodiak.ContainerTracking.Business.Services;
public interface IEmployeeCredentialMailer:ICredentialMailer { }

public sealed class EmployeeAccountService(IPartyRepository parties,IUserManagementRepository users,IAuthenticationRepository authentication,
    IMasterRepository masters,IUnitOfWork work,IPasswordService passwords,ICurrentActor actor,IOptions<UniqueCodeOptions> codes,
    ILoginEmailQueue emailQueue,TechnicalAccountAccess access)
{
    private void RequireAdmin(){if(!actor.IsAdmin)throw new BusinessException(403,"forbidden","Administrator access is required.");}
    private static void Validate(EmployeeLoginRequest request){ServiceValidation.Validate(request);if(request.Password!=request.ConfirmPassword)throw new BusinessException(400,"password_mismatch","Password and confirmation must match.");}
    private async Task<Employee> Find(int id,CancellationToken ct){
        await access.RequireEmployeeAsync(id,ct);
        return (await parties.GetReferenceAsync(id,ct))?.Employee??throw new BusinessException(404,"employee_not_found","Employee was not found.");
    }
    public async Task<IReadOnlyList<EmployeeLoginResponse>> ListAsync(int id,CancellationToken ct){
        RequireAdmin();await Find(id,ct);var result=new List<EmployeeLoginResponse>();
        foreach(var user in await users.GetLinkedUsersAsync(id,ct))if(user.UserType is UserType.Normal or UserType.Admin or UserType.Employee){await access.RequireUserAsync(user,ct);result.Add(Map(user));}return result;
    }
    public Task<EmployeeAccountResult> CreateAsync(CreateEmployeeWithLoginRequest request,CancellationToken ct){
        RequireAdmin();ServiceValidation.Validate(request);ServiceValidation.Validate(request.Employee);ServiceValidation.Dob(request.Employee.Dob);Validate(request.Login);
        if(request.Employee.Logo!=null)throw new BusinessException(400,"photo_endpoint_required","Upload the photo after creating the employee.");
        if(request.Employee.UserStatus!=EmployeeStatus.Active)throw new BusinessException(400,"inactive_employee","A login requires an active employee.");
        return work.InTransactionAsync(async()=>{
            var input=request.Employee;
            if(input.DesignationId is int designationId){
                var designation=await masters.GetAsync(MasterKind.Designations,designationId,ct);
                if(designation is not {IsActive:true})throw new BusinessException(400,"invalid_designation","Select an active designation.");
                if(designation.Code=="SUPERADMIN"&&!actor.IsSuperAdmin)throw new BusinessException(403,"protected_designation","Only a superadmin can assign this designation.");
            }
            if(input.OrgId is int orgId&&await masters.GetAsync(MasterKind.Organizations,orgId,ct) is not {IsActive:true})throw new BusinessException(400,"invalid_organization","Select an active organization.");
            var employee=new Employee{FirstName=ServiceValidation.Required(input.FirstName,"First name"),LastName=ServiceValidation.Optional(input.LastName),Dob=input.Dob,EmailId=ServiceValidation.Optional(input.EmailId),UserStatus=EmployeeStatus.Active,DesignationId=input.DesignationId,OrgId=input.OrgId,PartyType=PartyType.Employee};
            employee.UniqueCode=codes.Value.EmployeePrefix+(await parties.NextCodeNumberAsync(PartyType.Employee,ct)).ToString($"D{codes.Value.Padding}",CultureInfo.InvariantCulture);
            employee.Reference=new PartyReference{PartyType=PartyType.Employee,UniqueCode=employee.UniqueCode};parties.Add(employee);
            var user=await Add(employee,request.Login,ct);await work.SaveAsync(actor.UserId,actor.Subject,"Create employee and login",ct);return new EmployeeAccountResult(employee.ToResponse(),Map(user));
        },ct);
    }
    public Task<EmployeeAccountResult> AddLoginAsync(int id,EmployeeLoginRequest request,CancellationToken ct){
        RequireAdmin();Validate(request);return work.InTransactionAsync(async()=>{
            var employee=await Find(id,ct);
            if((await users.GetLinkedUsersAsync(id,ct)).Any(x=>x.UserType is UserType.Normal or UserType.Admin or UserType.Employee))throw new BusinessException(409,"login_exists","This employee already has a login. Reset the existing login if needed.");
            var user=await Add(employee,request,ct);await work.SaveAsync(actor.UserId,actor.Subject,"Create employee login",ct);return new EmployeeAccountResult(employee.ToResponse(),Map(user));
        },ct);
    }
    public Task<EmployeeAccountResult> ResetAsync(int id,int userId,long version,EmployeeLoginRequest request,CancellationToken ct){
        RequireAdmin();Validate(request);return work.InTransactionAsync(async()=>{
            var employee=await Find(id,ct);var user=await users.GetUserAsync(userId,ct);
            if(user==null||user.LinkedUniqueId!=id||user.UserType is not (UserType.Normal or UserType.Admin or UserType.Employee))throw new BusinessException(404,"login_not_found","The selected employee login was not found.");
            await access.RequireUserAsync(user,ct);ServiceValidation.Version(version,user.Version);
            if(employee.UserStatus!=EmployeeStatus.Active||!user.IsActive)throw new BusinessException(409,"inactive_account","Activate the employee and login before resetting its password.");
            if(user.UserName!=request.UserName.Trim())throw new BusinessException(400,"username_immutable","Resetting a password does not change the username.");
            user.UserPassword=passwords.Hash(user,request.Password);user.Version++;await users.RevokeTokensAsync(user.AppUserId,ct);await authentication.CloseLoginsAsync(user.AppUserId,ct);
            await emailQueue.EnqueueAsync(user,request.Password,ct);await work.SaveAsync(actor.UserId,actor.Subject,"Reset employee login password",ct);return new EmployeeAccountResult(employee.ToResponse(),Map(user));
        },ct);
    }
    private async Task<ApplicationUser> Add(Employee employee,EmployeeLoginRequest request,CancellationToken ct){
        if(employee.UserStatus!=EmployeeStatus.Active)throw new BusinessException(409,"inactive_employee","Activate the employee before creating a login.");
        var name=ServiceValidation.Required(request.UserName,"Username");if(await users.UserNameExistsAsync(name.ToUpperInvariant(),null,ct))throw new BusinessException(409,"duplicate_username","This username is already in use.");
        var role=await users.GetRolesByCodeAsync("EMPLOYEE",ct);if(role==null){role=new UserRole{Code="EMPLOYEE",NormalizedCode="EMPLOYEE",RoleName="Employee"};users.AddRole(role);}
        if(!role.IsActive)throw new BusinessException(409,"inactive_role","The employee role is inactive.");
        var user=new ApplicationUser{UserName=name,NormalizedUserName=name.ToUpperInvariant(),UserType=UserType.Employee,Reference=employee.Reference,LinkedUniqueCode=employee.UniqueCode,IsActive=true};
        user.UserPassword=passwords.Hash(user,request.Password);user.RoleMappings.Add(new UserRoleMapping{User=user,Role=role});users.AddUser(user);await emailQueue.EnqueueAsync(user,request.Password,ct);return user;
    }
    private static EmployeeLoginResponse Map(ApplicationUser user)=>new(user.AppUserId,user.UserName,(int)user.UserType,user.IsActive,user.Version.ToString());
}
