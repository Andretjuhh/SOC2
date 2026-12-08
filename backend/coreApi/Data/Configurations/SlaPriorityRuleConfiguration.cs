using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreApi.Data.Configurations;

public sealed class SlaPriorityRuleConfiguration : IEntityTypeConfiguration<SlaPriorityRule>
{
    public void Configure(EntityTypeBuilder<SlaPriorityRule> builder)
    {
        builder.HasKey(rule => new { rule.KlantID, rule.Priority });
        builder.Property(rule => rule.Priority).HasConversion<int>();
        builder.Property(rule => rule.ResponseTargetUnit).HasConversion<int>();
        builder.Property(rule => rule.ResolutionTargetUnit).HasConversion<int>();

        builder.HasOne(rule => rule.Policy).WithMany(policy => policy.Rules)
            .HasForeignKey(rule => rule.KlantID)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
