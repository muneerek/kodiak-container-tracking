using Kodiak.ContainerTracking.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Kodiak.ContainerTracking.DataAccess.Persistence.Configurations;
public sealed class EmailHistoryConfiguration : IEntityTypeConfiguration<EmailHistory>
{
    public void Configure(EntityTypeBuilder<EmailHistory> b)
    {
        b.ToTable("emailHistory");
        b.HasKey(x => x.Id);
        b.Property(x => x.Recipient).HasMaxLength(254);
        b.Property(x => x.RecipientName).HasMaxLength(500);
        b.Property(x => x.Subject).HasMaxLength(500);
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.Message).HasMaxLength(1000);
        b.HasIndex(x => x.CreatedOn);
        b.HasIndex(x => new { x.AppUserId, x.AccountVersion });
    }
}
