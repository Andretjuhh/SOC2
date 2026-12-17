using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreApi.Data.Configurations;

public sealed class BeveiligingsgebeurtenisConfiguration : IEntityTypeConfiguration<Beveiligingsgebeurtenis>
{
    public void Configure(EntityTypeBuilder<Beveiligingsgebeurtenis> builder)
    {
        builder.ToTable("Beveiligingsgebeurtenissen");
        builder.HasKey(item => item.BeveiligingsgebeurtenisID);
        builder.Property(item => item.Actie).HasMaxLength(50).IsRequired();
        builder.Property(item => item.Soort).HasMaxLength(30).IsRequired();
        builder.Property(item => item.RecordID).HasMaxLength(100).IsRequired();
        builder.HasIndex(item => item.Tijdstip);
        builder.HasIndex(item => item.GebruikerID);
    }
}
