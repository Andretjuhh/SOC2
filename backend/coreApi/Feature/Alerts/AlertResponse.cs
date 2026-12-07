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
    DateTime? ResolutionSlaDeadline,
    Guid KlantID,
    Guid? AssignedUserId,
    string? AssignedUserName,
    string Status)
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
        alert.ResolutionSlaDeadline,
        alert.KlantID,
        alert.AssignedUserId,
        alert.AssignedUser?.Naam ?? alert.AssignedUser?.UserName,
        alert.ClosedTime is not null
            ? "Closed"
            : alert.AssignedUserId is null ? "Open" : "InProgress");
}
