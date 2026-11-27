using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;

namespace CoreApi.Features.Alerts;

/// <summary>Represents an alert and its current assignment for the current user.</summary>
public sealed record AlertListItemResponse(
    int AlertId,
    string Title,
    string Severity,
    string Priority,
    string Status,
    string? Owner,
    string AffectedAsset,
    DateTimeOffset DetectionTime,
    DateTimeOffset? ClosedTime,
    bool ClaimedByYou,
    DateTimeOffset? FirstResponseTime,
    DateTimeOffset? ResponseSlaDeadline,
    DateTimeOffset? ResolutionSlaDeadline,
    DateTimeOffset? ApplicableSlaDeadline)
{
    public static AlertListItemResponse From(Alert alert, Guid currentUserId)
    {
        var owner = alert.AssignedUser?.Naam;
        if (string.IsNullOrWhiteSpace(owner))
            owner = alert.AssignedUser?.UserName;

        return new AlertListItemResponse(
            alert.AlertID,
            alert.Event,
            alert.Severity,
            SlaPriorityExtensions.FromSeverity(alert.Severity).Label(),
            alert.ClosedTime is null ? "New" : "Closed",
            owner,
            alert.AffectedAsset,
            AsUtcOffset(alert.DetectionTime),
            alert.ClosedTime is DateTime closedTime ? AsUtcOffset(closedTime) : null,
            alert.AssignedUserId == currentUserId,
            alert.FirstResponseTime is DateTime firstResponseTime ? AsUtcOffset(firstResponseTime) : null,
            alert.ResponseSlaDeadline is DateTime responseDeadline ? AsUtcOffset(responseDeadline) : null,
            alert.ResolutionSlaDeadline is DateTime resolutionDeadline ? AsUtcOffset(resolutionDeadline) : null,
            alert.FirstResponseTime is null
                ? alert.ResponseSlaDeadline is DateTime responseDueAt ? AsUtcOffset(responseDueAt) : null
                : alert.ResolutionSlaDeadline is DateTime resolutionDueAt ? AsUtcOffset(resolutionDueAt) : null);
    }

    private static DateTimeOffset AsUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
