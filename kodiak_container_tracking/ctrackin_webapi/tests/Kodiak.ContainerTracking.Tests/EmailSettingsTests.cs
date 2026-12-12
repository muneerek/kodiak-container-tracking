using System.Net;
using System.Net.Http.Json;
using Kodiak.ContainerTracking.Api.Infrastructure;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
namespace Kodiak.ContainerTracking.Tests;

public sealed class EmailSettingsTests
{
    private sealed class SharedSender:IApplicationEmailSender {
        public ApplicationEmail? Message;
        public Task<EmailDelivery> SendAsync(ApplicationEmail email,CancellationToken ct){Message=email;return Task.FromResult(new EmailDelivery(true,"Sent","Sent"));}
    }
    [Fact]
    public async Task Credential_template_uses_shared_application_sender_and_configured_application_url(){
        using var factory=new ApiFactory(settings:new(){["Smtp:ApplicationUrl"]="https://tracking.example.com"});using var admin=factory.CreateApiClient();
        using var scope=factory.Services.CreateScope();var sender=new SharedSender();
        var template=new SmtpCredentialMailer(scope.ServiceProvider.GetRequiredService<EmailSettingsService>(),sender);
        var result=await template.SendAsync("recipient@example.com","Customer","customer.login",TestData.Password,default);
        Assert.True(result.Sent);Assert.Equal("recipient@example.com",sender.Message!.Recipient);Assert.Equal("Your Kodiak consignee login",sender.Message.Subject);
        Assert.Contains("https://tracking.example.com",sender.Message.TextBody);Assert.Contains("customer.login",sender.Message.TextBody);Assert.Contains(TestData.Password,sender.Message.TextBody);
    }
    [Fact]
    public async Task Shared_sender_can_handle_other_notifications_without_a_login_application_url(){
        using var factory=new ApiFactory(settings:new(){["Smtp:Host"]="127.0.0.1",["Smtp:Port"]="1",["Smtp:FromAddress"]="sender@example.com",["Smtp:ApplicationUrl"]=""});using var admin=factory.CreateApiClient();
        using var scope=factory.Services.CreateScope();var sender=scope.ServiceProvider.GetRequiredService<IApplicationEmailSender>();
        var result=await sender.SendAsync(new ApplicationEmail("recipient@example.com","Container status updated","Your shipment arrived.","<p>Your shipment arrived.</p>"),default);
        Assert.False(result.Sent);Assert.Equal("Failed",result.Status);Assert.DoesNotContain("Login",result.Message);Assert.DoesNotContain("application URL",result.Message);
    }
    private static EmailSettingsRequest Settings(string? password="smtp-secret-123")=>new(true,"smtp.example.com",587,"StartTls","sender@example.com",password,false,"sender@example.com","Kodiak","https://tracking.example.com");
    private static CreateConsigneeWithLoginRequest Account(bool send=true)=>new(TestData.Consignee(),new("email.customer",TestData.Password,TestData.Password,send));
    private static Task<HttpResponseMessage> Save(HttpClient client,string version,EmailSettingsRequest request){
        var message=new HttpRequestMessage(HttpMethod.Put,"/api/settings/email"){Content=JsonContent.Create(request)};message.Headers.TryAddWithoutValidation("If-Match",'"'+version+'"');return client.SendAsync(message);
    }
    private sealed class Mailer:ICredentialMailer {
        public bool Sent;public int Calls;
        public Task<EmailDelivery> SendAsync(string recipient,string company,string userName,string password,CancellationToken ct){Calls++;Assert.Equal(TestData.Password,password);return Task.FromResult(new EmailDelivery(Sent,Sent?"Sent":"SMTP unavailable"));}
    }
    [Fact]
    public async Task Settings_encrypt_password_never_return_it_and_preserve_it_on_blank_updates(){
        using var factory=new ApiFactory();using var admin=factory.CreateApiClient();
        var initial=(await admin.GetFromJsonAsync<EmailSettingsResponse>("/api/settings/email"))!;Assert.Equal("0",initial.Version);
        var response=await Save(admin,"0",Settings());Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.DoesNotContain("smtp-secret-123",await response.Content.ReadAsStringAsync());
        var saved=(await response.Content.ReadFromJsonAsync<EmailSettingsResponse>())!;Assert.True(saved.HasPassword);Assert.Equal("Database",saved.Source);
        using(var scope=factory.Services.CreateScope()){
            var row=await scope.ServiceProvider.GetRequiredService<TrackingDbContext>().SmtpEmailConfigurations.SingleAsync();Assert.NotEqual("smtp-secret-123",row.ProtectedPassword);Assert.NotNull(row.ProtectedPassword);
            Assert.Equal("smtp-secret-123",(await scope.ServiceProvider.GetRequiredService<EmailSettingsService>().ResolveAsync(default))!.Password);
        }
        response=await Save(admin,saved.Version,Settings(null) with {Host="mail.company.example"});Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var updated=(await response.Content.ReadFromJsonAsync<EmailSettingsResponse>())!;Assert.True(updated.HasPassword);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Save(admin,saved.Version,Settings())).StatusCode);
        response=await Save(admin,updated.Version,Settings(null) with {ClearPassword=true});Assert.False((await response.Content.ReadFromJsonAsync<EmailSettingsResponse>())!.HasPassword);
    }
    [Fact]
    public async Task Settings_require_admin_and_reject_invalid_security_and_urls(){
        using var factory=new ApiFactory();using var anonymous=factory.CreateApiClient(false);using var admin=factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/settings/email")).StatusCode);
        using var forbidden=factory.CreateApiClient(false);forbidden.DefaultRequestHeaders.Add("X-Test-Access","normal");
        Assert.Equal(HttpStatusCode.Forbidden,(await forbidden.GetAsync("/api/settings/email")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Save(admin,"0",Settings() with {Security="None"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Save(admin,"0",Settings() with {ApplicationUrl="javascript:alert(1)"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Save(admin,"0",Settings() with {Port=0})).StatusCode);
    }
    [Fact]
    public async Task Failed_email_is_persisted_and_can_be_resent_without_resetting_password_or_duplicating_account(){
        var mailer=new Mailer();using var factory=new ApiFactory(mailer:mailer);using var admin=factory.CreateApiClient();
        var account=(await (await admin.PostAsJsonAsync("/api/consignees/with-login",Account())).Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        Assert.Equal("Failed",account.Email.Status);var login=Assert.Single((await admin.GetFromJsonAsync<ConsigneeLoginResponse[]>($"/api/consignees/{account.Company.UniqueId}/logins"))!);
        Assert.Equal("Failed",login.Email!.Status);Assert.True(login.Email.CanResend);Assert.Equal(1,login.Email.Attempts);
        using(var scope=factory.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var row=await db.ConsigneeLoginEmails.SingleAsync();Assert.NotEqual(TestData.Password,row.ProtectedPassword);Assert.NotNull(row.ProtectedPassword);
        }
        mailer.Sent=true;var route=$"/api/consignees/{account.Company.UniqueId}/logins/{login.AppUserId}/resend";
        var result=await admin.PostAsync(route,null);Assert.Equal(HttpStatusCode.OK,result.StatusCode);Assert.True((await result.Content.ReadFromJsonAsync<EmailDelivery>())!.Sent);
        login=Assert.Single((await admin.GetFromJsonAsync<ConsigneeLoginResponse[]>($"/api/consignees/{account.Company.UniqueId}/logins"))!);Assert.Equal("Sent",login.Email!.Status);Assert.False(login.Email.CanResend);Assert.Equal(2,login.Email.Attempts);Assert.NotNull(login.Email.SentOn);Assert.Equal(account.Login.Version,login.Version);
        Assert.Equal(HttpStatusCode.OK,(await admin.PostAsync(route,null)).StatusCode);Assert.Equal(2,mailer.Calls);
        using(var scope=factory.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();Assert.Null((await db.ConsigneeLoginEmails.SingleAsync()).ProtectedPassword);Assert.Single(db.Users);Assert.Single(db.Consignees);
        }
        Assert.Equal(HttpStatusCode.NotFound,(await admin.PostAsync($"/api/consignees/{account.Company.UniqueId+1}/logins/{login.AppUserId}/resend",null)).StatusCode);
    }
    [Fact]
    public async Task Missing_or_disabled_smtp_keeps_saved_login_pending(){
        using var factory=new ApiFactory();using var admin=factory.CreateApiClient();
        await Save(admin,"0",Settings() with {Enabled=false});
        var account=(await (await admin.PostAsJsonAsync("/api/consignees/with-login",Account())).Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        Assert.Equal("Pending",account.Email.Status);Assert.True(account.Login.Email!.CanResend);
        Assert.Equal("Pending",Assert.Single((await admin.GetFromJsonAsync<ConsigneeLoginResponse[]>($"/api/consignees/{account.Company.UniqueId}/logins"))!).Email!.Status);
    }
    [Fact]
    public async Task Unreachable_smtp_server_reports_failed_and_preserves_login_for_resend(){
        using var factory=new ApiFactory();using var admin=factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK,(await Save(admin,"0",Settings() with {Host="127.0.0.1",Port=1})).StatusCode);
        var response=await admin.PostAsJsonAsync("/api/consignees/with-login",Account());Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var account=(await response.Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        Assert.Equal("Failed",account.Email.Status);Assert.True(account.Login.Email!.CanResend);
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();Assert.Single(db.Users);Assert.Single(db.Consignees);Assert.Equal("Failed",(await db.ConsigneeLoginEmails.SingleAsync()).Status);
    }
    [Fact]
    public async Task Unrequested_email_is_pending_and_stale_credentials_cannot_be_resent(){
        var mailer=new Mailer();using var factory=new ApiFactory(mailer:mailer);using var admin=factory.CreateApiClient();
        var account=(await (await admin.PostAsJsonAsync("/api/consignees/with-login",Account(false))).Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        Assert.Equal(0,mailer.Calls);Assert.Equal("Pending",account.Login.Email!.Status);
        using(var scope=factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var user=await db.Users.SingleAsync();user.Version++;await db.SaveChangesAsync();}
        var login=Assert.Single((await admin.GetFromJsonAsync<ConsigneeLoginResponse[]>($"/api/consignees/{account.Company.UniqueId}/logins"))!);Assert.Equal("Expired",login.Email!.Status);Assert.False(login.Email.CanResend);
        Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsync($"/api/consignees/{account.Company.UniqueId}/logins/{login.AppUserId}/resend",null)).StatusCode);Assert.Equal(0,mailer.Calls);
    }
}
