using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreApi.Data.Configurations;

public sealed class SlaPolicyConfiguration : IEntityTypeConfiguration<SlaPolicy>
{
    public void Configure(EntityTypeBuilder<SlaPolicy> builder)
    {
        builder.HasKey(policy => policy.KlantID);
        builder.Property(policy => policy.TimeZoneId).HasMaxLength(100).IsRequired();
        builder.Property(policy => policy.BusinessDayStart).HasColumnType("time");
        builder.Property(policy => policy.BusinessDayEnd).HasColumnType("time");

        builder.HasOne(policy => policy.Klant).WithOne(klant => klant.SlaPolicy)
            .HasForeignKey<SlaPolicy>(policy => policy.KlantID)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
