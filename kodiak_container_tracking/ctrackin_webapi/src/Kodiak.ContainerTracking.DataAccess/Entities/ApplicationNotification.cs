namespace Kodiak.ContainerTracking.DataAccess.Entities;

public sealed class ApplicationNotification
{
    public long Id { get; set; }
    public int RecipientUserId { get; set; }
    public ApplicationUser Recipient { get; set; } = null!;
    public int ContainerId { get; set; }
    public ContainerRegistration Container { get; set; } = null!;
    public string EventKey { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string ContainerCode { get; set; } = "";
    public DateTimeOffset CreatedOn { get; set; }
    public DateTimeOffset? ReadOn { get; set; }
}
