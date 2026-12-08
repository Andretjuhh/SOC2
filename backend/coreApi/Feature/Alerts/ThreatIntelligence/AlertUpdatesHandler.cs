using System.Text.Json;
using CoreApi.Data;
using CoreApi.Domain;
using Microsoft.AspNetCore.Mvc;

namespace CoreApi.Features.Alerts.ThreatIntelligence;

public static class AlertUpdatesHandler
{
    public static async Task Handle(
        HttpContext context,
        SOC2DBContext db,
        [FromServices] AlertUpdateNotifier notifier,
        CancellationToken cancellationToken)
    {
        var user = await AlertToegang.HaalGebruikerOp(context.User, db, cancellationToken);
        if (user is null || !AlertToegang.MagLezen(user))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = "text/event-stream";
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers["X-Accel-Buffering"] = "no";
        try
        {
            var customerId = RechtenMatrix.IsBeheerder(user) ? null : user.KlantID;
            await foreach (var update in notifier.Subscribe(customerId, cancellationToken))
            {
                await context.Response.WriteAsync(
                        $"data: {JsonSerializer.Serialize(new { alertId = update.AlertId, customerId = update.CustomerId })}\n\n",
                    cancellationToken);
                await context.Response.Body.FlushAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }
}
