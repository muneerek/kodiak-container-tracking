using System.ComponentModel.DataAnnotations;
namespace Kodiak.ContainerTracking.Business.Contracts;
public sealed record EmployeeLoginRequest([Required,StringLength(256)] string UserName,
    [Required,StringLength(128,MinimumLength=12)] string Password,[Required,StringLength(128)] string ConfirmPassword,bool SendEmail=true);
public sealed record CreateEmployeeWithLoginRequest([Required] EmployeeRequest Employee,[Required] EmployeeLoginRequest Login);
public sealed record EmployeeLoginResponse(int AppUserId,string UserName,int UserType,bool IsActive,string Version,LoginEmailStatus? Email=null);
public sealed record EmployeeAccountResult(PartyResponse Employee,EmployeeLoginResponse Login);
public sealed record EmployeeAccountDelivery(PartyResponse Employee,EmployeeLoginResponse Login,EmailDelivery Email);
