using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.ThreatIntelligence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace CoreApi.Features.Alerts.CrudAlert.ClaimAlert;

public static class ClaimAlertHandler
{
    public static async Task<IResult> Handle(
        int id,
        ClaimsPrincipal principal,
        SOC2DBContext db,
        [FromServices] AlertUpdateNotifier updates,
        CancellationToken cancellationToken)
    {
        // 1. Get the logged-in user and organization.
        var user = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (user is null || !AlertToegang.MagClaimen(user))
            return Results.Forbid();

        var customerId = RechtenMatrix.IsBeheerder(user) ? (Guid?)null : user.KlantID;

        // 2. Try to claim the alert in the database.
        var affectedRows = await ClaimAlert(id, customerId, user.Id, db, cancellationToken);

        // 3. Load the current alert state.
        var alert = await GetAlert(id, customerId, db, cancellationToken);
        if (alert is null)
            return Results.NotFound();

        if (affectedRows == 1)
            updates.Publish(alert.KlantID, alert.AlertID);

        // 4. Return success or report a claim conflict.
        return CreateClaimResult(alert, affectedRows, user.Id);
    }

    private static async Task<int> ClaimAlert(
        int alertId,
        Guid? customerId,
        Guid userId,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var firstResponseTime = DateTime.UtcNow;

        return await db.Alerts
            .Where(alert =>
                alert.AlertID == alertId &&
                (customerId == null || alert.KlantID == customerId) &&
                alert.AssignedUserId == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(alert => alert.AssignedUserId, userId)
                    .SetProperty(alert => alert.FirstResponseTime, firstResponseTime),
                cancellationToken);
    }

    private static async Task<Alert?> GetAlert(
        int alertId,
        Guid? customerId,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        return await db.Alerts.AsNoTracking()
            .Include(item => item.AssignedUser)
            .SingleOrDefaultAsync(
                item => item.AlertID == alertId && (customerId == null || item.KlantID == customerId),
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
