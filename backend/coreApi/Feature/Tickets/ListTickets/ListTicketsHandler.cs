using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Klantscheiding;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Tickets.ListTickets;

// Eén regel in het ticketoverzicht: alle ticketgegevens plus wie het ticket heeft geclaimd/aangemaakt.
public sealed record TicketOverzichtResponse(
    int TicketID,
    string TicketNummer,
    string Titel,
    string Beschrijving,
    TicketPrioriteit Prioriteit,
    TicketCategorie Categorie,
    TicketStatus Status,
    string? Oplossing,
    Guid AangemaaktDoor,
    string AangemaaktDoorNaam,
    string AangemaaktDoorGebruikersnaam,
    DateTime AangemaaktOp,
    DateTime? AfgerondOp,
    DateTime LaatstGewijzigdOp,
    byte[] Versie,
    int? CaseID,
    string? CaseNummer,
    Guid KlantID,
    string KlantNaam);

public static class ListTicketsHandler
{
    // ?klantId=... toont alleen de tickets van die klant (moet binnen de eigen klanten vallen)
    public static async Task<IResult> Handle(ClaimsPrincipal principal, SOC2DBContext db, CancellationToken ct, Guid? klantId = null)
    {
        var gebruiker = await TicketToegang.HaalGebruikerOp(principal, db, ct);
        if (gebruiker is null)
            return Results.Unauthorized();
        if (!TicketToegang.MagLezen(gebruiker))
            return Results.Problem(statusCode: 403, title: "Je hebt geen rechten om tickets te bekijken.");

        var scope = KlantScope.Van(gebruiker);
        if (klantId is Guid gekozen && !scope.Mag(gekozen))
        {
            await Beveiligingslog.KlantBuitenScopeAsync(db, gebruiker, gekozen, "Tickets lezen", ct);
            return Results.Problem(statusCode: 403, title: "Je hebt geen toegang tot deze klant.");
        }

        // Alleen tickets van de eigen klant(en), nieuwste eerst
        var query = db.Tickets.AsNoTracking().BinnenScope(scope);
        if (klantId is Guid filter)
            query = query.Where(x => x.KlantID == filter);

        var regels = await query
            .OrderByDescending(x => x.AangemaaktOp)
            .Select(x => new
            {
                Ticket = x,
                Aanmaker = db.Gebruikers
                    .Where(g => g.Id == x.AangemaaktDoor)
                    .Select(g => new { g.Naam, g.UserName })
                    .FirstOrDefault(),
                LaatsteWijziging = x.Historie.Max(h => (DateTime?)h.Tijdstip),
                KlantNaam = x.Klant.naam
            })
            .ToListAsync(ct);

        var tickets = regels.Select(regel =>
        {
            var ticket = TicketResponse.Van(regel.Ticket);
            return new TicketOverzichtResponse(
                ticket.TicketID,
                ticket.TicketNummer,
                ticket.Titel,
                ticket.Beschrijving,
                ticket.Prioriteit,
                ticket.Categorie,
                ticket.Status,
                ticket.Oplossing,
                ticket.AangemaaktDoor,
                regel.Aanmaker?.Naam ?? "Onbekende gebruiker",
                regel.Aanmaker?.UserName ?? "onbekend",
                ticket.AangemaaktOp,
                ticket.AfgerondOp,
                regel.LaatsteWijziging ?? ticket.AangemaaktOp,
                ticket.Versie,
                ticket.CaseID,
                ticket.CaseNummer,
                regel.Ticket.KlantID,
                regel.KlantNaam);
        }).ToList();

        return Results.Ok(tickets);
    }
}
