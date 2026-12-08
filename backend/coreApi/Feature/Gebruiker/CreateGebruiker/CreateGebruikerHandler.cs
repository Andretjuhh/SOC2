using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Mail;
using CoreApi.Features.Tickets;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Gebruikers.CreateGebruiker;

public static class CreateGebruikerHandler
{
    public static async Task<IResult> Handle(CreateGebruikerRequest request,
        SOC2DBContext db, UserManager<Gebruiker> users, IMailService mail,
        CancellationToken ct, ClaimsPrincipal? principal = null)
    {
        var fout = request.Valideer();
        if (fout is not null)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["gebruiker"] = [fout] });

        var bestaandeGebruiker = await users.FindByNameAsync(request.Gebruikersnaam.Trim());
        if (bestaandeGebruiker is not null)
            return Results.Conflict(new { melding = "Deze gebruikersnaam bestaat al." });
        if (request.KlantId.HasValue && !await db.Klanten.AnyAsync(x => x.KlantID == request.KlantId, ct))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["klantId"] = ["Klant bestaat niet."] });

        var rolNaam = string.IsNullOrWhiteSpace(request.Rol) ? RechtenMatrix.GeenToegang : request.Rol.Trim();
        if (!RechtenMatrix.Standaardrollen.Contains(rolNaam))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["rol"] = ["Kies een standaardrol."] });

        if (rolNaam != RechtenMatrix.GeenToegang)
        {
            var aanroeper = principal is null ? null : await TicketToegang.HaalGebruikerOp(principal, db, ct);
            if (aanroeper is null || !RechtenMatrix.IsBeheerder(aanroeper))
                return Results.Forbid();
            if (rolNaam is RechtenMatrix.Klant or RechtenMatrix.Analist && request.KlantId is null)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["klantId"] = ["Deze rol moet aan een klant gekoppeld zijn."] });
        }

        var rol = await db.Rollen.SingleOrDefaultAsync(rol => rol.Naam == rolNaam, ct);
        if (rol is null && rolNaam != RechtenMatrix.GeenToegang)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["rol"] = ["Deze rol bestaat nog niet in de database."] });
        if (rol is null) rol = new Rol { Naam = RechtenMatrix.GeenToegang };

        var gebruiker = new Gebruiker
        {
            Naam = request.Naam.Trim(),
            UserName = request.Gebruikersnaam.Trim(),
            Email = request.Email.Trim(),
            IsActief = request.IsActief,
            KlantID = request.KlantId,
            // US-05: de primaire klant staat ook in de koppeltabel
            KlantKoppelingen = request.KlantId is Guid klantId
                ? new List<GebruikerKlant> { new() { KlantID = klantId } }
                : new List<GebruikerKlant>(),
            Rol = rol,
            RolID = rol.RolID
        };
        try
        {
            var result = await users.CreateAsync(gebruiker, request.Wachtwoord);
            if (result.Errors.Any(x => x.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
                return Results.Conflict(new { melding = "Dit e-mailadres is al in gebruik." });
            if (!result.Succeeded)
                return Results.ValidationProblem(result.Errors.GroupBy(x => x.Code)
                    .ToDictionary(x => x.Key, x => x.Select(e => e.Description).ToArray()));
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Results.Conflict(new { melding = "Gebruikersnaam, e-mailadres, rol of recht bestaat inmiddels al. Probeer opnieuw." });
        }

        var mailVerstuurd = await VerstuurWelkomstMail(gebruiker, request.Wachtwoord, users, mail);

        var response = new CreateGebruikerResponse(gebruiker.Id, gebruiker.Naam,
            gebruiker.UserName!, gebruiker.RolID, gebruiker.KlantID, gebruiker.IsActief, mailVerstuurd);
        return Results.Created((string?)null, response);
    }

    private static async Task<bool> VerstuurWelkomstMail(Gebruiker gebruiker, string wachtwoord,
        UserManager<Gebruiker> users, IMailService mail)
    {
        if (!(await users.ResetAuthenticatorKeyAsync(gebruiker)).Succeeded) return false;
        var sleutel = await users.GetAuthenticatorKeyAsync(gebruiker);
        if (string.IsNullOrEmpty(sleutel)) return false;
        if (!(await users.SetTwoFactorEnabledAsync(gebruiker, true)).Succeeded) return false;

        return await mail.VerstuurAsync(gebruiker.Email!, WelkomstMail.Onderwerp,
            WelkomstMail.Maak(gebruiker.Naam, gebruiker.UserName!, wachtwoord, sleutel),
            CancellationToken.None);
    }
}
