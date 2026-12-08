using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreApi.Data.Configurations;

public sealed class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> builder)
    {
        builder.HasKey(alert => alert.AlertID);
        builder.Property(alert => alert.Event).HasMaxLength(200).IsRequired();
        builder.Property(alert => alert.Severity).HasMaxLength(20).IsRequired();
        builder.Property(alert => alert.AffectedAsset).HasMaxLength(200).IsRequired();
        builder.Property(alert => alert.SourceIp).HasMaxLength(45);
        builder.Property(alert => alert.ThreatProvider).HasMaxLength(50);
        builder.Property(alert => alert.ThreatScore).IsRequired();
        builder.Property(alert => alert.ClosedTime).IsRequired(false);

        builder.HasOne(alert => alert.Klant).WithMany(klant => klant.Alerts)
            .HasForeignKey(alert => alert.KlantID).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(alert => alert.AssignedUser).WithMany(user => user.AssignedAlerts)
            .HasForeignKey(alert => alert.AssignedUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
