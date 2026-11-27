using CoreApi.Domain;
using CoreApi.Features.Alerts.Sla;
using Xunit;

namespace CoreApi.Tests.AlertTests;

public sealed class SlaDeadlineCalculatorTests
{
    [Fact]
    public void Calculate_WhenBusinessHoursEndBeforeTargetIsReached_ContinuesNextBusinessDay()
    {
        var policy = new SlaPolicy
        {
            TimeZoneId = "UTC",
            WorkingDaysMask = 31,
            BusinessDayStart = new TimeOnly(9, 0),
            BusinessDayEnd = new TimeOnly(17, 0)
        };
        var rule = new SlaPriorityRule
        {
            Priority = SlaPriority.P1,
            ResponseTarget = 15,
            ResponseTargetUnit = SlaTargetUnit.BusinessMinutes,
            ResolutionTarget = 4,
            ResolutionTargetUnit = SlaTargetUnit.BusinessHours
        };
        var detectionTime = new DateTime(2026, 11, 27, 16, 55, 0, DateTimeKind.Utc);

        var deadlines = SlaDeadlineCalculator.Calculate(detectionTime, policy, rule);

        Assert.Equal(new DateTime(2026, 11, 30, 9, 10, 0, DateTimeKind.Utc), deadlines.ResponseDueAt);
        Assert.Equal(new DateTime(2026, 11, 30, 12, 55, 0, DateTimeKind.Utc), deadlines.ResolutionDueAt);
    }

    [Fact]
    public void Calculate_BusinessDayTargetUsesTheOrganizationsBusinessHours()
    {
        var policy = new SlaPolicy
        {
            TimeZoneId = "UTC",
            WorkingDaysMask = 31,
            BusinessDayStart = new TimeOnly(8, 0),
            BusinessDayEnd = new TimeOnly(14, 0)
        };
        var rule = new SlaPriorityRule
        {
            Priority = SlaPriority.P4,
            ResponseTarget = 1,
            ResponseTargetUnit = SlaTargetUnit.BusinessDays,
            ResolutionTarget = 5,
            ResolutionTargetUnit = SlaTargetUnit.BusinessDays
        };
        var detectionTime = new DateTime(2026, 11, 24, 15, 0, 0, DateTimeKind.Utc);

        var deadlines = SlaDeadlineCalculator.Calculate(detectionTime, policy, rule);

        Assert.Equal(new DateTime(2026, 11, 25, 14, 0, 0, DateTimeKind.Utc), deadlines.ResponseDueAt);
        Assert.Equal(new DateTime(2026, 12, 1, 14, 0, 0, DateTimeKind.Utc), deadlines.ResolutionDueAt);
    }
}
