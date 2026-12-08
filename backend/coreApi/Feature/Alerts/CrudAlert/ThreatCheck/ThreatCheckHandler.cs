using CoreApi.Data;
using CoreApi.Features.Alerts.ThreatIntelligence;
using Microsoft.AspNetCore.Mvc;

namespace CoreApi.Features.Alerts.CrudAlert.ThreatCheck;

public static class ThreatCheckHandler
{
    public static async Task<IResult> Handle(
        int id,
        System.Security.Claims.ClaimsPrincipal principal,
        SOC2DBContext db,
        [FromServices] IThreatEnrichmentQueue queue,
        [FromServices] AlertUpdateNotifier updates,
        HttpResponse response,
        CancellationToken cancellationToken)
        => await RetryThreatCheckHandler.Handle(id, principal, db, queue, updates, response, cancellationToken);
}
