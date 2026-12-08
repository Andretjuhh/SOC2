using CoreApi.Data;
using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Klantscheiding;

// US-05 (#115): legt vast wanneer iemand gegevens van een klant buiten zijn eigen scope probeert te gebruiken.
// De gebruiker krijgt gewoon 404 (of 403 bij een klantkeuze); alleen de log weet dat het record bestaat.
public static class Beveiligingslog
{
    public const string Ticket = "Ticket";
    public const string Alert = "Alert";
    public const string Case = "Case";
    public const string Klant = "Klant";

    // Aanroepen nadat een gefilterde zoekopdracht niets vond. Bestaat het record wel, maar bij een andere
    // klant, dan schrijven we een beveiligingsgebeurtenis. Bestaat het helemaal niet, dan gebeurt er niets.
    public static async Task RecordBuitenScopeAsync(SOC2DBContext db, Gebruiker gebruiker, string soort, int id,
        string actie, CancellationToken ct)
    {
        try
        {
            Guid? klantId = soort switch
            {
                Ticket => await db.Tickets.AsNoTracking().Where(x => x.TicketID == id).Select(x => (Guid?)x.KlantID).SingleOrDefaultAsync(ct),
                Alert => await db.Alerts.AsNoTracking().Where(x => x.AlertID == id).Select(x => (Guid?)x.KlantID).SingleOrDefaultAsync(ct),
                Case => await db.Cases.AsNoTracking().Where(x => x.CaseID == id).Select(x => (Guid?)x.KlantID).SingleOrDefaultAsync(ct),
                _ => null
            };
            if (klantId is null || KlantScope.Van(gebruiker).Mag(klantId.Value))
                return;

            await SchrijfAsync(db, gebruiker, soort, id.ToString(), klantId, actie, ct);
        }
        catch (Exception)
        {
            // Loggen mag het antwoord aan de gebruiker nooit laten mislukken
        }
    }

    // Aanroepen als iemand expliciet een klant kiest (filter of aanmaken) die buiten zijn scope valt.
    public static async Task KlantBuitenScopeAsync(SOC2DBContext db, Gebruiker gebruiker, Guid klantId,
        string actie, CancellationToken ct)
    {
        try
        {
            await SchrijfAsync(db, gebruiker, Klant, klantId.ToString(), klantId, actie, ct);
        }
        catch (Exception)
        {
        }
    }

    private static async Task SchrijfAsync(SOC2DBContext db, Gebruiker gebruiker, string soort, string recordId,
        Guid? klantId, string actie, CancellationToken ct)
    {
        db.Beveiligingsgebeurtenissen.Add(new Beveiligingsgebeurtenis
        {
            GebruikerID = gebruiker.Id,
            Actie = actie,
            Soort = soort,
            RecordID = recordId,
            KlantID = klantId
        });
        await db.SaveChangesAsync(ct);
    }
}
