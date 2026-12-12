using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using MailKit.Security;
using MimeKit;
namespace Kodiak.ContainerTracking.Api.Infrastructure;
public sealed class SmtpOptions {
    public string Host {get;set;}="";public int Port {get;set;}=587;
    public string UserName {get;set;}="";public string Password {get;set;}="";
    public string FromAddress {get;set;}="";public string FromName {get;set;}="Kodiak";
    public string Security {get;set;}="StartTls";public string ApplicationUrl {get;set;}="";
}

public sealed class SmtpApplicationEmailSender(EmailSettingsService settings,ILogger<SmtpApplicationEmailSender> logger):IApplicationEmailSender
{
    public async Task<EmailDelivery> SendAsync(ApplicationEmail email,CancellationToken ct){
        try{
            var options=await settings.ResolveAsync(ct);
            if(options==null)return new(false,"Email is pending because outgoing email is disabled.","Pending");
            if(string.IsNullOrWhiteSpace(options.Host)||string.IsNullOrWhiteSpace(options.FromAddress))return new(false,"Email is not configured. Configure the application SMTP settings and retry.","Pending");
            if(options.Port is <1 or >65535||options.Security is not ("StartTls" or "SslOnConnect"))return new(false,"The SMTP port or TLS setting is invalid.","Failed");
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var message=new MimeMessage();message.From.Add(new MailboxAddress(options.FromName,options.FromAddress));message.To.Add(MailboxAddress.Parse(email.Recipient));message.Subject=email.Subject;
            message.Body=new BodyBuilder{TextBody=email.TextBody,HtmlBody=email.HtmlBody}.ToMessageBody();
            using var smtp=new MailKit.Net.Smtp.SmtpClient{Timeout=15000};
            await smtp.ConnectAsync(options.Host,options.Port,options.Security=="SslOnConnect"?SecureSocketOptions.SslOnConnect:SecureSocketOptions.StartTls,timeout.Token);
            if(!string.IsNullOrWhiteSpace(options.UserName))await smtp.AuthenticateAsync(options.UserName,options.Password,timeout.Token);
            await smtp.SendAsync(message,timeout.Token);
            try{await smtp.DisconnectAsync(true,timeout.Token);}catch{ /* SMTP already accepted the message. */ }
            return new(true,"Email was sent.","Sent");
        }catch(Exception e) when(e is not OutOfMemoryException){
            logger.LogWarning("Application email was not delivered. Failure type: {FailureType}. Message contents and credentials are excluded.",e.GetType().Name);
            return new(false,"Email could not be delivered. Check the application SMTP settings and retry.","Failed");
        }
    }
}
