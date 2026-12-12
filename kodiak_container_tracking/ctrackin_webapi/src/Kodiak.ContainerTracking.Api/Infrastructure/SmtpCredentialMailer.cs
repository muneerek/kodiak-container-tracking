using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
namespace Kodiak.ContainerTracking.Api.Infrastructure;
// Consignee-specific template. Transport and SMTP configuration are shared by the entire application.
public sealed class SmtpCredentialMailer(EmailSettingsService settings,IApplicationEmailSender sender):ICredentialMailer
{
    public async Task<EmailDelivery> SendAsync(string recipient,string company,string userName,string password,CancellationToken ct){
        var applicationUrl=await settings.ApplicationUrlAsync(ct);
        if(!Uri.TryCreate(applicationUrl,UriKind.Absolute,out var url)||url.Scheme is not ("http" or "https"))return new(false,"Login saved. Email is not configured. Set the application URL in Email configuration, then use Resend email.","Pending");
        var body=$"Hello {company},\n\nYour Kodiak consignee account is ready.\n\nSign in: {url.AbsoluteUri}\nUsername: {userName}\nInitial password: {password}\n\nAfter signing in, open your profile from the header icon and choose Change password.\n\nIf you were not expecting this account, contact your Kodiak administrator.";
        var result=await sender.SendAsync(new ApplicationEmail(recipient,"Your Kodiak consignee login",body),ct);
        return result with {Message=result.Sent?"Login details were sent by email.":"Login saved. "+result.Message};
    }
}
