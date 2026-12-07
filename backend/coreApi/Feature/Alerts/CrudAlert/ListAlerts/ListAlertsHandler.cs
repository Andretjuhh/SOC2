using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.ListAlerts;

public static class ListAlertsHandler
{
    public static async Task<IResult> Handle(
        AlertStatus? status,
        ClaimsPrincipal principal,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var user = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (user is null || user.KlantID is not Guid customerId || !AlertToegang.MagLezen(user))
            return Results.Forbid();

        var query = db.Alerts.AsNoTracking()
            .Include(alert => alert.AssignedUser)
            .Where(alert => alert.KlantID == customerId)
            .Where(alert => alert.ClosedTime == null);

        query = status switch
        {
            AlertStatus.Open => query.Where(alert => alert.AssignedUserId == null),
            AlertStatus.InProgress => query.Where(alert => alert.AssignedUserId != null),
            _ => query
        };

        var alerts = await query
            .OrderBy(alert =>
                alert.Severity == "Critical" ? 1 :
                alert.Severity == "High" ? 2 :
                alert.Severity == "Medium" ? 3 :
                alert.Severity == "Low" ? 4 : 5)
            .ThenBy(alert => alert.FirstResponseTime == null
                ? alert.ResponseSlaDeadline == null
                : alert.ResolutionSlaDeadline == null)
            .ThenBy(alert => alert.FirstResponseTime == null
                ? alert.ResponseSlaDeadline
                : alert.ResolutionSlaDeadline)
            .ToListAsync(cancellationToken);

        return Results.Ok(alerts.Select(alert => AlertListItemResponse.From(alert, user.Id)).ToList());
    }

    public static async Task<IResult> HandleTemplates(
        ClaimsPrincipal principal,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var user = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        return user is null || !AlertToegang.MagLezen(user)
            ? Results.Forbid()
            : Results.Ok(AlertTestData.Alerts);
    }
}
