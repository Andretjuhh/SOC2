using CoreApi.Data;
using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Klantscheiding;

// US-05 (#113/#114/#127): één centrale plek die bepaalt van welke klanten een gebruiker gegevens mag zien.
// Beheerder: alle klanten. Anders: de actieve klanten uit de koppeltabel plus de primaire klant.
// Elke handler filtert met BinnenScope(...) in plaats van zelf op KlantID te vergelijken.
public sealed class KlantScope
{
    private KlantScope(bool alles, List<Guid> ids)
    {
        Alles = alles;
        Ids = ids;
    }

    public bool Alles { get; }
    public List<Guid> Ids { get; }

    public bool Mag(Guid klantId) => Alles || Ids.Contains(klantId);

    // Werkt op een gebruiker die is opgehaald via TicketToegang/AlertToegang.HaalGebruikerOp
    // (die laden Klant en KlantKoppelingen.Klant mee).
    public static KlantScope Van(Gebruiker gebruiker)
    {
        if (RechtenMatrix.IsBeheerder(gebruiker))
            return new KlantScope(true, []);

        var ids = gebruiker.KlantKoppelingen
            .Where(koppeling => koppeling.Klant is { isActief: true })
            .Select(koppeling => koppeling.KlantID)
            .ToList();
        if (gebruiker.Klant is { isActief: true } && !ids.Contains(gebruiker.Klant.KlantID))
            ids.Add(gebruiker.Klant.KlantID);

        return new KlantScope(false, ids);
    }

    // Bestaande gebruikers hebben alleen Gebruiker.KlantID. Bij het opstarten zetten we die
    // primaire klant ook in de koppeltabel, zodat de koppeltabel compleet is.
    public static async Task<int> SynchroniseerPrimaireKlantenAsync(SOC2DBContext db, CancellationToken ct = default)
    {
        var ontbrekend = await db.Gebruikers
            .Where(gebruiker => gebruiker.KlantID != null
                && !db.GebruikerKlanten.Any(k => k.GebruikerID == gebruiker.Id && k.KlantID == gebruiker.KlantID))
            .Select(gebruiker => new { gebruiker.Id, KlantID = gebruiker.KlantID!.Value })
            .ToListAsync(ct);

        foreach (var regel in ontbrekend)
            db.GebruikerKlanten.Add(new GebruikerKlant { GebruikerID = regel.Id, KlantID = regel.KlantID });

        if (ontbrekend.Count > 0)
            await db.SaveChangesAsync(ct);
        return ontbrekend.Count;
    }
}

public static class KlantScopeQueries
{
    public static IQueryable<Ticket> BinnenScope(this IQueryable<Ticket> query, KlantScope scope)
    {
        var alles = scope.Alles;
        var ids = scope.Ids;
        return query.Where(x => alles || ids.Contains(x.KlantID));
    }

    public static IQueryable<Alert> BinnenScope(this IQueryable<Alert> query, KlantScope scope)
    {
        var alles = scope.Alles;
        var ids = scope.Ids;
        return query.Where(x => alles || ids.Contains(x.KlantID));
    }

    public static IQueryable<Case> BinnenScope(this IQueryable<Case> query, KlantScope scope)
    {
        var alles = scope.Alles;
        var ids = scope.Ids;
        return query.Where(x => alles || ids.Contains(x.KlantID));
    }

    public static IQueryable<Domain.Klant> BinnenScope(this IQueryable<Domain.Klant> query, KlantScope scope)
    {
        var alles = scope.Alles;
        var ids = scope.Ids;
        return query.Where(x => alles || ids.Contains(x.KlantID));
    }
}
