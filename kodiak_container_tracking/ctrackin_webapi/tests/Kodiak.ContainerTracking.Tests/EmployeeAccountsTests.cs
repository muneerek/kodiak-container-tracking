using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
namespace Kodiak.ContainerTracking.Tests;
public sealed class EmployeeAccountsTests
{
    private static EmployeeLoginRequest Login(bool send=false)=>new("employee.login",TestData.Password,TestData.Password,send);
    private static CreateEmployeeWithLoginRequest Input(bool send=false)=>new(TestData.Employee(),Login(send));
    private sealed class Mailer:IEmployeeCredentialMailer {
        public bool Sent=true;public int Calls;public string? Recipient;public string? Name;
        public Task<EmailDelivery> SendAsync(string recipient,string company,string userName,string password,CancellationToken ct){Calls++;Recipient=recipient;Name=company;Assert.Equal(TestData.Password,password);return Task.FromResult(new EmailDelivery(Sent,Sent?"Sent":"Unavailable"));}
    }
    private static Task<HttpResponseMessage> Reset(HttpClient client,int employeeId,EmployeeLoginResponse user,EmployeeLoginRequest request){
        var message=new HttpRequestMessage(HttpMethod.Put,$"/api/employees/{employeeId}/logins/{user.AppUserId}"){Content=JsonContent.Create(request)};message.Headers.TryAddWithoutValidation("If-Match",'"'+user.Version+'"');return client.SendAsync(message);
    }
    [Fact]
    public async Task Employee_type_four_has_operational_access_but_cannot_manage_superadmin_accounts(){
        using var factory=new ApiFactory(useJwt:true);using var admin=factory.CreateApiClient(false);var rootId=await factory.SeedAdminAsync();
        var root=await SignIn(admin,"superadmin",TestData.Password);admin.DefaultRequestHeaders.Authorization=new("Bearer",root.AccessToken);
        var account=(await (await admin.PostAsJsonAsync("/api/employees/with-login",Input())).Content.ReadFromJsonAsync<EmployeeAccountDelivery>())!;Assert.Equal(4,account.Login.UserType);
        using var employee=factory.CreateApiClient(false);var login=await SignIn(employee,"employee.login",TestData.Password);employee.DefaultRequestHeaders.Authorization=new("Bearer",login.AccessToken);Assert.Equal(UserType.Employee,login.User.UserType);
        foreach(var path in new[]{"/api/dashboard/overview","/api/containers","/api/shippers","/api/consignees","/api/employees","/api/masters/Countries","/api/settings/email","/api/email/history","/api/reports/options","/api/roles","/api/users"})Assert.Equal(HttpStatusCode.OK,(await employee.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,(await employee.PostAsJsonAsync("/api/consignees",TestData.Consignee())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await employee.GetAsync($"/api/users/{rootId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await employee.GetAsync($"/api/employees/{account.Employee.UniqueId}/logins")).StatusCode);
    }
    [Fact]
    public async Task Admin_creates_employee_and_hashed_employee_login_atomically_and_uses_employee_email_template(){
        var mailer=new Mailer();using var factory=new ApiFactory(employeeMailer:mailer);using var admin=factory.CreateApiClient();
        var response=await admin.PostAsJsonAsync("/api/employees/with-login",Input(true));Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=(await response.Content.ReadFromJsonAsync<EmployeeAccountDelivery>())!;
        Assert.Equal(4,result.Login.UserType);Assert.True(result.Email.Sent);Assert.Equal("Sent",result.Login.Email!.Status);Assert.Equal("aisha@example.com",mailer.Recipient);Assert.Equal("Aisha Khan",mailer.Name);
        Assert.DoesNotContain(TestData.Password,await response.Content.ReadAsStringAsync());
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var user=await db.Users.SingleAsync();var employee=await db.Employees.SingleAsync();
        Assert.Equal(UserType.Employee,user.UserType);Assert.Equal(employee.UniqueId,user.LinkedUniqueId);Assert.Equal(employee.UniqueCode,user.LinkedUniqueCode);Assert.NotEqual(TestData.Password,user.UserPassword);
        Assert.DoesNotContain(TestData.Password,string.Join("",await db.AccessAuditEvents.Select(x=>x.Changes).ToListAsync()));
        var history=await db.EmailHistory.SingleAsync();Assert.Equal("Sent",history.Status);Assert.Equal(PartyType.Employee,history.PartyType);Assert.Equal("aisha@example.com",history.Recipient);
        Assert.Equal(UserType.Employee,(await SignIn(admin,"employee.login",TestData.Password)).User.UserType);
    }
    [Theory]
    [InlineData("duplicate")][InlineData("mismatch")][InlineData("designation")][InlineData("terminated")]
    public async Task Invalid_create_rolls_back_employee_login_and_email(string scenario){
        using var factory=new ApiFactory();using var admin=factory.CreateApiClient();var input=Input();
        if(scenario=="duplicate")Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/employees/with-login",input)).StatusCode);
        input=scenario switch{"mismatch"=>input with{Login=input.Login with{ConfirmPassword="different-password"}},"designation"=>input with{Employee=input.Employee with{DesignationId=99999}},"terminated"=>input with{Employee=input.Employee with{UserStatus=EmployeeStatus.Terminated}},_=>input};
        var response=await admin.PostAsJsonAsync("/api/employees/with-login",input);Assert.True((int)response.StatusCode is 400 or 409);
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var count=scenario=="duplicate"?1:0;Assert.Equal(count,await db.Employees.CountAsync());Assert.Equal(count,await db.Users.CountAsync());Assert.Equal(count,await db.ConsigneeLoginEmails.CountAsync());
    }
    [Fact]
    public async Task Existing_employee_gets_login_and_failed_email_can_be_resent_without_changing_password(){
        var mailer=new Mailer{Sent=false};using var factory=new ApiFactory(employeeMailer:mailer);using var admin=factory.CreateApiClient();
        var employee=(await (await admin.PostAsJsonAsync("/api/employees",TestData.Employee())).Content.ReadFromJsonAsync<PartyResponse>())!;
        var response=await admin.PostAsJsonAsync($"/api/employees/{employee.UniqueId}/login",Login(true));Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=(await response.Content.ReadFromJsonAsync<EmployeeAccountDelivery>())!;Assert.Equal("Failed",result.Email.Status);Assert.True(result.Login.Email!.CanResend);
        Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync($"/api/employees/{employee.UniqueId}/login",Login())).StatusCode);
        mailer.Sent=true;response=await admin.PostAsync($"/api/employees/{employee.UniqueId}/logins/{result.Login.AppUserId}/resend",null);Assert.True((await response.Content.ReadFromJsonAsync<EmailDelivery>())!.Sent);Assert.Equal(2,mailer.Calls);
        var login=Assert.Single((await admin.GetFromJsonAsync<EmployeeLoginResponse[]>($"/api/employees/{employee.UniqueId}/logins"))!);Assert.Equal("Sent",login.Email!.Status);Assert.Equal(result.Login.Version,login.Version);
        Assert.Equal(HttpStatusCode.NotFound,(await admin.PostAsync($"/api/consignees/{employee.UniqueId}/logins/{login.AppUserId}/resend",null)).StatusCode);
    }
    [Fact]
    public async Task Missing_email_keeps_employee_login_saved_and_pending(){
        var mailer=new Mailer();using var factory=new ApiFactory(employeeMailer:mailer);using var admin=factory.CreateApiClient();
        var response=await admin.PostAsJsonAsync("/api/employees/with-login",Input(true) with {Employee=TestData.Employee() with {EmailId=null}});Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=(await response.Content.ReadFromJsonAsync<EmployeeAccountDelivery>())!;Assert.Equal("Pending",result.Email.Status);Assert.True(result.Login.Email!.CanResend);Assert.Equal(0,mailer.Calls);
        Assert.Equal(UserType.Employee,(await SignIn(admin,"employee.login",TestData.Password)).User.UserType);
    }
    [Fact]
    public async Task Employee_can_change_own_password_and_admin_reset_revokes_existing_tokens(){
        using var factory=new ApiFactory(useJwt:true);using var admin=factory.CreateApiClient(false);await factory.SeedAdminAsync();var adminLogin=await SignIn(admin,"superadmin",TestData.Password);admin.DefaultRequestHeaders.Authorization=new("Bearer",adminLogin.AccessToken);
        var account=(await (await admin.PostAsJsonAsync("/api/employees/with-login",Input())).Content.ReadFromJsonAsync<EmployeeAccountDelivery>())!;
        using var employee=factory.CreateApiClient(false);var login=await SignIn(employee,"employee.login",TestData.Password);employee.DefaultRequestHeaders.Authorization=new("Bearer",login.AccessToken);
        Assert.Equal(HttpStatusCode.OK,(await employee.GetAsync($"/api/employees/{account.Employee.UniqueId}/logins")).StatusCode);
        const string changed="Employee-new-password-2026";Assert.Equal(HttpStatusCode.NoContent,(await employee.PutAsJsonAsync("/api/profile/password",new ChangeOwnPasswordRequest(TestData.Password,changed,changed))).StatusCode);
        login=await SignIn(employee,"employee.login",changed);employee.DefaultRequestHeaders.Authorization=new("Bearer",login.AccessToken);
        var current=Assert.Single((await admin.GetFromJsonAsync<EmployeeLoginResponse[]>($"/api/employees/{account.Employee.UniqueId}/logins"))!);Assert.Equal("Expired",current.Email!.Status);
        Assert.Equal(HttpStatusCode.OK,(await Reset(admin,account.Employee.UniqueId,current,Login())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await employee.GetAsync("/api/profile/avatar")).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await employee.PostAsJsonAsync("/api/auth/refresh",new{refreshToken=login.RefreshToken})).StatusCode);
        Assert.Equal(UserType.Employee,(await SignIn(employee,"employee.login",TestData.Password)).User.UserType);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Reset(admin,account.Employee.UniqueId,current,Login())).StatusCode);
    }
    [Fact]
    public async Task Ordinary_admin_cannot_read_or_reset_protected_superadmin_and_reset_preserves_access(){
        using var factory=new ApiFactory();using var super=factory.CreateApiClient();await factory.SeedAdminAsync();
        int id;using(var scope=factory.Services.CreateScope())id=(await scope.ServiceProvider.GetRequiredService<TrackingDbContext>().Users.SingleAsync()).LinkedUniqueId;
        var user=Assert.Single((await super.GetFromJsonAsync<EmployeeLoginResponse[]>($"/api/employees/{id}/logins"))!);
        using var admin=factory.CreateApiClient(false);admin.DefaultRequestHeaders.Add("X-Test-Access","ordinary-admin");
        Assert.Equal(HttpStatusCode.NotFound,(await admin.GetAsync($"/api/employees/{id}/logins")).StatusCode);
        var request=Login() with{UserName=user.UserName};Assert.Equal(HttpStatusCode.NotFound,(await Reset(admin,id,user,request)).StatusCode);
        var result=await Reset(super,id,user,request);Assert.Equal(HttpStatusCode.OK,result.StatusCode);Assert.Equal(1,(await result.Content.ReadFromJsonAsync<EmployeeAccountDelivery>())!.Login.UserType);
        Assert.Equal(HttpStatusCode.NotFound,(await admin.PostAsync($"/api/employees/{id}/logins/{user.AppUserId}/resend",null)).StatusCode);
    }
    private static async Task<AuthenticationResponse> SignIn(HttpClient client,string user,string password){var response=await client.PostAsJsonAsync("/api/auth/login",new{userName=user,password});Assert.Equal(HttpStatusCode.OK,response.StatusCode);return (await response.Content.ReadFromJsonAsync<AuthenticationResponse>())!;}
}
