using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.CreateAlert;

public static class CreateAlertHandler
{
    public static async Task<IResult> Handle(
        [FromBody] CreateAlertRequest request,
        ClaimsPrincipal principal,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var gebruiker = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (gebruiker?.KlantID is not Guid klantId)
            return Results.Forbid();

        var fout = request.Valideer();
        if (fout is not null)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["alert"] = [fout] });

        var priority = SlaPriorityExtensions.FromSeverity(request.Severity);
        var policy = await db.SlaPolicies
            .Include(item => item.Rules)
            .SingleOrDefaultAsync(item => item.KlantID == klantId, cancellationToken);
        var rule = policy?.Rules.SingleOrDefault(item => item.Priority == priority);
        if (policy is null || rule is null)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "SLA policy not configured",
                detail: "The organization does not have a complete SLA rule for this alert's severity.");
        }

        var deadlines = SlaDeadlineCalculator.Calculate(request.DetectionTime, policy, rule);
        var alert = new Alert
        {
            Event = request.Event.Trim(),
            Severity = request.Severity,
            AffectedAsset = request.AffectedAsset.Trim(),
            DetectionTime = request.DetectionTime,
            ClosedTime = request.ClosedTime,
            ResponseSlaDeadline = deadlines.ResponseDueAt,
            ResolutionSlaDeadline = deadlines.ResolutionDueAt,
            KlantID = klantId
        };

        db.Alerts.Add(alert);
        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/alerts/{alert.AlertID}", AlertResponse.Van(alert));
    }
}