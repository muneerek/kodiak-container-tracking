using Kodiak.ContainerTracking.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Kodiak.ContainerTracking.DataAccess.Persistence.Configurations;
public sealed class SmtpEmailConfigurationMapping : IEntityTypeConfiguration<SmtpEmailConfiguration>
{
    public void Configure(EntityTypeBuilder<SmtpEmailConfiguration> b) {
        b.ToTable("smtpEmailConfiguration",t=>t.HasCheckConstraint("ck_smtp_singleton","\"id\" = 1"));b.HasKey(x=>x.Id);b.Property(x=>x.Id).ValueGeneratedNever();
        b.Property(x=>x.Host).HasMaxLength(253);b.Property(x=>x.Security).HasMaxLength(20);b.Property(x=>x.UserName).HasMaxLength(256);
        b.Property(x=>x.FromAddress).HasMaxLength(254);b.Property(x=>x.FromName).HasMaxLength(200);b.Property(x=>x.ApplicationUrl).HasMaxLength(2000);b.Property(x=>x.UpdatedBy).HasMaxLength(256);
        b.Property(x=>x.Version).IsConcurrencyToken();
    }
}
public sealed class ConsigneeLoginEmailMapping : IEntityTypeConfiguration<ConsigneeLoginEmail>
{
    public void Configure(EntityTypeBuilder<ConsigneeLoginEmail> b) {
        b.ToTable("consigneeLoginEmail");b.HasKey(x=>x.AppUserId);b.Property(x=>x.AppUserId).ValueGeneratedNever();
        b.HasOne(x=>x.User).WithOne().HasForeignKey<ConsigneeLoginEmail>(x=>x.AppUserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x=>x.Status).HasMaxLength(20);b.Property(x=>x.Message).HasMaxLength(1000);b.Property(x=>x.Version).IsConcurrencyToken();
    }
}
