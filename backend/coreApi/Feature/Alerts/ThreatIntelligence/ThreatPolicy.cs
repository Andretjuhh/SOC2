namespace CoreApi.Features.Alerts.ThreatIntelligence;

public static class ThreatPolicy
{
    public const int CriticalAt = 80;
    public const int HighAt = 50;
    public const int MediumAt = 20;
    public const int MaliciousAt = 80;

    public static int AddProviderScore(int currentScore, int providerScore) =>
        Math.Clamp(currentScore + Math.Clamp(providerScore, 0, 100), 0, 100);

    public static string ToSeverity(int score) => score switch
    {
        >= CriticalAt => "Critical",
        >= HighAt => "High",
        >= MediumAt => "Medium",
        _ => "Low",
    };

    public static string RaiseSeverity(string current, string calculated)
    {
        static int Rank(string severity) => severity switch
        {
            "Critical" => 4,
            "High" => 3,
            "Medium" => 2,
            "Low" => 1,
            _ => 0,
        };
        return Rank(current) >= Rank(calculated) ? current : calculated;
    }
}
