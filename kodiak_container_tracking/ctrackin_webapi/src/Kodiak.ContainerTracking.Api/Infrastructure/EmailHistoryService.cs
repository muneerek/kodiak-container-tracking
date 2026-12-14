using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Kodiak.ContainerTracking.Api.Infrastructure;

public sealed class EmailHistoryService(TrackingDbContext db, LoginEmailDelivery delivery)
{
    public async Task<object> ListAsync(CancellationToken ct, int page=1, int pageSize=25, string? status=null, string? search=null)
    {
        if(page<1 || page>1000000 || pageSize<1 || pageSize>100 || (status!=null && status is not ("Sent" or "Failed" or "Sending")) || search?.Length>200)
            throw new BusinessException(400,"invalid_filter","Choose a valid page, status and search (up to 200 characters).");
        var query=db.EmailHistory.AsNoTracking();
        var interruptedBefore=DateTime.UtcNow.AddMinutes(-2);
        if(status=="Failed") query=query.Where(x=>x.Status=="Failed" || (x.Status=="Sending" && x.CreatedOn<interruptedBefore));
        else if(status=="Sending") query=query.Where(x=>x.Status=="Sending" && x.CreatedOn>=interruptedBefore);
        else if(status!=null) query=query.Where(x=>x.Status==status);
        if(!string.IsNullOrWhiteSpace(search)) { var term=search.Trim().ToLower(); query=query.Where(x=>x.Recipient.ToLower().Contains(term)||x.RecipientName.ToLower().Contains(term)||x.Subject.ToLower().Contains(term)); }
        var count=await query.CountAsync(ct);
        var rows=await query.OrderByDescending(x=>x.CreatedOn).ThenByDescending(x=>x.Id).Skip((page-1)*pageSize).Take(pageSize).ToListAsync(ct);
        var ids=rows.Select(x=>x.AppUserId).Distinct().ToArray();
        var queues=await db.ConsigneeLoginEmails.AsNoTracking().Include(x=>x.User).Where(x=>ids.Contains(x.AppUserId)).ToDictionaryAsync(x=>x.AppUserId,ct);
        return new { items=rows.Select(x=>new { x.Id,x.Recipient,x.RecipientName,x.Subject,
            status=Interrupted(x)?"Failed":x.Status,
            message=Interrupted(x)?"Delivery was interrupted; acceptance is unknown. Check the recipient before retrying to avoid duplicates.":x.Message,x.CreatedOn,x.CompletedOn,
            category=x.PartyType.ToString(), canResend=queues.TryGetValue(x.AppUserId,out var queue) && CanResend(x,queue) }), totalCount=count,page,pageSize };
    }
    private static bool Interrupted(EmailHistory history) => history.Status=="Sending" && history.CreatedOn<DateTime.UtcNow.AddMinutes(-2);
    private static bool CanResend(EmailHistory history, ConsigneeLoginEmail queue) =>
        (history.Status=="Failed" || Interrupted(history)) && queue.AccountVersion==history.AccountVersion && queue.User.Version==queue.AccountVersion
        && queue.User.IsActive && (queue.Status is "Pending" or "Failed") && queue.ProtectedPassword!=null
        && queue.CreatedOn>=DateTimeOffset.UtcNow.AddDays(-7) && !(queue.LeaseUntil>DateTimeOffset.UtcNow);

    public async Task<EmailDelivery> ResendAsync(long id,CancellationToken ct)
    {
        var history=await db.EmailHistory.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct)
            ?? throw new BusinessException(404,"email_not_found","Email history was not found.");
        var queue=await db.ConsigneeLoginEmails.AsNoTracking().Include(x=>x.User).SingleOrDefaultAsync(x=>x.AppUserId==history.AppUserId,ct);
        if(queue==null || !CanResend(history,queue)) throw new BusinessException(409,"email_not_retryable","This email cannot be resent. It may already be sent or its login has changed or expired. Refresh the history.");
        return await delivery.SendAsync(history.PartyId,history.AppUserId,ct,history.PartyType);
    }
}
