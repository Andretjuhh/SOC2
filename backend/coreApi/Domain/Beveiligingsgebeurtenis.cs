namespace CoreApi.Domain;

// US-05 (#115): logregel als iemand probeert gegevens van een andere klant te openen of te wijzigen.
// Wie, wat, wanneer en welk record. Regels worden alleen toegevoegd, nooit gewijzigd of verwijderd.
public class Beveiligingsgebeurtenis
{
    public int BeveiligingsgebeurtenisID { get; set; }

    public DateTime Tijdstip { get; set; } = DateTime.UtcNow;

    // Wie het probeerde (geen foreign key: de log moet blijven bestaan, ook als de gebruiker weg is)
    public Guid GebruikerID { get; set; }

    // Wat er werd geprobeerd, bijv. "Lezen", "Wijzigen", "Claimen", "Aanmaken"
    public string Actie { get; set; } = string.Empty;

    // Om welk soort record het ging: Ticket, Alert, Case of Klant
    public string Soort { get; set; } = string.Empty;

    // Het ID van het record (ticket-/alert-/case-nummer of klant-ID)
    public string RecordID { get; set; } = string.Empty;

    // De klant waar het record bij hoort
    public Guid? KlantID { get; set; }
}
