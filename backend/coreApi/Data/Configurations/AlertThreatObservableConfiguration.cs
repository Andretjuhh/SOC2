using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreApi.Data.Configurations;

public sealed class AlertThreatObservableConfiguration : IEntityTypeConfiguration<AlertThreatObservable>
{
    public void Configure(EntityTypeBuilder<AlertThreatObservable> builder)
    {
        builder.HasKey(observable => observable.Id);
        builder.Property(observable => observable.Kind).HasMaxLength(20).IsRequired();
        builder.Property(observable => observable.Value).HasMaxLength(256).IsRequired();
        builder.Property(observable => observable.Status).HasMaxLength(20).IsRequired();
        builder.Property(observable => observable.Provider).HasMaxLength(50);
        builder.Property(observable => observable.SourceUrl).HasMaxLength(500);
        builder.Property(observable => observable.ActorAliasesJson).IsRequired();
        builder.HasIndex(observable => new { observable.AlertId, observable.Kind, observable.Value }).IsUnique();
        builder.HasOne(observable => observable.Alert)
            .WithMany(alert => alert.ThreatObservables)
            .HasForeignKey(observable => observable.AlertId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
