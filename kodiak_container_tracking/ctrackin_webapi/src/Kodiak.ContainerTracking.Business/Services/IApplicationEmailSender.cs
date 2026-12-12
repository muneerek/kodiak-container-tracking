using Kodiak.ContainerTracking.Business.Contracts;
namespace Kodiak.ContainerTracking.Business.Services;

public sealed record ApplicationEmail(string Recipient,string Subject,string TextBody,string? HtmlBody=null);

// Shared by login emails, tracking notifications and other application features.
// Each feature owns its template, authorization, delivery history and retry policy.
public interface IApplicationEmailSender
{
    Task<EmailDelivery> SendAsync(ApplicationEmail email,CancellationToken ct);
}
