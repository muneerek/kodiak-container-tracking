using System.Net;
using System.Net.Http.Json;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
namespace Kodiak.ContainerTracking.Tests;
public sealed class NotificationsTests
{
    private sealed class Harness:IDisposable {
        public ApiFactory Factory=new(useJwt:true);public HttpClient Admin=null!;public int ShipperId,Origin,Destination,EmployeeUserId;public string EmployeeName="employee.notice",ConsigneeName="consignee.notice",ShipperName="shipper.notice";
        public void Dispose(){Admin?.Dispose();Factory.Dispose();}
        public async Task<HttpClient> Login(string name){var client=Factory.CreateApiClient(false);var response=await client.PostAsJsonAsync("/api/auth/login",new{userName=name,password=TestData.Password});Assert.Equal(HttpStatusCode.OK,response.StatusCode);client.DefaultRequestHeaders.Authorization=new("Bearer",(await response.Content.ReadFromJsonAsync<AuthenticationResponse>())!.AccessToken);return client;}
        public ContainerRequest Input()=>new("40HC","Notification cargo",100,10,Origin,Destination,DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10),DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10),ShipperId:ShipperId);
        public async Task<ContainerResponse> Create(HttpClient? caller=null){var response=await (caller??Admin).PostAsJsonAsync("/api/containers",Input());Assert.Equal(HttpStatusCode.Created,response.StatusCode);return (await response.Content.ReadFromJsonAsync<ContainerResponse>())!;}
    }
    private static async Task<Harness> Setup(){
        var h=new Harness();try{
            using var init=h.Factory.CreateApiClient(false);await h.Factory.SeedAdminAsync();h.Admin=await h.Login("superadmin");
            var employeeResponse=await h.Admin.PostAsJsonAsync("/api/employees/with-login",new CreateEmployeeWithLoginRequest(TestData.Employee(),new(h.EmployeeName,TestData.Password,TestData.Password,false)));Assert.Equal(HttpStatusCode.OK,employeeResponse.StatusCode);h.EmployeeUserId=(await employeeResponse.Content.ReadFromJsonAsync<EmployeeAccountDelivery>())!.Login.AppUserId;
            var consigneeResponse=await h.Admin.PostAsJsonAsync("/api/consignees/with-login",new CreateConsigneeWithLoginRequest(TestData.Consignee(),new(h.ConsigneeName,TestData.Password,TestData.Password,false)));Assert.Equal(HttpStatusCode.OK,consigneeResponse.StatusCode);var consignee=(await consigneeResponse.Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!.Company;
            var other=await h.Admin.PostAsJsonAsync("/api/consignees/with-login",new CreateConsigneeWithLoginRequest(TestData.Consignee("Unrelated"),new("unrelated.notice",TestData.Password,TestData.Password,false)));Assert.Equal(HttpStatusCode.OK,other.StatusCode);
            var shipperResponse=await h.Admin.PostAsJsonAsync("/api/shippers",TestData.Shipper(consignee.UniqueId));Assert.Equal(HttpStatusCode.Created,shipperResponse.StatusCode);h.ShipperId=(await shipperResponse.Content.ReadFromJsonAsync<PartyResponse>())!.UniqueId;
            var roleResponse=await h.Admin.PostAsJsonAsync("/api/roles",new{code="NOTIFICATION_SHIPPER",roleName="Shipper"});Assert.Equal(HttpStatusCode.Created,roleResponse.StatusCode);var role=(await roleResponse.Content.ReadFromJsonAsync<RoleResponse>())!;
            Assert.Equal(HttpStatusCode.Created,(await h.Admin.PostAsJsonAsync("/api/users",new CreateUserRequest(h.ShipperName,TestData.Password,UserType.Shipper,h.ShipperId,[role.RoleId]))).StatusCode);
            async Task<int> Master(string kind,object body){var response=await h.Admin.PostAsJsonAsync("/api/masters/"+kind,body);Assert.Equal(HttpStatusCode.Created,response.StatusCode);return (await response.Content.ReadFromJsonAsync<MasterResponse>())!.Id;}
            var country=await Master("Countries",new{code="NT",name="Notification country"});h.Origin=await Master("ShippingPorts",new{name="Origin",countryId=country});h.Destination=await Master("ShippingPorts",new{name="Destination",countryId=country});return h;
        }catch{h.Dispose();throw;}
    }
    private static HttpRequestMessage Tracking(ContainerResponse item,string? version=null){
        var body=new MultipartFormDataContent();foreach(var field in new Dictionary<string,string>{{"status","3"},{"eventAt",DateTimeOffset.UtcNow.AddMinutes(-1).ToString("O")},{"location","Arabian Sea"},{"expectedArrival",item.ExpectedArrival.ToString("yyyy-MM-dd")}})body.Add(new StringContent(field.Value),field.Key);
        var request=new HttpRequestMessage(HttpMethod.Post,$"/api/containers/{item.Id}/tracking"){Content=body};request.Headers.TryAddWithoutValidation("If-Match",'"'+(version??item.Version)+'"');return request;
    }
    [Fact]
    public async Task Container_creation_notifies_admins_and_employees_only_and_skips_inactive_accounts(){
        using var h=await Setup();using(var scope=h.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var user=await db.Users.SingleAsync(x=>x.AppUserId==h.EmployeeUserId);user.IsActive=false;await db.SaveChangesAsync();}
        using var shipper=await h.Login(h.ShipperName);var item=await h.Create(shipper);
        using(var scope=h.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var first=Assert.Single(await db.Notifications.Include(x=>x.Recipient).ToArrayAsync());Assert.Equal(UserType.Admin,first.Recipient.UserType);Assert.Equal(item.Id,first.ContainerId);Assert.Equal("container-created",first.Kind);var user=await db.Users.SingleAsync(x=>x.AppUserId==h.EmployeeUserId);user.IsActive=true;await db.SaveChangesAsync();}
        var next=await h.Create();using var employee=await h.Login(h.EmployeeName);var page=(await employee.GetFromJsonAsync<NotificationPage>("/api/notifications"))!;Assert.Equal(1,page.UnreadCount);Assert.Equal(next.Code,Assert.Single(page.Items).ContainerCode);
        Assert.Equal(0,(await shipper.GetFromJsonAsync<NotificationPage>("/api/notifications"))!.TotalCount);
    }
    [Fact]
    public async Task Status_update_notifies_only_linked_shipper_and_consignee_and_stale_updates_do_not_duplicate(){
        using var h=await Setup();var item=await h.Create();using var update=Tracking(item);Assert.Equal(HttpStatusCode.OK,(await h.Admin.SendAsync(update)).StatusCode);
        using var shipper=await h.Login(h.ShipperName);using var consignee=await h.Login(h.ConsigneeName);using var unrelated=await h.Login("unrelated.notice");
        foreach(var recipient in new[]{shipper,consignee}){var note=Assert.Single((await recipient.GetFromJsonAsync<NotificationPage>("/api/notifications"))!.Items);Assert.Equal("tracking-updated",note.Kind);Assert.Equal(item.Id,note.ContainerId);Assert.Contains("In transit",note.Message);Assert.Contains("Arabian Sea",note.Message);}
        Assert.Equal(0,(await unrelated.GetFromJsonAsync<NotificationPage>("/api/notifications"))!.UnreadCount);Assert.Equal(1,(await h.Admin.GetFromJsonAsync<NotificationPage>("/api/notifications"))!.UnreadCount);
        using var stale=Tracking(item);Assert.Equal(HttpStatusCode.PreconditionFailed,(await h.Admin.SendAsync(stale)).StatusCode);
        using var scope=h.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();Assert.Equal(2,await db.Notifications.CountAsync(x=>x.Kind=="tracking-updated"));Assert.Equal(1,await db.Set<ContainerTrackingEvent>().CountAsync());
    }
    [Fact]
    public async Task Notifications_are_owner_scoped_paged_and_read_idempotently(){
        using var h=await Setup();await h.Create();await h.Create();using var employee=await h.Login(h.EmployeeName);
        var own=(await employee.GetFromJsonAsync<NotificationPage>("/api/notifications?pageSize=1"))!;var second=(await employee.GetFromJsonAsync<NotificationPage>("/api/notifications?page=2&pageSize=1"))!;
        Assert.Equal(2,own.TotalCount);Assert.Equal(2,own.UnreadCount);Assert.NotEqual(own.Items[0].Id,second.Items[0].Id);
        Assert.Equal(HttpStatusCode.NotFound,(await h.Admin.PutAsync($"/api/notifications/{own.Items[0].Id}/read",null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await employee.PutAsync($"/api/notifications/{own.Items[0].Id}/read",null)).StatusCode);Assert.Equal(HttpStatusCode.NoContent,(await employee.PutAsync($"/api/notifications/{own.Items[0].Id}/read",null)).StatusCode);
        Assert.Equal(1,(await employee.GetFromJsonAsync<NotificationPage>("/api/notifications?unreadOnly=true"))!.TotalCount);
        Assert.Equal(HttpStatusCode.NoContent,(await h.Admin.PutAsync("/api/notifications/read-all",null)).StatusCode);Assert.Equal(1,(await employee.GetFromJsonAsync<NotificationPage>("/api/notifications"))!.UnreadCount);
        Assert.Equal(HttpStatusCode.NoContent,(await employee.PutAsync("/api/notifications/read-all",null)).StatusCode);Assert.Equal(0,(await employee.GetFromJsonAsync<NotificationPage>("/api/notifications"))!.UnreadCount);
        using var anonymous=h.Factory.CreateApiClient(false);Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/notifications")).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await employee.GetAsync("/api/notifications?page=0")).StatusCode);
    }
    [Fact]
    public async Task Rejected_container_creation_does_not_create_notifications(){
        using var h=await Setup();var response=await h.Admin.PostAsJsonAsync("/api/containers",h.Input() with{DestinationPortId=h.Origin});Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
        using var scope=h.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();Assert.Empty(db.Notifications);Assert.Empty(db.ContainerRegistrations);
    }
}
