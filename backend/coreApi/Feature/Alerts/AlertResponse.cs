using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;
using System.Text.Json;

namespace CoreApi.Features.Alerts;

public sealed record AlertResponse(
    int AlertID,
    string Event,
    string Severity,
    string AffectedAsset,
    string? SourceIp,
    int ThreatScore,
    int? ThreatProviderConfidenceScore,
    string? ThreatProvider,
    DateTime? ThreatCheckedAt,
    IReadOnlyList<ThreatObservableResponse> ThreatObservables,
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
        alert.SourceIp,
        alert.ThreatScore,
        alert.ThreatProviderConfidenceScore,
        alert.ThreatProvider,
        alert.ThreatCheckedAt,
        alert.ThreatObservables.Select(observable => new ThreatObservableResponse(
            observable.Id,
            observable.Kind,
            observable.Value,
            observable.Status,
            observable.Provider,
            observable.ReputationScore,
            observable.SourceUrl,
            DeserializeAliases(observable.ActorAliasesJson),
            observable.CheckedAt,
            observable.ErrorMessage,
            observable.RetryAfterUtc)).ToArray(),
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

    private static IReadOnlyList<string> DeserializeAliases(string json) =>
        JsonSerializer.Deserialize<string[]>(json) ?? [];
}

public sealed record ThreatObservableResponse(
    int Id,
    string Kind,
    string Value,
    string Status,
    string? Provider,
    int? ReputationScore,
    string? SourceUrl,
    IReadOnlyList<string> ActorAliases,
    DateTime? CheckedAt,
    string? ErrorMessage,
    DateTime? RetryAfterUtc);
