using CoreApi.Domain;

namespace CoreApi.Features.Alerts.Sla;

public static class SlaPriorityExtensions
{
    public static SlaPriority FromSeverity(string severity) => severity switch
    {
        "Critical" => SlaPriority.P1,
        "High" => SlaPriority.P2,
        "Medium" => SlaPriority.P3,
        "Low" => SlaPriority.P4,
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, "Unknown alert severity.")
    };

    public static string Label(this SlaPriority priority) => priority switch
    {
        SlaPriority.P1 => "P1",
        SlaPriority.P2 => "P2",
        SlaPriority.P3 => "P3",
        SlaPriority.P4 => "P4",
        _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "Unknown SLA priority.")
    };
}
