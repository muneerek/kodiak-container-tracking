using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.DataAccess.Repositories;
namespace Kodiak.ContainerTracking.Business.Services;
public sealed class OwnPasswordService(IUserManagementRepository users,IAuthenticationRepository authentication,IUnitOfWork work,IPasswordService passwords,ICurrentActor actor)
{
    public Task<bool> ChangeAsync(ChangeOwnPasswordRequest request,CancellationToken ct){
        ServiceValidation.Validate(request);
        if(request.NewPassword!=request.ConfirmPassword)throw new BusinessException(400,"password_mismatch","New password and confirmation must match.");
        if(request.CurrentPassword==request.NewPassword)throw new BusinessException(400,"password_unchanged","Choose a different new password.");
        return work.InTransactionAsync(async()=>{
            var user=actor.UserId is long id?await users.GetUserAsync(id,ct):null;
            if(user==null||!AuthenticationService.IsEligible(user))throw new BusinessException(403,"forbidden","Your account is unavailable.");
            if(!passwords.Verify(user,request.CurrentPassword))throw new BusinessException(400,"incorrect_password","The current password is incorrect.");
            user.UserPassword=passwords.Hash(user,request.NewPassword);user.Version++;
            await users.RevokeTokensAsync(user.AppUserId,ct);await authentication.CloseLoginsAsync(user.AppUserId,ct);
            await work.SaveAsync(actor.UserId,actor.Subject,"Change own password",ct);return true;
        },ct);
    }
}
