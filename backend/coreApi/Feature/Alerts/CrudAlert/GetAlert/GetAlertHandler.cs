using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Klantscheiding;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.GetAlert;

public static class GetAlertHandler
{
    public static async Task<IResult> Handle(
        int id,
        ClaimsPrincipal principal,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var gebruiker = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (gebruiker is null || !AlertToegang.MagLezen(gebruiker))
            return Results.Forbid();

        var alert = await db.Alerts.AsNoTracking().BinnenScope(KlantScope.Van(gebruiker))
            .Include(item => item.AssignedUser)
            .SingleOrDefaultAsync(x => x.AlertID == id, cancellationToken);

        if (alert is null)
        {
            await Beveiligingslog.RecordBuitenScopeAsync(db, gebruiker, Beveiligingslog.Alert, id, "Lezen", cancellationToken);
            return Results.NotFound();
        }
        return Results.Ok(AlertResponse.Van(alert));
    }
}
