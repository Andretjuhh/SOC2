using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Tickets;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Gebruikers.Beheer;

// US-05: KlantIds = alle klanten waar de gebruiker toegang toe krijgt. KlantId is de primaire klant
// (standaard bij aanmaken van tickets/alerts). Wordt KlantIds weggelaten, dan geldt alleen KlantId.
public sealed record RolToekennenRequest(Guid RolId, Guid? KlantId, Guid[]? KlantIds = null);

public sealed record GebruikerBewerkenRequest(string Naam, string Gebruikersnaam, string Email,
    bool IsActief, Guid? KlantId, string Rol, string ConcurrencyStamp, Guid[]? KlantIds = null);

public static class GebruikersBeheerEndpoints
{
    public static void MapGebruikersBeheerEndpoints(this IEndpointRouteBuilder app)
    {
        var groep = app.MapGroup("/api").WithTags("Gebruikersbeheer").RequireAuthorization();
        groep.MapGet("/gebruikers", ListGebruikers);
        groep.MapGet("/rollen", ListRollen);
        groep.MapGet("/klanten", ListKlanten);
        groep.MapPut("/gebruikers/{id:guid}", BewerkGebruiker);
        groep.MapPut("/gebruikers/{id:guid}/rol", KenRolToe);
    }

    private static async Task<bool> IsBeheerder(ClaimsPrincipal principal, SOC2DBContext db, CancellationToken ct)
    {
        var gebruiker = await TicketToegang.HaalGebruikerOp(principal, db, ct);
        return gebruiker is not null && RechtenMatrix.IsBeheerder(gebruiker);
    }

    private static async Task<IResult> ListGebruikers(ClaimsPrincipal principal, SOC2DBContext db, CancellationToken ct)
    {
        if (!await IsBeheerder(principal, db, ct)) return Results.Forbid();
        return Results.Ok(await db.Gebruikers.AsNoTracking().OrderBy(gebruiker => gebruiker.UserName)
            .Select(gebruiker => new
            {
                gebruiker.Id, gebruiker.Naam, Gebruikersnaam = gebruiker.UserName,
                gebruiker.Email, gebruiker.ConcurrencyStamp,
                RolId = gebruiker.RolID, Rol = gebruiker.Rol.Naam, KlantId = gebruiker.KlantID, gebruiker.IsActief,
                KlantIds = gebruiker.KlantKoppelingen.Select(koppeling => koppeling.KlantID).ToList()
            }).ToListAsync(ct));
    }

    private static async Task<IResult> ListRollen(ClaimsPrincipal principal, SOC2DBContext db, CancellationToken ct)
    {
        if (!await IsBeheerder(principal, db, ct)) return Results.Forbid();
        string[] standaardrollen = [RechtenMatrix.GeenToegang, RechtenMatrix.Klant, RechtenMatrix.Analist, RechtenMatrix.Beheerder];
        return Results.Ok(await db.Rollen.AsNoTracking().Where(rol => standaardrollen.Contains(rol.Naam))
            .OrderBy(rol => rol.Naam).Select(rol => new
            {
                Id = rol.RolID, rol.Naam, rol.Beschrijving,
                Rechten = rol.Rechten.Select(recht => recht.Naam).OrderBy(naam => naam).ToList()
            }).ToListAsync(ct));
    }

    private static async Task<IResult> ListKlanten(ClaimsPrincipal principal, SOC2DBContext db, CancellationToken ct)
    {
        if (!await IsBeheerder(principal, db, ct)) return Results.Forbid();
        return Results.Ok(await db.Klanten.AsNoTracking().Where(klant => klant.isActief)
            .OrderBy(klant => klant.naam).Select(klant => new { Id = klant.KlantID, Naam = klant.naam }).ToListAsync(ct));
    }

    // US-05: bepaalt de klantkoppelingen uit het verzoek en controleert ze.
    // Klantgebruikers horen bij precies één klant, analisten bij minstens één.
    // Stuurt de client geen KlantIds mee (bijv. het rollenoverzicht), dan blijven de extra klanten
    // van een analist of beheerder staan en verandert alleen de primaire klant.
    private static async Task<(string? Fout, Guid? Primair, List<Guid> Klanten)> BepaalKlanten(
        Gebruiker gebruiker, Guid? klantId, Guid[]? klantIds, string rolNaam, SOC2DBContext db, CancellationToken ct)
    {
        List<Guid> klanten;
        if (klantIds is not null)
            klanten = klantIds.Distinct().ToList();
        else if (rolNaam is RechtenMatrix.Analist or RechtenMatrix.Beheerder)
            klanten = await db.GebruikerKlanten.Where(koppeling => koppeling.GebruikerID == gebruiker.Id
                    && koppeling.KlantID != gebruiker.KlantID && koppeling.Klant.isActief)
                .Select(koppeling => koppeling.KlantID).ToListAsync(ct);
        else
            klanten = [];
        if (klantIds is null && klantId is null && klanten.Count > 0)
            klanten.Clear();
        if (klantId is Guid primair && !klanten.Contains(primair))
            klanten.Insert(0, primair);

        var actief = await db.Klanten.Where(klant => klanten.Contains(klant.KlantID) && klant.isActief)
            .Select(klant => klant.KlantID).ToListAsync(ct);
        if (actief.Count != klanten.Count)
            return ("Kies alleen actieve klanten.", null, klanten);
        if (rolNaam is RechtenMatrix.Klant or RechtenMatrix.Analist && klanten.Count == 0)
            return ("Deze rol moet aan een klant gekoppeld zijn.", null, klanten);
        if (rolNaam == RechtenMatrix.Klant && klanten.Count > 1)
            return ("Een klantgebruiker hoort bij precies één klant.", null, klanten);

        return (null, klantId ?? (klanten.Count > 0 ? klanten[0] : null), klanten);
    }

    private static async Task ZetKlantKoppelingen(Gebruiker gebruiker, List<Guid> klanten, SOC2DBContext db, CancellationToken ct)
    {
        var huidig = await db.GebruikerKlanten.Where(koppeling => koppeling.GebruikerID == gebruiker.Id).ToListAsync(ct);
        db.GebruikerKlanten.RemoveRange(huidig.Where(koppeling => !klanten.Contains(koppeling.KlantID)));
        foreach (var klantId in klanten.Where(id => huidig.All(koppeling => koppeling.KlantID != id)))
            db.GebruikerKlanten.Add(new GebruikerKlant { GebruikerID = gebruiker.Id, KlantID = klantId });
    }

    private static IResult Ongeldig(string veld, string melding) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [veld] = [melding] });

    private static async Task<IResult> BewerkGebruiker(Guid id, GebruikerBewerkenRequest request,
        ClaimsPrincipal principal, SOC2DBContext db, UserManager<Gebruiker> users, CancellationToken ct)
    {
        var aanroeper = await TicketToegang.HaalGebruikerOp(principal, db, ct);
        if (aanroeper is null || !RechtenMatrix.IsBeheerder(aanroeper)) return Results.Forbid();

        var gebruiker = await db.Gebruikers.SingleOrDefaultAsync(gebruiker => gebruiker.Id == id, ct);
        if (gebruiker is null) return Results.NotFound();

        var naam = request.Naam?.Trim() ?? string.Empty;
        var gebruikersnaam = request.Gebruikersnaam?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        if (naam.Length < 2) return Ongeldig("naam", "Vul een naam in van minimaal 2 tekens.");
        if (gebruikersnaam.Length < 4) return Ongeldig("gebruikersnaam", "De gebruikersnaam moet minimaal 4 tekens hebben.");
        if (!System.Net.Mail.MailAddress.TryCreate(email, out _)) return Ongeldig("email", "Vul een geldig e-mailadres in.");

        string[] standaardrollen = [RechtenMatrix.GeenToegang, RechtenMatrix.Klant, RechtenMatrix.Analist, RechtenMatrix.Beheerder];
        if (!standaardrollen.Contains(request.Rol)) return Ongeldig("rol", "Kies een standaardrol.");
        var rol = await db.Rollen.SingleOrDefaultAsync(rol => rol.Naam == request.Rol, ct);
        if (rol is null) return Ongeldig("rol", "Deze rol bestaat nog niet in de database.");

        var (klantFout, primaireKlant, klanten) = await BepaalKlanten(gebruiker, request.KlantId, request.KlantIds, rol.Naam, db, ct);
        if (klantFout is not null) return Ongeldig("klantIds", klantFout);

        if (AccountSeeder.IsTestAccount(gebruiker) &&
            (gebruiker.RolID != rol.RolID || gebruiker.KlantID != primaireKlant || gebruiker.UserName != gebruikersnaam))
            return Results.Conflict(new { melding = "De drie standaardtestaccounts kunnen niet worden aangepast." });

        if (gebruiker.Id == aanroeper.Id && (!request.IsActief || rol.Naam != RechtenMatrix.Beheerder))
            return Results.Conflict(new { melding = "Je kan de rol van je eigen account niet wijzigen." });

        if (gebruiker.ConcurrencyStamp != request.ConcurrencyStamp)
            return Results.Conflict(new { melding = "De gebruiker is gewijzigd. Ververs het overzicht." });

        gebruiker.Naam = naam;
        gebruiker.UserName = gebruikersnaam;
        gebruiker.Email = email;
        gebruiker.IsActief = request.IsActief;
        gebruiker.KlantID = primaireKlant;
        await ZetKlantKoppelingen(gebruiker, klanten, db, ct);
        gebruiker.Rol = rol;
        gebruiker.RolID = rol.RolID;
        await users.UpdateNormalizedUserNameAsync(gebruiker);
        await users.UpdateNormalizedEmailAsync(gebruiker);

        IdentityResult resultaat;
        try { resultaat = await users.UpdateAsync(gebruiker); }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { melding = "Opslaan is niet gelukt. Controleer of de gebruikersnaam en het e-mailadres uniek zijn." });
        }
        if (resultaat.Succeeded) return Results.Ok(new { gebruiker.ConcurrencyStamp });

        if (resultaat.Errors.Any(fout => fout.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            return Results.Conflict(new { melding = "De gebruiker is intussen gewijzigd. Ververs het overzicht." });
        if (resultaat.Errors.Any(fout => fout.Code is nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.DuplicateEmail)))
            return Results.Conflict(new { melding = "Deze gebruikersnaam of dit e-mailadres is al in gebruik." });
        return Results.ValidationProblem(resultaat.Errors.GroupBy(fout => fout.Code)
            .ToDictionary(groep => groep.Key, groep => groep.Select(fout => fout.Description).ToArray()));
    }

    private static async Task<IResult> KenRolToe(Guid id, RolToekennenRequest request,
        ClaimsPrincipal principal, SOC2DBContext db, CancellationToken ct)
    {
        if (!await IsBeheerder(principal, db, ct)) return Results.Forbid();
        var gebruiker = await db.Gebruikers.SingleOrDefaultAsync(gebruiker => gebruiker.Id == id, ct);
        if (gebruiker is null) return Results.NotFound();
        var rol = await db.Rollen.FindAsync([request.RolId], ct);
        if (rol is null || rol.Naam is not (RechtenMatrix.GeenToegang or RechtenMatrix.Klant or RechtenMatrix.Analist or RechtenMatrix.Beheerder))
            return Results.BadRequest(new { melding = "Kies een standaardrol." });

        var (klantFout, primaireKlant, klanten) = await BepaalKlanten(gebruiker, request.KlantId, request.KlantIds, rol.Naam, db, ct);

        if (AccountSeeder.IsTestAccount(gebruiker) &&
            (gebruiker.RolID != rol.RolID || gebruiker.KlantID != primaireKlant))
            return Results.Conflict(new { melding = "De drie standaardtestaccounts behouden hun vaste rol en testklant. Gebruik een ander account voor rolwijzigingen." });

        if (klantFout is not null)
            return Results.BadRequest(new { melding = klantFout });

        gebruiker.Rol = rol;
        gebruiker.RolID = rol.RolID;
        gebruiker.KlantID = primaireKlant;
        await ZetKlantKoppelingen(gebruiker, klanten, db, ct);
        gebruiker.ConcurrencyStamp = Guid.NewGuid().ToString();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Results.Conflict(new { melding = "De gebruiker is intussen gewijzigd. Ververs het overzicht." }); }
        return Results.NoContent();
    }
}
