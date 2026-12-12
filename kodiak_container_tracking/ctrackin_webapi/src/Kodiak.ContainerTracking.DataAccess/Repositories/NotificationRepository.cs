using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Kodiak.ContainerTracking.DataAccess.Repositories;
public interface INotificationRepository
{
    Task AddContainerCreatedAsync(ContainerRegistration item,CancellationToken ct);
    Task AddTrackingUpdatedAsync(ContainerRegistration item,ContainerTrackingEvent entry,CancellationToken ct);
    Task<(IReadOnlyList<ApplicationNotification> Items,int Total,int Unread)> ListAsync(int userId,int page,int size,bool unreadOnly,CancellationToken ct);
    Task<int> UnreadAsync(int userId,CancellationToken ct);
    Task<bool> ReadAsync(int userId,long id,CancellationToken ct);
    Task ReadAllAsync(int userId,CancellationToken ct);
}
public sealed class NotificationRepository(TrackingDbContext db):INotificationRepository
{
    private IQueryable<ApplicationUser> Eligible()=>db.Users.AsNoTracking().Where(u=>u.IsActive&&u.UserPassword!=null&&u.UserPassword!="");
    public async Task AddContainerCreatedAsync(ContainerRegistration item,CancellationToken ct){
        var recipients=await Eligible().Where(u=>(u.UserType==UserType.Normal||u.UserType==UserType.Admin||u.UserType==UserType.Employee)&&u.Reference.Employee!=null&&u.Reference.Employee.UserStatus==EmployeeStatus.Active).Select(u=>u.AppUserId).ToArrayAsync(ct);
        Add(recipients,item,"container-created","registration:"+item.Code,"New container registered",
            $"{item.Code} was registered for {item.Shipper.Name}. {item.OriginPort.Name} to {item.DestinationPort.Name}. Expected arrival: {item.ExpectedArrival:dd MMM yyyy}.");
    }
    public async Task AddTrackingUpdatedAsync(ContainerRegistration item,ContainerTrackingEvent entry,CancellationToken ct){
        var recipients=await Eligible().Where(u=>
            (u.UserType==UserType.Shipper&&u.LinkedUniqueId==item.ShipperId&&u.Reference.Shipper!=null&&u.Reference.Shipper.Status==BusinessStatus.Active)||
            (u.UserType==UserType.Consignee&&item.ConsigneeId!=null&&u.LinkedUniqueId==item.ConsigneeId&&u.Reference.Consignee!=null&&u.Reference.Consignee.Status==BusinessStatus.Active)).Select(u=>u.AppUserId).ToArrayAsync(ct);
        var status=entry.Status switch{ContainerTrackingStatus.InTransit=>"In transit",ContainerTrackingStatus.CustomsClearance=>"Customs clearance",_=>entry.Status.ToString()};
        Add(recipients,item,"tracking-updated",$"tracking:{item.Id}:{item.Version}",entry.IsOnHold?"Shipment placed on hold":"Container status updated",
            $"{item.ContainerNumber??item.Code} ({item.Code}): {status}{(entry.IsOnHold?" · On hold":"")}. Reported location: {entry.Location}. Expected arrival: {entry.ExpectedArrival:dd MMM yyyy}.");
    }
    private void Add(IEnumerable<int> recipients,ContainerRegistration item,string kind,string key,string title,string message){
        var now=DateTimeOffset.UtcNow;
        foreach(var userId in recipients.Distinct())db.Notifications.Add(new(){RecipientUserId=userId,Container=item,ContainerCode=item.Code,Kind=kind,EventKey=key,Title=title,Message=message.Length>1600?message[..1600]:message,CreatedOn=now});
        // The container operation's unit of work saves these rows in its transaction.
    }
    public async Task<(IReadOnlyList<ApplicationNotification> Items,int Total,int Unread)> ListAsync(int userId,int page,int size,bool unreadOnly,CancellationToken ct){
        var owned=db.Notifications.AsNoTracking().Where(x=>x.RecipientUserId==userId);var query=unreadOnly?owned.Where(x=>x.ReadOn==null):owned;
        var total=await query.CountAsync(ct);var unread=await owned.CountAsync(x=>x.ReadOn==null,ct);
        return(await query.OrderByDescending(x=>x.Id).Skip((page-1)*size).Take(size).ToArrayAsync(ct),total,unread);
    }
    public Task<int> UnreadAsync(int userId,CancellationToken ct)=>db.Notifications.CountAsync(x=>x.RecipientUserId==userId&&x.ReadOn==null,ct);
    public async Task<bool> ReadAsync(int userId,long id,CancellationToken ct){
        var owned=db.Notifications.Where(x=>x.RecipientUserId==userId&&x.Id==id);
        if(!await owned.AnyAsync(ct))return false;
        await owned.Where(x=>x.ReadOn==null).ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ReadOn,(DateTimeOffset?)DateTimeOffset.UtcNow),ct);return true;
    }
    public async Task ReadAllAsync(int userId,CancellationToken ct)=>await db.Notifications.Where(x=>x.RecipientUserId==userId&&x.ReadOn==null).ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ReadOn,(DateTimeOffset?)DateTimeOffset.UtcNow),ct);
}
