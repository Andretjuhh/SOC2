using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;
using CoreApi.Features.Klantscheiding;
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
        var user = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (user is null || !AlertToegang.MagSchrijven(user))
            return Results.Forbid();

        var klantId = request.KlantId ?? user.KlantID;
        if (klantId is Guid gekozenKlant && !KlantScope.Van(user).Mag(gekozenKlant))
        {
            await Beveiligingslog.KlantBuitenScopeAsync(db, user, gekozenKlant, "Alert aanmaken", cancellationToken);
            return Results.Forbid();
        }
        if (klantId is not Guid customerId || !await db.Klanten.AnyAsync(klant => klant.KlantID == customerId && klant.isActief, cancellationToken))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["klantId"] = ["Kies een actieve klant."] });

        var validationResult = ValidateRequest(request);
        if (validationResult is not null)
            return validationResult;

        var sla = await GetSla(request.Severity, customerId, db, cancellationToken);
        if (sla.Policy is null || sla.Rule is null)
            return CreateMissingSlaResult();

        var deadlines = SlaDeadlineCalculator.Calculate(request.DetectionTime, sla.Policy, sla.Rule);
        var alert = CreateAlert(request, deadlines, customerId);

        return await SaveAndReturnAlert(alert, db, cancellationToken);
    }

    private static IResult? ValidateRequest(CreateAlertRequest request)
    {
        var error = request.Valideer();
        return error is null
            ? null
            : Results.ValidationProblem(new Dictionary<string, string[]> { ["alert"] = [error] });
    }

    private static async Task<(SlaPolicy? Policy, SlaPriorityRule? Rule)> GetSla(
        string severity,
        Guid customerId,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var priority = SlaPriorityExtensions.FromSeverity(severity);
        var policy = await db.SlaPolicies
            .Include(item => item.Rules)
            .SingleOrDefaultAsync(item => item.KlantID == customerId, cancellationToken);
        var rule = policy?.Rules.SingleOrDefault(item => item.Priority == priority);

        return (policy, rule);
    }

    private static IResult CreateMissingSlaResult() =>
        Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "SLA policy not configured",
            detail: "The organization does not have a complete SLA rule for this alert's severity.");

    private static Alert CreateAlert(
        CreateAlertRequest request,
        SlaDeadlines deadlines,
        Guid customerId) =>
        new()
        {
            Event = request.Event.Trim(),
            Severity = request.Severity,
            AffectedAsset = request.AffectedAsset.Trim(),
            DetectionTime = request.DetectionTime,
            ClosedTime = request.ClosedTime,
            ResponseSlaDeadline = deadlines.ResponseDueAt,
            ResolutionSlaDeadline = deadlines.ResolutionDueAt,
            KlantID = customerId
        };

    private static async Task<IResult> SaveAndReturnAlert(
        Alert alert,
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        db.Alerts.Add(alert);
        await db.SaveChangesAsync(cancellationToken);

        return Results.Created(
            $"/api/alerts/{alert.AlertID}",
            AlertResponse.Van(alert));
    }
}
