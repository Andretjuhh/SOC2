namespace CoreApi.Domain;

// US-05 (#111): koppeltabel tussen gebruiker en klant. Een analist kan voor meerdere klanten werken,
// een klantgebruiker hoort bij precies één klant. Gebruiker.KlantID blijft de primaire klant
// (standaard bij het aanmaken van tickets en alerts).
public class GebruikerKlant
{
    public Guid GebruikerID { get; set; }
    public Gebruiker Gebruiker { get; set; } = null!;

    public Guid KlantID { get; set; }
    public Klant Klant { get; set; } = null!;

    public DateTime ToegekendOp { get; set; } = DateTime.UtcNow;
}
