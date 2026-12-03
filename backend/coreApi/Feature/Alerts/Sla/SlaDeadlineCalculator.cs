using CoreApi.Domain;

namespace CoreApi.Features.Alerts.Sla;

public sealed record SlaDeadlines(DateTime ResponseDueAt, DateTime ResolutionDueAt);

public static class SlaDeadlineCalculator
{
    public static SlaDeadlines Calculate(DateTime detectionTime, SlaPolicy policy, SlaPriorityRule rule)
    {
        Validate(policy, rule);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(policy.TimeZoneId);
        var detectedAtUtc = AsUtcOffset(detectionTime);

        var responseDuration = ToBusinessDuration(
            rule.ResponseTarget,
            rule.ResponseTargetUnit,
            policy);
        var resolutionDuration = ToBusinessDuration(
            rule.ResolutionTarget,
            rule.ResolutionTargetUnit,
            policy);

        return new SlaDeadlines(
            AddBusinessDuration(detectedAtUtc, responseDuration, policy, timeZone),
            AddBusinessDuration(detectedAtUtc, resolutionDuration, policy, timeZone));
    }

    private static void Validate(SlaPolicy policy, SlaPriorityRule rule)
    {
        if (string.IsNullOrWhiteSpace(policy.TimeZoneId))
            throw new InvalidOperationException("The SLA policy must specify a time zone.");
        if (policy.WorkingDaysMask is <= 0 or > 127)
            throw new InvalidOperationException("The SLA policy must include at least one valid business day.");
        if (policy.BusinessDayEnd <= policy.BusinessDayStart)
            throw new InvalidOperationException("The SLA policy's business-day end must be after its start.");
        if (rule.ResponseTarget <= 0 || rule.ResolutionTarget <= 0)
            throw new InvalidOperationException("SLA response and resolution targets must be positive.");
    }

    private static TimeSpan ToBusinessDuration(int target, SlaTargetUnit unit, SlaPolicy policy) => unit switch
    {
        SlaTargetUnit.BusinessMinutes => TimeSpan.FromMinutes(target),
        SlaTargetUnit.BusinessHours => TimeSpan.FromHours(target),
        SlaTargetUnit.BusinessDays => TimeSpan.FromMinutes(
            (policy.BusinessDayEnd - policy.BusinessDayStart).TotalMinutes * target),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown SLA target unit.")
    };

    private static DateTime AddBusinessDuration(
            DateTimeOffset detectedAtUtc,
            TimeSpan duration,
            SlaPolicy policy,
            TimeZoneInfo timeZone)
    {
        var remaining = duration;
        var localDate = TimeZoneInfo.ConvertTime(detectedAtUtc, timeZone).Date;
        var current = detectedAtUtc;

        while (remaining > TimeSpan.Zero)
        {
            if (IsBusinessDay(localDate, policy.WorkingDaysMask))
            {
                var opensAtUtc = ToUtc(localDate + policy.BusinessDayStart.ToTimeSpan(), timeZone);
                var closesAtUtc = ToUtc(localDate + policy.BusinessDayEnd.ToTimeSpan(), timeZone);
                var intervalStart = current > opensAtUtc ? current : opensAtUtc;

                if (intervalStart < closesAtUtc)
                {
                    var available = closesAtUtc - intervalStart;
                    if (remaining <= available)
                        return (intervalStart + remaining).UtcDateTime;

                    remaining -= available;
                }
            }

            localDate = localDate.AddDays(1);
            current = new DateTimeOffset(ToUtc(localDate, timeZone));
        }

        return current.UtcDateTime;
    }

    private static bool IsBusinessDay(DateTime localDate, int workingDaysMask)
    {
        var mondayFirstIndex = ((int)localDate.DayOfWeek + 6) % 7;
        return (workingDaysMask & (1 << mondayFirstIndex)) != 0;
    }

    private static DateTime ToUtc(DateTime localTime, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified), timeZone);

    private static DateTimeOffset AsUtcOffset(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => new DateTimeOffset(value),
        DateTimeKind.Local => new DateTimeOffset(value).ToUniversalTime(),
        _ => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc))
    };
}
