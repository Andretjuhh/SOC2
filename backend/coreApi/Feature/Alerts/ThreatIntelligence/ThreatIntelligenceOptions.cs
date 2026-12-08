namespace CoreApi.Features.Alerts.ThreatIntelligence;

public sealed class ThreatIntelligenceOptions
{
    public const string SectionName = "ThreatIntelligence";

    public string Provider { get; set; } = "AbuseIPDB";
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.abuseipdb.com/api/v2/";
    public int MaxAgeInDays { get; set; } = 90;
    public int TimeoutSeconds { get; set; } = 2;
    public string VirusTotalApiKey { get; set; } = string.Empty;
    public string VirusTotalBaseUrl { get; set; } = "https://www.virustotal.com";
}
