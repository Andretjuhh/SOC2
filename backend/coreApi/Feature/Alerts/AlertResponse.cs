using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;

namespace CoreApi.Features.Alerts;

public sealed record AlertResponse(
    int AlertID,
    string Event,
    string Severity,
    string AffectedAsset,
    DateTime DetectionTime,
    DateTime? ClosedTime,
    string Priority,
    DateTime? FirstResponseTime,
    DateTime? ResponseSlaDeadline,
    DateTime? ResolutionSlaDeadline)
{
    public static AlertResponse Van(Alert alert) => new(
        alert.AlertID,
        alert.Event,
        alert.Severity,
        alert.AffectedAsset,
        alert.DetectionTime,
        alert.ClosedTime,
        SlaPriorityExtensions.FromSeverity(alert.Severity).Label(),
        alert.FirstResponseTime,
        alert.ResponseSlaDeadline,
        alert.ResolutionSlaDeadline);
}
