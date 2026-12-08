using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Tickets;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.CrudAlert.DeleteAlerts;

public static class DeleteAlertsHandler
{
    public static async Task<IResult> Handle(
        SOC2DBContext db,
        CancellationToken cancellationToken,
        ClaimsPrincipal principal)
    {
        var gebruiker = await TicketToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (gebruiker is null || !RechtenMatrix.IsBeheerder(gebruiker))
            return Results.Forbid();

        var deletedCount = await db.Alerts
            .ExecuteDeleteAsync(cancellationToken);

        return Results.Ok(deletedCount);
    }
}
