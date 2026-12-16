using System.Security.Cryptography;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
namespace Kodiak.ContainerTracking.Api.Infrastructure;

public sealed class LoginEmailDelivery(TrackingDbContext db,IDataProtectionProvider protection,ICredentialMailer mailer,IEmployeeCredentialMailer employeeMailer,ICurrentActor actor,TechnicalAccountAccess access,ILogger<LoginEmailDelivery> logger):ILoginEmailQueue
{
    private readonly IDataProtector protector=protection.CreateProtector("Kodiak.Consignee.LoginEmail.v1");
    public async Task EnqueueAsync(ApplicationUser user,string password,CancellationToken ct){
        var row=user.AppUserId==0?null:await db.ConsigneeLoginEmails.SingleOrDefaultAsync(x=>x.AppUserId==user.AppUserId,ct);
        if(row==null){row=new(){User=user};db.ConsigneeLoginEmails.Add(row);}else row.Version++;
        row.AccountVersion=user.Version;row.ProtectedPassword=protector.Protect(password);row.Status="Pending";row.Message="Login saved. Email delivery is pending.";
        row.Attempts=0;row.CreatedOn=DateTimeOffset.UtcNow;row.LastAttemptOn=null;row.SentOn=null;row.LeaseUntil=null;
    }
    public async Task<LoginEmailStatus> StatusAsync(int userId,CancellationToken ct){
        var row=await db.ConsigneeLoginEmails.AsNoTracking().Include(x=>x.User).SingleOrDefaultAsync(x=>x.AppUserId==userId,ct);
        if(row==null)return new("Not requested","No email has been queued. Reset the password to prepare a login email.",0,null,null,false);
        if(row.Status is "Pending" or "Failed" && row.AccountVersion!=row.User.Version)return new("Expired","The account changed. Reset the password to prepare a new email.",row.Attempts,row.LastAttemptOn,row.SentOn,false);
        if(row.Status is "Pending" or "Failed" && row.CreatedOn<DateTimeOffset.UtcNow.AddDays(-7))return new("Expired","The email expired. Reset the password to prepare a new email.",row.Attempts,row.LastAttemptOn,row.SentOn,false);
        return new(row.Status,row.Message,row.Attempts,row.LastAttemptOn,row.SentOn,row.Status is "Pending" or "Failed" && row.User.IsActive && row.ProtectedPassword!=null && (row.LeaseUntil==null||row.LeaseUntil<=DateTimeOffset.UtcNow));
    }
    public async Task<EmailDelivery> SendAsync(int consigneeId,int userId,CancellationToken ct,PartyType type=PartyType.Consignee){
        if(!actor.IsAdmin)throw new BusinessException(403,"forbidden","Administrator access is required.");
        var row=await db.ConsigneeLoginEmails.Include(x=>x.User).SingleOrDefaultAsync(x=>x.AppUserId==userId,ct);
        if(row==null||row.User.LinkedUniqueId!=consigneeId||(type==PartyType.Employee ? row.User.UserType is not (UserType.Normal or UserType.Admin or UserType.Employee) : row.User.UserType!=UserType.Consignee))throw new BusinessException(404,"email_not_found","No login email is available for this account.");
        var company=type==PartyType.Employee ? (PartyRecord)await db.Employees.SingleAsync(x=>x.UniqueId==consigneeId,ct) : await db.Consignees.SingleAsync(x=>x.UniqueId==consigneeId,ct);
        if(type==PartyType.Employee)await access.RequireUserAsync(row.User,ct);
        if((company is Employee employee ? employee.UserStatus!=EmployeeStatus.Active : ((Consignee)company).Status!=BusinessStatus.Active)||!row.User.IsActive)throw new BusinessException(409,"inactive_account","Activate the linked record and login before resending.");
        if(row.Status=="Sent")return new(true,"Login email was already sent.","Sent");
        if(row.AccountVersion!=row.User.Version||row.CreatedOn<DateTimeOffset.UtcNow.AddDays(-7)||row.ProtectedPassword==null)throw new BusinessException(409,"email_expired","The login changed or the queued email expired. Reset the password to prepare a new email.");
        if(row.LeaseUntil>DateTimeOffset.UtcNow)throw new BusinessException(409,"email_in_progress","An email attempt is in progress. Refresh shortly.");
        var history = new EmailHistory {
            AppUserId=userId, AccountVersion=row.AccountVersion, PartyId=consigneeId, PartyType=type,
            Recipient=company.EmailId ?? "", RecipientName=company is Employee personName
                ? string.Join(" ",new[]{personName.FirstName,personName.LastName}.Where(x=>!string.IsNullOrWhiteSpace(x))) : company.Name,
            Subject=type==PartyType.Employee ? "Your Kodiak employee login" : "Your Kodiak consignee login"
        };
        db.EmailHistory.Add(history);
        string password;
        try{password=protector.Unprotect(row.ProtectedPassword);}catch(CryptographicException e){logger.LogError(e,"Queued email credentials could not be decrypted for account {UserId}.",userId);row.Status="Failed";row.Message="Email credentials could not be opened. Reset the password to prepare a new email.";row.ProtectedPassword=null;row.Version++;history.Status="Failed";history.Message=row.Message;history.CompletedOn=DateTime.UtcNow;await db.SaveChangesAsync(ct);return new(false,row.Message,"Failed");}
        row.LeaseUntil=DateTimeOffset.UtcNow.AddMinutes(2);row.LastAttemptOn=DateTimeOffset.UtcNow;row.Attempts++;row.Version++;
        await db.SaveChangesAsync(ct); // A concurrency token prevents simultaneous resend attempts.
        EmailDelivery result;
        try{result=string.IsNullOrWhiteSpace(company.EmailId)?new(false,"Login saved. Add an email address to the linked record, then resend.","Pending"):await (type==PartyType.Employee?(ICredentialMailer)employeeMailer:mailer).SendAsync(company.EmailId!,company is Employee person?string.Join(" ",new[]{person.FirstName,person.LastName}.Where(x=>!string.IsNullOrWhiteSpace(x))):company.Name,row.User.UserName,password,ct);}
        catch(OperationCanceledException e) when(ct.IsCancellationRequested){logger.LogWarning(e,"Login email attempt cancelled for account {UserId}; delivery may be uncertain.",userId);result=new(false,"Email attempt was cancelled. Check delivery before retrying.","Failed");}
        catch(Exception e) when(e is not OutOfMemoryException){logger.LogError(e,"Login email delivery failed for account {UserId}.",userId);result=new(false,"Login saved. Email could not be delivered; check email settings and retry.","Failed");}
        row.Status=result.Sent?"Sent":result.Status=="Pending"?"Pending":"Failed";row.Message=result.Message;row.LeaseUntil=null;row.SentOn=result.Sent?DateTimeOffset.UtcNow:null;row.Version++;
        if(result.Sent)row.ProtectedPassword=null;
        history.Status=result.Sent ? "Sent" : "Failed";
        history.Message=result.Message;
        history.CompletedOn=DateTime.UtcNow;
        // Preserve delivery results even when the browser disconnects during an SMTP attempt.
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));await db.SaveChangesAsync(timeout.Token);
        return result with {Status=row.Status};
    }
}
