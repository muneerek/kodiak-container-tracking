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
public sealed class ConsigneeAccountsTests
{
    private static CreateConsigneeWithLoginRequest Input(string name="customer.login",bool send=true)=>new(TestData.Consignee(),new(name,TestData.Password,TestData.Password,send));
    private sealed class Mailer:ICredentialMailer {
        public int Calls;public string? Recipient;public string? UserName;public bool Delivered=true;
        public Task<EmailDelivery> SendAsync(string recipient,string company,string userName,string password,CancellationToken ct){Calls++;Recipient=recipient;UserName=userName;Assert.Equal(TestData.Password,password);return Task.FromResult(new EmailDelivery(Delivered,Delivered?"Sent":"Not delivered"));}
    }
    [Fact]
    public async Task Admin_creates_atomic_consignee_and_hashed_type_2_login_and_emails_credentials(){
        var mailer=new Mailer();using var factory=new ApiFactory(mailer:mailer);using var client=factory.CreateApiClient();
        var response=await client.PostAsJsonAsync("/api/consignees/with-login",Input());Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=(await response.Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        Assert.Equal(2,result.Login.UserType);Assert.True(result.Email.Sent);Assert.Equal(1,mailer.Calls);Assert.Equal("contact@example.com",mailer.Recipient);
        Assert.DoesNotContain(TestData.Password,await response.Content.ReadAsStringAsync());
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();
        var user=await db.Users.SingleAsync();var consignee=await db.Consignees.SingleAsync();
        Assert.Equal(UserType.Consignee,user.UserType);Assert.Equal(consignee.UniqueId,user.LinkedUniqueId);Assert.Equal(consignee.UniqueCode,user.LinkedUniqueCode);Assert.NotEqual(TestData.Password,user.UserPassword);
        Assert.DoesNotContain(TestData.Password,string.Join("",await db.AccessAuditEvents.Select(x=>x.Changes).ToListAsync()));
        var login=await SignIn(client,"customer.login",TestData.Password);Assert.Equal(UserType.Consignee,login.User.UserType);
    }
    [Theory]
    [InlineData("duplicate")][InlineData("mismatch")][InlineData("country")][InlineData("blacklisted")]
    public async Task Invalid_create_rolls_back_company_and_login(string scenario){
        using var factory=new ApiFactory();using var client=factory.CreateApiClient();var input=Input(send:false);
        if(scenario=="duplicate"){Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync("/api/consignees/with-login",input)).StatusCode);}
        input=scenario switch {"mismatch"=>input with {Login=input.Login with {ConfirmPassword="different-password"}},"country"=>input with {Company=input.Company with {CountryId=99999}},"blacklisted"=>input with {Company=input.Company with {Status=BusinessStatus.Blacklisted}},_=>input};
        var response=await client.PostAsJsonAsync("/api/consignees/with-login",input);Assert.True((int)response.StatusCode is 400 or 409);
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();
        Assert.Equal(scenario=="duplicate"?1:0,await db.Consignees.CountAsync());Assert.Equal(scenario=="duplicate"?1:0,await db.Users.CountAsync());
    }
    [Fact]
    public async Task Email_failure_is_reported_without_undoing_or_duplicating_the_account(){
        var mailer=new Mailer{Delivered=false};using var factory=new ApiFactory(mailer:mailer);using var client=factory.CreateApiClient();
        var response=await client.PostAsJsonAsync("/api/consignees/with-login",Input());var result=(await response.Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.False(result.Email.Sent);Assert.Equal("Not delivered",result.Email.Message);
        using var scope=factory.Services.CreateScope();Assert.Single(scope.ServiceProvider.GetRequiredService<TrackingDbContext>().Users);
    }
    [Fact]
    public async Task Existing_consignee_can_receive_login_and_reset_cannot_target_another_company(){
        using var factory=new ApiFactory();using var client=factory.CreateApiClient();
        var company=(await (await client.PostAsJsonAsync("/api/consignees",TestData.Consignee())).Content.ReadFromJsonAsync<PartyResponse>())!;
        var other=(await (await client.PostAsJsonAsync("/api/consignees",TestData.Consignee("Other"))).Content.ReadFromJsonAsync<PartyResponse>())!;
        var response=await client.PostAsJsonAsync($"/api/consignees/{company.UniqueId}/login",Input(send:false).Login);
        var account=(await response.Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync($"/api/consignees/{company.UniqueId}/login",Input("second",false).Login)).StatusCode);
        using var reset=new HttpRequestMessage(HttpMethod.Put,$"/api/consignees/{other.UniqueId}/logins/{account.Login.AppUserId}"){Content=JsonContent.Create(Input(send:false).Login)};
        reset.Headers.TryAddWithoutValidation("If-Match",'"'+account.Login.Version+'"');Assert.Equal(HttpStatusCode.NotFound,(await client.SendAsync(reset)).StatusCode);
    }
    [Fact]
    public async Task Unconfigured_smtp_reports_saved_login_without_claiming_delivery(){
        using var factory=new ApiFactory();using var admin=factory.CreateApiClient();
        var response=await admin.PostAsJsonAsync("/api/consignees/with-login",Input());
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=(await response.Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        Assert.False(result.Email.Sent);Assert.Contains("not configured",result.Email.Message);
        Assert.Equal(UserType.Consignee,(await SignIn(admin,"customer.login",TestData.Password)).User.UserType);
    }
    [Fact]
    public async Task Admin_password_reset_invalidates_existing_consignee_sessions(){
        using var factory=new ApiFactory(useJwt:true);using var admin=factory.CreateApiClient(false);await factory.SeedAdminAsync();
        var adminLogin=await SignIn(admin,"superadmin",TestData.Password);admin.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",adminLogin.AccessToken);
        var account=(await (await admin.PostAsJsonAsync("/api/consignees/with-login",Input(send:false))).Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!;
        using var customer=factory.CreateApiClient(false);var login=await SignIn(customer,"customer.login",TestData.Password);customer.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",login.AccessToken);
        const string replacement="Reset-customer-password-2026";
        using var reset=new HttpRequestMessage(HttpMethod.Put,$"/api/consignees/{account.Company.UniqueId}/logins/{account.Login.AppUserId}"){Content=JsonContent.Create(new ConsigneeLoginRequest("customer.login",replacement,replacement,false))};
        reset.Headers.TryAddWithoutValidation("If-Match",'"'+account.Login.Version+'"');
        Assert.Equal(HttpStatusCode.OK,(await admin.SendAsync(reset)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await customer.GetAsync("/api/profile/avatar")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await customer.PostAsJsonAsync("/api/auth/refresh",new{refreshToken=login.RefreshToken})).StatusCode);
        Assert.Equal(UserType.Consignee,(await SignIn(customer,"customer.login",replacement)).User.UserType);
    }
    [Fact]
    public async Task Own_password_requires_current_password_and_revokes_all_old_tokens(){
        using var factory=new ApiFactory(useJwt:true);using var admin=factory.CreateApiClient(false);await factory.SeedAdminAsync();
        var adminLogin=await SignIn(admin,"superadmin",TestData.Password);admin.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",adminLogin.AccessToken);
        var create=await admin.PostAsJsonAsync("/api/consignees/with-login",Input(send:false));Assert.Equal(HttpStatusCode.OK,create.StatusCode);
        using var customer=factory.CreateApiClient(false);var login=await SignIn(customer,"customer.login",TestData.Password);customer.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",login.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden,(await customer.GetAsync("/api/consignees/1/logins")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await customer.PostAsJsonAsync("/api/consignees/with-login",Input("intruder",false))).StatusCode);
        const string replacement="New-customer-password-2026";
        Assert.Equal(HttpStatusCode.BadRequest,(await customer.PutAsJsonAsync("/api/profile/password",new ChangeOwnPasswordRequest("incorrect-password",replacement,replacement))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await customer.PutAsJsonAsync("/api/profile/password",new ChangeOwnPasswordRequest(TestData.Password,replacement,replacement))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await customer.GetAsync("/api/profile/avatar")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await customer.PostAsJsonAsync("/api/auth/refresh",new {refreshToken=login.RefreshToken})).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await customer.PostAsJsonAsync("/api/auth/login",new {userName="customer.login",password=TestData.Password})).StatusCode);
        Assert.Equal(UserType.Consignee,(await SignIn(customer,"customer.login",replacement)).User.UserType);
    }
    [Fact]
    public async Task Consignee_can_upload_own_logo_and_header_avatar_but_cannot_read_another_company_logo(){
        var root=Path.Combine(Path.GetTempPath(),"kodiak-consignee-logo-"+Guid.NewGuid().ToString("N"));
        try{
            using var factory=new ApiFactory(useJwt:true,settings:new(){["PhotoStorage:RootPath"]=root});using var admin=factory.CreateApiClient(false);await factory.SeedAdminAsync();
            var adminLogin=await SignIn(admin,"superadmin",TestData.Password);admin.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",adminLogin.AccessToken);
            var company=(await (await admin.PostAsJsonAsync("/api/consignees/with-login",Input(send:false))).Content.ReadFromJsonAsync<ConsigneeAccountDelivery>())!.Company;
            var other=(await (await admin.PostAsJsonAsync("/api/consignees",TestData.Consignee("Other"))).Content.ReadFromJsonAsync<PartyResponse>())!;
            using var customer=factory.CreateApiClient(false);var login=await SignIn(customer,"customer.login",TestData.Password);customer.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",login.AccessToken);
            var bytes=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
            using var multipart=new MultipartFormDataContent();multipart.Add(new ByteArrayContent(bytes),"photo","logo.png");
            using var upload=new HttpRequestMessage(HttpMethod.Put,$"/api/consignees/{company.UniqueId}/logo"){Content=multipart};upload.Headers.TryAddWithoutValidation("If-Match",'"'+company.Version+'"');
            var response=await customer.SendAsync(upload);Assert.Equal(HttpStatusCode.OK,response.StatusCode);var saved=(await response.Content.ReadFromJsonAsync<PartyResponse>())!;Assert.StartsWith("consignees/",saved.Logo);
            Assert.Equal(bytes,await customer.GetByteArrayAsync($"/api/consignees/{company.UniqueId}/logo"));Assert.Equal(bytes,await customer.GetByteArrayAsync("/api/profile/avatar"));
            Assert.Equal(HttpStatusCode.Forbidden,(await customer.GetAsync($"/api/consignees/{other.UniqueId}/logo")).StatusCode);
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    private static async Task<AuthenticationResponse> SignIn(HttpClient client,string name,string password){var response=await client.PostAsJsonAsync("/api/auth/login",new{userName=name,password});Assert.Equal(HttpStatusCode.OK,response.StatusCode);return (await response.Content.ReadFromJsonAsync<AuthenticationResponse>())!;}
}
