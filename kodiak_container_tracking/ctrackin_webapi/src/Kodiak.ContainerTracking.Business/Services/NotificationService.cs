using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.DataAccess.Repositories;
namespace Kodiak.ContainerTracking.Business.Services;
public sealed record NotificationResponse(long Id,string Kind,string Title,string Message,int ContainerId,string ContainerCode,DateTimeOffset CreatedOn,DateTimeOffset? ReadOn);
public sealed record NotificationPage(IReadOnlyList<NotificationResponse> Items,int TotalCount,int UnreadCount,int Page,int PageSize);
public sealed class NotificationService(INotificationRepository repository,ICurrentActor actor)
{
    private int Owner()=>actor.UserId is >0 and <=int.MaxValue?(int)actor.UserId.Value:throw new BusinessException(403,"account_unavailable","Your account is unavailable.");
    public async Task<NotificationPage> ListAsync(int page,int size,bool unreadOnly,CancellationToken ct){
        ServiceValidation.Page(page,size);var result=await repository.ListAsync(Owner(),page,size,unreadOnly,ct);
        return new(result.Items.Select(x=>new NotificationResponse(x.Id,x.Kind,x.Title,x.Message,x.ContainerId,x.ContainerCode,x.CreatedOn,x.ReadOn)).ToArray(),result.Total,result.Unread,page,size);
    }
    public Task<int> CountAsync(CancellationToken ct)=>repository.UnreadAsync(Owner(),ct);
    public async Task ReadAsync(long id,CancellationToken ct){if(!await repository.ReadAsync(Owner(),id,ct))throw new BusinessException(404,"notification_not_found","Notification was not found.");}
    public Task ReadAllAsync(CancellationToken ct)=>repository.ReadAllAsync(Owner(),ct);
}
