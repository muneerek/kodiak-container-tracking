using Kodiak.ContainerTracking.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Kodiak.ContainerTracking.DataAccess.Persistence.Configurations;
public sealed class NotificationConfiguration:IEntityTypeConfiguration<ApplicationNotification>
{
    public void Configure(EntityTypeBuilder<ApplicationNotification> b){
        b.ToTable("applicationNotification");b.HasKey(x=>x.Id);
        b.Property(x=>x.EventKey).HasMaxLength(120).IsRequired();b.Property(x=>x.Kind).HasMaxLength(40).IsRequired();
        b.Property(x=>x.Title).HasMaxLength(180).IsRequired();b.Property(x=>x.Message).HasMaxLength(1600).IsRequired();b.Property(x=>x.ContainerCode).HasMaxLength(50).IsRequired();
        b.HasIndex(x=>new{x.RecipientUserId,x.EventKey}).IsUnique();
        b.HasIndex(x=>new{x.RecipientUserId,x.Id});b.HasIndex(x=>new{x.RecipientUserId,x.ReadOn});
        b.HasOne(x=>x.Recipient).WithMany().HasForeignKey(x=>x.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x=>x.Container).WithMany().HasForeignKey(x=>x.ContainerId).OnDelete(DeleteBehavior.Restrict);
    }
}
