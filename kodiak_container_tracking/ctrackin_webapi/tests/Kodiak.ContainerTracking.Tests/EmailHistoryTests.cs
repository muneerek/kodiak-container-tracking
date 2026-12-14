using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
namespace Kodiak.ContainerTracking.Tests;

public sealed class EmailHistoryTests
{
    private sealed class Mailer : ICredentialMailer
    {
        public bool Delivered;
        public Task<EmailDelivery> SendAsync(string recipient,string company,string userName,string password,CancellationToken ct)
            => Task.FromResult(new EmailDelivery(Delivered,Delivered?"Accepted":"SMTP unavailable",Delivered?"Sent":"Failed"));
    }
    private static CreateConsigneeWithLoginRequest Input(bool send=true) =>
        new(TestData.Consignee(),new("history.customer",TestData.Password,TestData.Password,send));

    [Fact]
    public async Task Failed_email_retry_keeps_both_attempts_and_never_exposes_credentials()
    {
        var mailer=new Mailer(); using var factory=new ApiFactory(mailer:mailer); using var client=factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync("/api/consignees/with-login",Input())).StatusCode);
        var json=await client.GetStringAsync("/api/email/history");
        Assert.DoesNotContain(TestData.Password,json);
        var row=Assert.Single(JsonDocument.Parse(json).RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Failed",row.GetProperty("status").GetString());Assert.True(row.GetProperty("canResend").GetBoolean());
        var id=row.GetProperty("id").GetInt64();mailer.Delivered=true;
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsync($"/api/email/history/{id}/resend",null)).StatusCode);
        var history=JsonDocument.Parse(await client.GetStringAsync("/api/email/history")).RootElement;
        Assert.Equal(2,history.GetProperty("totalCount").GetInt32());
        var rows=history.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal("Sent",rows[0].GetProperty("status").GetString());Assert.Equal("Failed",rows[1].GetProperty("status").GetString());
        Assert.All(rows,x=>Assert.False(x.GetProperty("canResend").GetBoolean()));
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsync($"/api/email/history/{id}/resend",null)).StatusCode);
        using var scope=factory.Services.CreateScope();Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<TrackingDbContext>().Users.CountAsync());
        var filtered=JsonDocument.Parse(await client.GetStringAsync("/api/email/history?status=Failed&search=contact%40example.com&pageSize=1")).RootElement;
        Assert.Equal(1,filtered.GetProperty("totalCount").GetInt32());Assert.Single(filtered.GetProperty("items").EnumerateArray());
    }
    [Fact]
    public async Task Unsent_accounts_have_no_history_and_access_is_restricted()
    {
        using var factory=new ApiFactory();using var client=factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync("/api/consignees/with-login",Input(false))).StatusCode);
        var result=JsonDocument.Parse(await client.GetStringAsync("/api/email/history")).RootElement;
        Assert.Equal(0,result.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/email/history?page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/email/history?status=unknown")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsync("/api/email/history/999/resend",null)).StatusCode);
        using var outsider=factory.CreateApiClient(false);
        Assert.Equal(HttpStatusCode.Unauthorized,(await outsider.GetAsync("/api/email/history")).StatusCode);
        outsider.DefaultRequestHeaders.Add("X-Test-Access","consignee");
        Assert.Equal(HttpStatusCode.Forbidden,(await outsider.GetAsync("/api/email/history")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await outsider.PostAsync("/api/email/history/1/resend",null)).StatusCode);
    }
    [Fact]
    public async Task Interrupted_attempt_becomes_retryable_after_lease_but_active_delivery_is_not_retryable()
    {
        using var factory=new ApiFactory(mailer:new Mailer());using var client=factory.CreateApiClient();
        await client.PostAsJsonAsync("/api/consignees/with-login",Input());
        long id;
        using(var scope=factory.Services.CreateScope()) {
            var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var history=await db.EmailHistory.SingleAsync();id=history.Id;
            history.Status="Sending";history.CompletedOn=null;history.CreatedOn=DateTime.UtcNow.AddMinutes(-3);
            var queue=await db.ConsigneeLoginEmails.SingleAsync();queue.LeaseUntil=DateTimeOffset.UtcNow.AddMinutes(1);await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsync($"/api/email/history/{id}/resend",null)).StatusCode);
        using(var scope=factory.Services.CreateScope()) {
            var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();var queue=await db.ConsigneeLoginEmails.SingleAsync();queue.LeaseUntil=DateTimeOffset.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();
        }
        var result=JsonDocument.Parse(await client.GetStringAsync("/api/email/history?status=Failed")).RootElement;
        var row=Assert.Single(result.GetProperty("items").EnumerateArray());Assert.Equal("Failed",row.GetProperty("status").GetString());Assert.True(row.GetProperty("canResend").GetBoolean());
        Assert.Contains("unknown",row.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsync($"/api/email/history/{id}/resend",null)).StatusCode);
    }
    [Fact]
    public async Task Missing_smtp_configuration_is_recorded_as_a_failed_attempt()
    {
        using var factory=new ApiFactory(settings:new() { ["Smtp:ApplicationUrl"]="", ["Smtp:Host"]="" });using var client=factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync("/api/consignees/with-login",Input())).StatusCode);
        var row=Assert.Single(JsonDocument.Parse(await client.GetStringAsync("/api/email/history")).RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Failed",row.GetProperty("status").GetString());Assert.True(row.GetProperty("canResend").GetBoolean());
        Assert.Contains("not configured",row.GetProperty("message").GetString());
    }
    [Fact]
    public async Task Expired_or_changed_credentials_cannot_be_retried_from_old_history()
    {
        using var factory=new ApiFactory(mailer:new Mailer());using var client=factory.CreateApiClient();
        await client.PostAsJsonAsync("/api/consignees/with-login",Input());
        long id;
        using(var scope=factory.Services.CreateScope()) {
            var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();id=(await db.EmailHistory.SingleAsync()).Id;
            var queue=await db.ConsigneeLoginEmails.SingleAsync();queue.CreatedOn=DateTimeOffset.UtcNow.AddDays(-8);await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsync($"/api/email/history/{id}/resend",null)).StatusCode);
        using(var scope=factory.Services.CreateScope()) {
            var db=scope.ServiceProvider.GetRequiredService<TrackingDbContext>();
            var queue=await db.ConsigneeLoginEmails.Include(x=>x.User).SingleAsync();queue.CreatedOn=DateTimeOffset.UtcNow;queue.User.Version++;await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsync($"/api/email/history/{id}/resend",null)).StatusCode);
    }
}
