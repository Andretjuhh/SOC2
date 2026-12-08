using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;

namespace CoreApi.Features.Alerts;

/// <summary>Represents an alert and its current assignment for the current user.</summary>
public sealed record AlertListItemResponse
{
    public int AlertId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Severity { get; init; } = string.Empty;
    public string Priority { get; init; } = string.Empty;
    public AlertStatus Status { get; init; }
    public string? Owner { get; init; }
    public string AffectedAsset { get; init; } = string.Empty;
    public string? SourceIp { get; init; }
    public int ThreatScore { get; init; }
    public int? ThreatProviderConfidenceScore { get; init; }
    public string? ThreatProvider { get; init; }
    public DateTimeOffset? ThreatCheckedAt { get; init; }
    public DateTimeOffset DetectionTime { get; init; }
    public DateTimeOffset? ClosedTime { get; init; }
    public bool ClaimedByYou { get; init; }
    public DateTimeOffset? FirstResponseTime { get; init; }
    public DateTimeOffset? ResponseSlaDeadline { get; init; }
    public DateTimeOffset? ResolutionSlaDeadline { get; init; }
    public DateTimeOffset? ApplicableSlaDeadline { get; init; }

    public static AlertListItemResponse From(Alert alert, Guid currentUserId) => new()
    {
        AlertId = alert.AlertID,
        Title = alert.Event,
        Severity = alert.Severity,
        Priority = SlaPriorityExtensions.FromSeverity(alert.Severity).Label(),
        Status = GetStatus(alert),
        Owner = GetOwner(alert),
        AffectedAsset = alert.AffectedAsset,
        SourceIp = alert.SourceIp,
        ThreatScore = alert.ThreatScore,
        ThreatProviderConfidenceScore = alert.ThreatProviderConfidenceScore,
        ThreatProvider = alert.ThreatProvider,
        ThreatCheckedAt = AsUtcOffset(alert.ThreatCheckedAt),
        DetectionTime = AsUtcOffset(alert.DetectionTime),
        ClosedTime = AsUtcOffset(alert.ClosedTime),
        ClaimedByYou = alert.AssignedUserId == currentUserId,
        FirstResponseTime = AsUtcOffset(alert.FirstResponseTime),
        ResponseSlaDeadline = AsUtcOffset(alert.ResponseSlaDeadline),
        ResolutionSlaDeadline = AsUtcOffset(alert.ResolutionSlaDeadline),
        ApplicableSlaDeadline = GetApplicableSlaDeadline(alert)
    };

    private static AlertStatus GetStatus(Alert alert) => alert.AssignedUserId is null ? AlertStatus.Open : AlertStatus.InProgress;

    private static string? GetOwner(Alert alert)
    {
        var owner = alert.AssignedUser?.Naam;
        return string.IsNullOrWhiteSpace(owner) ? alert.AssignedUser?.UserName : owner;
    }

    private static DateTimeOffset? GetApplicableSlaDeadline(Alert alert) =>
        alert.FirstResponseTime is null
            ? AsUtcOffset(alert.ResponseSlaDeadline)
            : AsUtcOffset(alert.ResolutionSlaDeadline);

    private static DateTimeOffset? AsUtcOffset(DateTime? value) =>
        value is DateTime dateTime ? AsUtcOffset(dateTime) : null;

    private static DateTimeOffset AsUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
