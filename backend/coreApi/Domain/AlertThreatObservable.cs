namespace CoreApi.Domain;

public sealed class AlertThreatObservable
{
    public int Id { get; set; }
    public int AlertId { get; set; }
    public Alert Alert { get; set; } = null!;
    public string Kind { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Provider { get; set; }
    public int? ReputationScore { get; set; }
    public string? SourceUrl { get; set; }
    public string ActorAliasesJson { get; set; } = "[]";
    public DateTime? CheckedAt { get; set; }
    public string? ApiResponse { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? RetryAfterUtc { get; set; }
    public bool ThreatScoreApplied { get; set; }
}
