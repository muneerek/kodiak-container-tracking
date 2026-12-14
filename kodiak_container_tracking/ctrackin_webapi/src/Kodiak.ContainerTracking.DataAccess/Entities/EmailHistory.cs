namespace Kodiak.ContainerTracking.DataAccess.Entities;

// Metadata only. Never store passwords or message bodies in delivery history.
public sealed class EmailHistory
{
    public long Id { get; set; }
    public int AppUserId { get; set; }
    public long AccountVersion { get; set; }
    public int PartyId { get; set; }
    public PartyType PartyType { get; set; }
    public string Recipient { get; set; } = "";
    public string RecipientName { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Status { get; set; } = "Sending";
    public string Message { get; set; } = "Delivery is in progress.";
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedOn { get; set; }
}
