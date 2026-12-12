using System.ComponentModel.DataAnnotations;
namespace Kodiak.ContainerTracking.Business.Contracts;
public sealed record ConsigneeLoginRequest(
    [Required,StringLength(256)] string UserName,
    [Required,StringLength(128,MinimumLength=12)] string Password,
    [Required,StringLength(128)] string ConfirmPassword, bool SendEmail=true);
public sealed record CreateConsigneeWithLoginRequest([Required] CompanyRequest Company,[Required] ConsigneeLoginRequest Login);
public sealed record ConsigneeLoginResponse(int AppUserId,string UserName,int UserType,bool IsActive,string Version, LoginEmailStatus? Email=null);
public sealed record LoginEmailStatus(string Status,string Message,int Attempts,DateTimeOffset? LastAttemptOn,DateTimeOffset? SentOn,bool CanResend);
public sealed record ConsigneeAccountResult(PartyResponse Company,ConsigneeLoginResponse Login);
public sealed record EmailDelivery(bool Sent,string Message,string? Status=null);
public sealed record ConsigneeAccountDelivery(PartyResponse Company,ConsigneeLoginResponse Login,EmailDelivery Email);
public sealed record ChangeOwnPasswordRequest([Required,StringLength(128)] string CurrentPassword,
    [Required,StringLength(128,MinimumLength=12)] string NewPassword,[Required,StringLength(128)] string ConfirmPassword);
