using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.CreateAlert;

public static class CreateAlertHandler
{
    public static async Task<IResult> Handle([FromBody] CreateAlertRequest request, ClaimsPrincipal principal, SOC2DBContext db, CancellationToken cancellationToken)
    {
        // 1. Get the logged-in user and organization.
        var customerId = await GetCustomerId(principal, db, cancellationToken);
        if (customerId is null)
            return Results.Forbid();

        // 2. Validate the request.
        var validationResult = ValidateRequest(request);
        if (validationResult is not null)
            return validationResult;

        // 3. Get the SLA policy and matching SLA rule.
        var sla = await GetSla(request.Severity, customerId.Value, db, cancellationToken);
        if (sla.Policy is null || sla.Rule is null)
            return CreateMissingSlaResult();

        // 4. Calculate deadlines and create the alert.
        var deadlines = SlaDeadlineCalculator.Calculate(request.DetectionTime, sla.Policy, sla.Rule);
        var alert = CreateAlert(request, deadlines, customerId.Value);

        // 5. Save and return the created alert.
        return await SaveAndReturnAlert(alert, db, cancellationToken);
    }

    private static async Task<Guid?> GetCustomerId(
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

        var alert = new Alert
        {
            Event = request.Event.Trim(),
            Severity = request.Severity,
            AffectedAsset = request.AffectedAsset.Trim(),
            DetectionTime = request.DetectionTime,
            ClosedTime = request.ClosedTime,
            KlantID = klantId
        };
    }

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
