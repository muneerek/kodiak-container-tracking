using System.ComponentModel.DataAnnotations;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
namespace Kodiak.ContainerTracking.Api.Infrastructure;

public sealed record EmailSettingsRequest(bool Enabled,[Required,StringLength(253)] string Host,[Range(1,65535)] int Port,
    [Required] string Security,[StringLength(256)] string UserName,[StringLength(1024)] string? Password,bool ClearPassword,
    [Required,EmailAddress,StringLength(254)] string FromAddress,[Required,StringLength(200)] string FromName,
    [Required,StringLength(2000)] string ApplicationUrl);
public sealed record EmailSettingsResponse(bool Enabled,string Host,int Port,string Security,string UserName,bool HasPassword,
    string FromAddress,string FromName,string ApplicationUrl,string Version,string Source,DateTimeOffset? UpdatedOn);

public sealed class EmailSettingsService(TrackingDbContext db,IDataProtectionProvider protection,IOptions<SmtpOptions> fallback,ICurrentActor actor)
{
    private readonly IDataProtector protector=protection.CreateProtector("Kodiak.SMTP.Password.v1");
    private void RequireAdmin(){if(!actor.IsAdmin)throw new BusinessException(403,"forbidden","Administrator access is required.");}
    public async Task<string> ApplicationUrlAsync(CancellationToken ct)=>
        await db.SmtpEmailConfigurations.AsNoTracking().Select(x=>x.ApplicationUrl).SingleOrDefaultAsync(ct) ?? fallback.Value.ApplicationUrl;
    public async Task<EmailSettingsResponse> GetAsync(CancellationToken ct){
        RequireAdmin();var row=await db.SmtpEmailConfigurations.AsNoTracking().SingleOrDefaultAsync(ct);
        if(row!=null)return Map(row);
        var value=fallback.Value;return new(!string.IsNullOrWhiteSpace(value.Host),value.Host,value.Port,value.Security,value.UserName,!string.IsNullOrEmpty(value.Password),value.FromAddress,value.FromName,value.ApplicationUrl,"0","Server configuration",null);
    }
    public async Task<EmailSettingsResponse> SaveAsync(EmailSettingsRequest request,long version,CancellationToken ct){
        RequireAdmin();
        if(request.Security is not ("StartTls" or "SslOnConnect"))throw new BusinessException(400,"invalid_tls","Choose STARTTLS or SSL/TLS.");
        if(!Uri.TryCreate(request.ApplicationUrl,UriKind.Absolute,out var url)||url.Scheme is not ("http" or "https")||!string.IsNullOrEmpty(url.UserInfo))throw new BusinessException(400,"invalid_url","Enter the public application URL using http or https.");
        if(!MailboxAddress.TryParse(request.FromAddress,out var mailbox)||mailbox.Address!=request.FromAddress.Trim())throw new BusinessException(400,"invalid_sender","Enter a single sender email address.");
        if(request.Host.Any(char.IsWhiteSpace)||request.Host.Contains('/')||request.Host.Contains(':'))throw new BusinessException(400,"invalid_host","Enter a mail server hostname without a protocol or port.");
        if(request.ClearPassword&&!string.IsNullOrEmpty(request.Password))throw new BusinessException(400,"invalid_password","Choose either a replacement password or remove the saved password.");
        var row=await db.SmtpEmailConfigurations.SingleOrDefaultAsync(ct);
        if((row?.Version??0)!=version)throw new BusinessException(412,"stale_version","Email settings changed. Reload before saving.");
        if(row==null){row=new();db.SmtpEmailConfigurations.Add(row);if(!request.ClearPassword&&!string.IsNullOrEmpty(fallback.Value.Password))row.ProtectedPassword=protector.Protect(fallback.Value.Password);}
        else row.Version++;
        row.Enabled=request.Enabled;row.Host=request.Host.Trim();row.Port=request.Port;row.Security=request.Security;row.UserName=request.UserName.Trim();
        row.FromAddress=request.FromAddress.Trim();row.FromName=request.FromName.Trim();row.ApplicationUrl=url.AbsoluteUri;row.UpdatedOn=DateTimeOffset.UtcNow;row.UpdatedBy=actor.Subject;
        if(request.ClearPassword)row.ProtectedPassword=null;else if(!string.IsNullOrEmpty(request.Password))row.ProtectedPassword=protector.Protect(request.Password);
        await db.SaveChangesAsync(ct);return Map(row);
    }
    public async Task<SmtpOptions?> ResolveAsync(CancellationToken ct){
        var row=await db.SmtpEmailConfigurations.AsNoTracking().SingleOrDefaultAsync(ct);
        if(row==null)return fallback.Value;
        if(!row.Enabled)return null;
        return new(){Host=row.Host,Port=row.Port,Security=row.Security,UserName=row.UserName,Password=row.ProtectedPassword==null?"":protector.Unprotect(row.ProtectedPassword),FromAddress=row.FromAddress,FromName=row.FromName,ApplicationUrl=row.ApplicationUrl};
    }
    private static EmailSettingsResponse Map(SmtpEmailConfiguration row)=>new(row.Enabled,row.Host,row.Port,row.Security,row.UserName,row.ProtectedPassword!=null,row.FromAddress,row.FromName,row.ApplicationUrl,row.Version.ToString(),"Database",row.UpdatedOn);
}
