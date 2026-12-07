using CoreApi.Domain;

namespace CoreApi.Features.Alerts.Sla;

public static class SlaPolicyDefaults
{
    public static SlaPolicy CreateFor(Guid klantId)
    {
        var policy = new SlaPolicy
        {
            KlantID = klantId,
            TimeZoneId = "UTC",
            WorkingDaysMask = 31,
            BusinessDayStart = new TimeOnly(9, 0),
            BusinessDayEnd = new TimeOnly(17, 0)
        };

        policy.Rules =
        [
            Rule(klantId, SlaPriority.P1, 15, SlaTargetUnit.BusinessMinutes, 4, SlaTargetUnit.BusinessHours),
            Rule(klantId, SlaPriority.P2, 60, SlaTargetUnit.BusinessMinutes, 8, SlaTargetUnit.BusinessHours),
            Rule(klantId, SlaPriority.P3, 4, SlaTargetUnit.BusinessHours, 24, SlaTargetUnit.BusinessHours),
            Rule(klantId, SlaPriority.P4, 1, SlaTargetUnit.BusinessDays, 5, SlaTargetUnit.BusinessDays)
        ];

        return policy;
    }

    private static SlaPriorityRule Rule(
        Guid klantId,
        SlaPriority priority,
        int responseTarget,
        SlaTargetUnit responseUnit,
        int resolutionTarget,
        SlaTargetUnit resolutionUnit) => new()
    {
        KlantID = klantId,
        Priority = priority,
        ResponseTarget = responseTarget,
        ResponseTargetUnit = responseUnit,
        ResolutionTarget = resolutionTarget,
        ResolutionTargetUnit = resolutionUnit
    };
}
