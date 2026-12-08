using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Klantscheiding;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Tickets.UpdateTicket;

public static class UpdateTicketHandler
{
    public static async Task<IResult> Handle(int id, UpdateTicketRequest request, ClaimsPrincipal principal,
        SOC2DBContext db, CancellationToken ct)
    {
        // 1. Wie is ingelogd, en mag die tickets bewerken?
        var gebruiker = await TicketToegang.HaalGebruikerOp(principal, db, ct);
        if (gebruiker is null)
            return Results.Unauthorized();
        if (!TicketToegang.MagSchrijven(gebruiker))
            return Results.Problem(statusCode: 403, title: "Je hebt geen rechten om tickets te bewerken.");

        // 2. Ticket ophalen (alleen van de eigen klant)
        var ticket = await db.Tickets.BinnenScope(KlantScope.Van(gebruiker))
            .SingleOrDefaultAsync(x => x.TicketID == id, ct);
        if (ticket is null)
        {
            await Beveiligingslog.RecordBuitenScopeAsync(db, gebruiker, Beveiligingslog.Ticket, id, "Wijzigen", ct);
            return Results.NotFound(new { melding = "Ticket niet gevonden." });
        }

        // 3. Een afgerond ticket is op slot
        if (ticket.Status == TicketStatus.Afgerond)
            return Results.Problem(statusCode: 409, title: "Een afgerond ticket kan niet meer worden bewerkt.");

        // 4. De versie is verplicht voordat we op een conflict kunnen controleren
        if (request.Versie is null || request.Versie.Length == 0)
            return Results.ValidationProblem(new Dictionary<string, string[]>
                { ["versie"] = ["Stuur de versie van het ticket mee."] });

        // UU6b: heeft iemand anders het ticket intussen gewijzigd?
        if (!ticket.Versie.SequenceEqual(request.Versie))
            return TicketToegang.ConflictMelding();

        var fout = request.Valideer();
        if (fout is not null)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["ticket"] = [fout] });

        // 5. Alleen aanpassen wat echt anders is, en bijhouden wat er veranderd is
        var wijzigingen = new List<string>();

        if (request.Titel is not null && request.Titel.Trim() != ticket.Titel)
        {
            wijzigingen.Add($"Titel: '{ticket.Titel}' -> '{request.Titel.Trim()}'");
            ticket.Titel = request.Titel.Trim();
        }
        if (request.Beschrijving is not null && request.Beschrijving.Trim() != ticket.Beschrijving)
        {
            wijzigingen.Add("Beschrijving gewijzigd");
            ticket.Beschrijving = request.Beschrijving.Trim();
        }
        if (request.Prioriteit is not null && request.Prioriteit != ticket.Prioriteit)
        {
            wijzigingen.Add($"Prioriteit: {ticket.Prioriteit} -> {request.Prioriteit}");
            ticket.Prioriteit = request.Prioriteit.Value;
        }
        if (request.Categorie is not null && request.Categorie != ticket.Categorie)
        {
            wijzigingen.Add($"Categorie: {ticket.Categorie} -> {request.Categorie}");
            ticket.Categorie = request.Categorie.Value;
        }
        if (request.Status is not null && request.Status != ticket.Status)
        {
            wijzigingen.Add($"Status: {ticket.Status} -> {request.Status}");
            ticket.Status = request.Status.Value;
        }

        // Statusregel: wie de beschrijving aanpast is ermee bezig, en een ticket met bevindingen
        // of in een case mag niet op Open staan. Bewust terugzetten naar Open kan dan niet.
        if (ticket.Status == TicketStatus.Open)
        {
            var beschrijvingGewijzigd = wijzigingen.Contains("Beschrijving gewijzigd");
            if (beschrijvingGewijzigd || !TicketRegels.MagOpenZijn(ticket))
            {
                if (request.Status == TicketStatus.Open && !TicketRegels.MagOpenZijn(ticket))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                        { ["status"] = [TicketRegels.OpenNietToegestaan] });

                ticket.Status = TicketStatus.InBehandeling;
                wijzigingen.Add("Status: Open -> InBehandeling (automatisch)");
            }
        }

        // Niets veranderd? Dan ook geen historie-regel
        if (wijzigingen.Count == 0)
            return Results.Ok(TicketResponse.Van(ticket));

        // 6. Historie-regel toevoegen en alles in één keer opslaan
        ticket.Historie.Add(new TicketHistorie
        {
            Actie = "Bijgewerkt",
            Omschrijving = string.Join("; ", wijzigingen),
            GebruikerID = gebruiker.Id
        });

        try 
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Iemand anders was ons net voor tussen ophalen en opslaan
            return TicketToegang.ConflictMelding();
        }

        return Results.Ok(TicketResponse.Van(ticket));
    }
}