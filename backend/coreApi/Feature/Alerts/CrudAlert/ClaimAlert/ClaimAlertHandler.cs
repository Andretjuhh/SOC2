using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts;
using CoreApi.Features.Klantscheiding;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.CrudAlert.ClaimAlert;

public static class ClaimAlertHandler
{
    public static async Task<IResult> Handle(int id, ClaimsPrincipal principal, SOC2DBContext db, CancellationToken cancellationToken)
    {
        // 1. Get the logged-in user and organization.
        var user = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (user is null || !AlertToegang.MagClaimen(user))
            return Results.Forbid();

        // US-05: only alerts of the user's own customers can be claimed.
        var scope = KlantScope.Van(user);

        // 2. Try to claim the alert in the database.
        var affectedRows = await ClaimAlert(id, scope, user.Id, db, cancellationToken);

        // 3. Load the current alert state.
        var alert = await GetAlert(id, scope, db, cancellationToken);
        if (alert is null)
        {
            await Beveiligingslog.RecordBuitenScopeAsync(db, user, Beveiligingslog.Alert, id, "Claimen", cancellationToken);
            return Results.NotFound();
        }

        // 4. Return success or report a claim conflict.
        return CreateClaimResult(alert, affectedRows, user.Id);
    }

    private static async Task<int> ClaimAlert(
        int alertId,
        KlantScope scope,
        Guid userId,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var firstResponseTime = DateTime.UtcNow;

        return await db.Alerts.BinnenScope(scope)
            .Where(alert =>
                alert.AlertID == alertId &&
                alert.AssignedUserId == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(alert => alert.AssignedUserId, userId)
                    .SetProperty(alert => alert.FirstResponseTime, firstResponseTime),
                cancellationToken);
    }

    private static async Task<Alert?> GetAlert(
        int alertId,
        KlantScope scope,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        return await db.Alerts.AsNoTracking().BinnenScope(scope)
            .Include(item => item.AssignedUser)
            .SingleOrDefaultAsync(
                item => item.AlertID == alertId,
                cancellationToken);
    }

    private static IResult CreateClaimResult(
        Alert alert,
        int affectedRows,
        Guid userId)
    {
        if (affectedRows == 1 || alert.AssignedUserId == userId)
            return Results.Ok(AlertListItemResponse.From(alert, userId));

        var owner = alert.AssignedUser?.Naam;
        if (string.IsNullOrWhiteSpace(owner))
            owner = alert.AssignedUser?.UserName ?? "another user";

        return Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Alert already claimed",
            detail: $"This alert was just claimed by {owner}. Refresh the list to see the latest status.");
    }
}
