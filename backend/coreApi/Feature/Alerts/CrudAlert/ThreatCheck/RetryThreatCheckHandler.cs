using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts.ThreatIntelligence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.CrudAlert.ThreatCheck;

public static class RetryThreatCheckHandler
{
    private static readonly string[] RetryableStatuses =
    [
        ThreatObservableStatuses.TimedOut,
        ThreatObservableStatuses.RateLimited,
        ThreatObservableStatuses.Failed,
    ];

    public static async Task<IResult> Handle(
        int id,
        ClaimsPrincipal principal,
        SOC2DBContext db,
        [FromServices] IThreatEnrichmentQueue queue,
        [FromServices] AlertUpdateNotifier updates,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var user = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (user is null || !AlertToegang.MagSchrijven(user))
            return Results.Forbid();

        var alert = await db.Alerts.Include(item => item.ThreatObservables)
            .SingleOrDefaultAsync(item => item.AlertID == id &&
                (RechtenMatrix.IsBeheerder(user) || item.KlantID == user.KlantID), cancellationToken);
        if (alert is null)
            return Results.NotFound();

        if (alert.ThreatObservables.Count == 0 && !string.IsNullOrWhiteSpace(alert.SourceIp))
        {
            var legacyObservable = ThreatObservableValidator.CreateResult(
                alert.AlertID, ThreatObservableKinds.IpAddress, alert.SourceIp);
            db.AlertThreatObservables.Add(legacyObservable);
            await db.SaveChangesAsync(cancellationToken);
            if (legacyObservable.Status == ThreatObservableStatuses.Pending)
            {
                await queue.EnqueueAsync(alert.AlertID, cancellationToken);
                updates.Publish(alert.KlantID, alert.AlertID);
                return Results.Accepted($"/api/alerts/{alert.AlertID}", new { alertId = alert.AlertID, status = "Pending" });
            }
        }

        var failed = alert.ThreatObservables.Where(item => RetryableStatuses.Contains(item.Status)).ToArray();
        if (failed.Length == 0)
            return Results.Conflict(new { message = "Er zijn geen mislukte observables om opnieuw te controleren." });

        var now = DateTime.UtcNow;
        var eligible = failed.Where(item => !item.RetryAfterUtc.HasValue || item.RetryAfterUtc <= now).ToArray();
        if (eligible.Length == 0)
        {
            var retryAfter = failed.Max(item => item.RetryAfterUtc!.Value);
            response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling((retryAfter - DateTime.UtcNow).TotalSeconds)).ToString();
            return Results.Problem(
                "De provider heeft een aanvraaglimiet ingesteld. Probeer het opnieuw na Retry-After.",
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        foreach (var observable in eligible)
        {
            observable.Status = ThreatObservableStatuses.Pending;
            observable.ErrorMessage = null;
            observable.RetryAfterUtc = null;
        }

        await db.SaveChangesAsync(cancellationToken);
        await queue.EnqueueAsync(alert.AlertID, cancellationToken);
        updates.Publish(alert.KlantID, alert.AlertID);
        return Results.Accepted($"/api/alerts/{alert.AlertID}", new { alertId = alert.AlertID, status = "Pending" });
    }
}
