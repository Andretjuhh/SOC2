using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreApi.Data.Configurations;

public sealed class GebruikerKlantConfiguration : IEntityTypeConfiguration<GebruikerKlant>
{
    public void Configure(EntityTypeBuilder<GebruikerKlant> builder)
    {
        builder.ToTable("GebruikerKlanten");
        builder.HasKey(koppeling => new { koppeling.GebruikerID, koppeling.KlantID });

        builder.HasOne(koppeling => koppeling.Gebruiker).WithMany(gebruiker => gebruiker.KlantKoppelingen)
            .HasForeignKey(koppeling => koppeling.GebruikerID).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(koppeling => koppeling.Klant).WithMany(klant => klant.GebruikerKoppelingen)
            .HasForeignKey(koppeling => koppeling.KlantID).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(koppeling => koppeling.KlantID);
    }
}
