using CoreApi.Domain;
using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Features.Klantscheiding;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Tickets.GetTicket;

public static class GetTicketHandler
{
    public static async Task<IResult> Handle(int id, ClaimsPrincipal principal,
        SOC2DBContext db, CancellationToken ct)
    {
        var gebruiker = await TicketToegang.HaalGebruikerOp(principal, db, ct);
        if (gebruiker is null)
            return Results.Unauthorized();
        if (!TicketToegang.MagLezen(gebruiker))
            return Results.Problem(statusCode: 403, title: "Je hebt geen rechten om tickets te bekijken.");

        // Alleen tickets van de eigen klant(en). Een ticket van een andere klant geeft 404 (en een logregel).
        var ticket = await db.Tickets.AsNoTracking().BinnenScope(KlantScope.Van(gebruiker))
            .SingleOrDefaultAsync(x => x.TicketID == id, ct);

        if (ticket is null)
        {
            await Beveiligingslog.RecordBuitenScopeAsync(db, gebruiker, Beveiligingslog.Ticket, id, "Lezen", ct);
            return Results.NotFound(new { melding = "Ticket niet gevonden." });
        }

        return Results.Ok(TicketResponse.Van(ticket));
    }
}