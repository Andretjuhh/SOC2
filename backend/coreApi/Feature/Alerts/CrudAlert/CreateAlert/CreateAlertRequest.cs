using CoreApi.Features.Alerts.ThreatIntelligence;

namespace CoreApi.Features.Alerts.CreateAlert;

public sealed record CreateAlertRequest(
    string Event,
    string Severity,
    string AffectedAsset,
    DateTime DetectionTime,
    DateTime? ClosedTime = null,
    string? SourceIp = null,
    Guid? KlantId = null,
    IReadOnlyList<ThreatObservableInput>? Observables = null,
    AlertMetadataInput? Metadata = null)
{
    public string? Valideer()
    {
        if (string.IsNullOrWhiteSpace(Event))
            return "Vul een gebeurtenis in.";
        if (Event.Trim().Length > 200)
            return "De gebeurtenis mag maximaal 200 tekens zijn.";
        if (Severity is not ("Critical" or "High" or "Medium" or "Low"))
            return "Kies een geldige ernst.";
        if (string.IsNullOrWhiteSpace(AffectedAsset))
            return "Vul een getroffen asset in.";
        if (AffectedAsset.Trim().Length > 200)
            return "De getroffen asset mag maximaal 200 tekens zijn.";
        if (DetectionTime == default)
            return "Vul een geldige detectietijd in.";
        if (ClosedTime.HasValue && ClosedTime.Value < DetectionTime)
            return "De sluitingstijd mag niet vóór de detectietijd liggen.";
        var observableCount = (Observables?.Count ?? 0)
            + (Metadata?.Observables?.Count ?? 0)
            + (string.IsNullOrWhiteSpace(SourceIp) ? 0 : 1)
            + (string.IsNullOrWhiteSpace(Metadata?.SourceIp) ? 0 : 1);
        if (observableCount > 100)
            return "Een alert mag maximaal 100 observables bevatten.";
        if (SourceIp?.Length > 256 || Metadata?.SourceIp?.Length > 256)
            return "Een observable mag maximaal 256 tekens bevatten.";
        if (Observables?.Any(value => value is null || string.IsNullOrWhiteSpace(value.Value) || value.Value.Trim().Length > 256) == true
            || Metadata?.Observables?.Any(value => value is null || string.IsNullOrWhiteSpace(value.Value) || value.Value.Trim().Length > 256) == true)
            return "Elke observable moet een waarde van maximaal 256 tekens bevatten.";

        return null;
    }
}

public sealed record AlertMetadataInput(
    string? SourceIp = null,
    IReadOnlyList<ThreatObservableInput>? Observables = null);
