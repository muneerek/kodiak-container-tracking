namespace Kodiak.ContainerTracking.DataAccess.Entities;

public sealed class SmtpEmailConfiguration
{
    public int Id { get; set; } = 1;
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string Security { get; set; } = "StartTls";
    public string UserName { get; set; } = "";
    public string? ProtectedPassword { get; set; }
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Kodiak";
    public string ApplicationUrl { get; set; } = "";
    public long Version { get; set; } = 1;
    public DateTimeOffset UpdatedOn { get; set; }
    public string UpdatedBy { get; set; } = "";
}

// One current welcome email per account, including employees. The legacy consignee table name
// is retained for compatibility. Credentials are encrypted, never returned by the API.
public sealed class ConsigneeLoginEmail
{
    public int AppUserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public long AccountVersion { get; set; }
    public string Status { get; set; } = "Pending";
    public string Message { get; set; } = "Email is pending.";
    public string? ProtectedPassword { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedOn { get; set; }
    public DateTimeOffset? LastAttemptOn { get; set; }
    public DateTimeOffset? SentOn { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public long Version { get; set; } = 1;
}
