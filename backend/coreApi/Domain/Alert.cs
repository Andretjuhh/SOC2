namespace CoreApi.Domain;

public class Alert
{
    public int AlertID { get; set; }
    public string Event { get; set; } = string.Empty; //Soort van naam
    public string Severity { get; set; } = string.Empty; //Critical, High, Medium, Low
    public string AffectedAsset { get; set; } = string.Empty; //Eigenaar

    public string? SourceIp { get; set; }

    public int ThreatScore { get; set; }

    public DateTime? ThreatCheckedAt { get; set; }

    public int? ThreatProviderConfidenceScore { get; set; }

    public string? ThreatProvider { get; set; }

    public ICollection<AlertThreatObservable> ThreatObservables { get; set; } = new List<AlertThreatObservable>();

    public Guid KlantID { get; set; }
    public Klant Klant { get; set; } = null!;
    public Guid? AssignedUserId { get; set; }
    public Gebruiker? AssignedUser { get; set; }


    public DateTime DetectionTime { get; set; } //Time alert is detected
    public DateTime? ClosedTime { get; set; } //Time alert is closed
    public DateTime? FirstResponseTime { get; set; } //Time analist claims the alert for triage
    public DateTime? ResponseSlaDeadline { get; set; } //Time of alert should be done with triage
    public DateTime? ResolutionSlaDeadline { get; set; } //Time of alert should be completly resolved
}

