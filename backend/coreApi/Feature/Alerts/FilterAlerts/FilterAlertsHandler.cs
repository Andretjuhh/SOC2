using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.FilterAlerts;

public sealed record AlertCustomerOption(string Id, string Name);

public sealed record FilteredAlertItem(
    int Id,
    string Title,
    string Source,
    string? SourceIp,
    string Priority,
    string Status,
    string CustomerId,
    string CustomerName,
    DateTimeOffset CreatedAt,
    int ThreatScore,
    bool HasThreatIntel,
    string? ThreatIntelStatus);

public sealed record FilteredAlertsResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<FilteredAlertItem> Items,
    IReadOnlyList<AlertCustomerOption> Customers,
    string OwnCustomerId);

public static class FilterAlertsHandler
{
    private static readonly string[] Priorities = ["Critical", "High", "Medium", "Low"];

    public static async Task<IResult> Handle(
        ClaimsPrincipal principal,
        SOC2DBContext db,
        CancellationToken cancellationToken,
        string? priority = null,
        string? customerId = null,
        string? customerIds = null,
        string? status = null,
        DateOnly? from = null,
        DateOnly? to = null,
        string? search = null,
        string sortOrder = "newest",
        int page = 1,
        int pageSize = 100)
    {
        var user = await AlertToegang.HaalGebruikerOp(principal, db, cancellationToken);
        if (user is null || !AlertToegang.MagLezen(user))
            return Results.Forbid();
        var ownCustomerId = user.KlantID;
        var beheerder = RechtenMatrix.IsBeheerder(user);

        var errors = new Dictionary<string, string[]>();
        string? normalizedPriority = null;
        string? normalizedStatus = null;
        var selectedCustomerIds = Array.Empty<Guid>();

        if (priority is not null)
        {
            normalizedPriority = Priorities.FirstOrDefault(
                value => string.Equals(value, priority.Trim(), StringComparison.OrdinalIgnoreCase));
            if (normalizedPriority is null)
                errors["priority"] = ["Priority must be Critical, High, Medium, or Low."];
        }

        if (status is not null)
        {
            normalizedStatus = status.Trim().ToLowerInvariant() switch
            {
                "new" or "open" => "New",
                "closed" or "resolved" => "Closed",
                _ => null,
            };
            if (normalizedStatus is null)
                errors["status"] = ["Status must be New or Closed."];
        }

        if (customerId is not null && customerIds is not null)
        {
            errors["customerIds"] = ["Use either customerId or customerIds, not both."];
        }
        else if (customerId is not null)
        {
            if (!Guid.TryParse(customerId, out var parsedCustomerId))
            {
                errors["customerId"] = ["Customer ID must be a valid customer ID."];
            }
            else
            {
                selectedCustomerIds = [parsedCustomerId];
            }
        }
        else if (!string.IsNullOrWhiteSpace(customerIds))
        {
            var parsedCustomerIds = new List<Guid>();
            foreach (var value in customerIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!Guid.TryParse(value, out var parsedCustomerId))
                {
                    errors["customerIds"] = ["Customer IDs must be valid customer IDs separated by commas."];
                    break;
                }

                parsedCustomerIds.Add(parsedCustomerId);
            }

            if (!errors.ContainsKey("customerIds"))
                selectedCustomerIds = parsedCustomerIds.Distinct().ToArray();
        }

        if (from is not null && to is not null && from > to)
            errors["to"] = ["The to date must be on or after the from date."];

        if (search?.Length > 100)
            errors["search"] = ["Search must be 100 characters or fewer."];

        var normalizedSortOrder = sortOrder.Trim().ToLowerInvariant();
        if (normalizedSortOrder is not ("newest" or "oldest" or "priority"))
            errors["sortOrder"] = ["Sort order must be newest, oldest, or priority."];

        if (page < 1)
            errors["page"] = ["Page must be greater than zero."];

        if (pageSize is < 1 or > 100)
            errors["pageSize"] = ["Page size must be between 1 and 100."];

        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        var alerts = db.Alerts.AsNoTracking();
        if (!beheerder)
            alerts = alerts.Where(alert => alert.KlantID == ownCustomerId);

        if (selectedCustomerIds.Length > 0)
            alerts = alerts.Where(alert => selectedCustomerIds.Contains(alert.KlantID));

        if (normalizedPriority is not null)
        {
            var priorityValue = normalizedPriority.ToUpperInvariant();
            alerts = alerts.Where(alert => alert.Severity.ToUpper() == priorityValue);
        }

        if (normalizedStatus == "New")
            alerts = alerts.Where(alert => alert.ClosedTime == null);
        else if (normalizedStatus == "Closed")
            alerts = alerts.Where(alert => alert.ClosedTime != null);

        if (from is not null)
        {
            var fromDateTime = DateTime.SpecifyKind(
                from.Value.ToDateTime(TimeOnly.MinValue),
                DateTimeKind.Utc);
            alerts = alerts.Where(alert => alert.DetectionTime >= fromDateTime);
        }

        if (to is not null && to.Value < DateOnly.MaxValue)
        {
            var toExclusive = DateTime.SpecifyKind(
                to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue),
                DateTimeKind.Utc);
            alerts = alerts.Where(alert => alert.DetectionTime < toExclusive);
        }

        var normalizedSearch = search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(normalizedSearch))
        {
            var searchesForNew = normalizedSearch is "new" or "open";
            var searchesForClosed = normalizedSearch is "closed" or "resolved";
            var hasAlertId = int.TryParse(normalizedSearch, out var alertId);
            var hasCustomerId = Guid.TryParse(normalizedSearch, out var searchedCustomerId);

            alerts = alerts.Where(alert =>
                alert.Event.ToLower().Contains(normalizedSearch)
                || alert.AffectedAsset.ToLower().Contains(normalizedSearch)
                || (alert.SourceIp != null && alert.SourceIp.ToLower().Contains(normalizedSearch))
                || alert.ThreatObservables.Any(observable => observable.Value.ToLower().Contains(normalizedSearch))
                || alert.Severity.ToLower().Contains(normalizedSearch)
                || alert.Klant.naam.ToLower().Contains(normalizedSearch)
                || (searchesForNew && alert.ClosedTime == null)
                || (searchesForClosed && alert.ClosedTime != null)
                || (hasAlertId && alert.AlertID == alertId)
                || (hasCustomerId && alert.KlantID == searchedCustomerId));
        }

        var totalCount = await alerts.CountAsync(cancellationToken);
        var orderedAlerts = normalizedSortOrder switch
        {
            "oldest" => alerts.OrderBy(alert => alert.DetectionTime).ThenBy(alert => alert.AlertID),
            "priority" => alerts
                .OrderBy(alert => alert.Severity == "Critical" ? 0
                    : alert.Severity == "High" ? 1
                    : alert.Severity == "Medium" ? 2 : 3)
                .ThenByDescending(alert => alert.DetectionTime)
                .ThenByDescending(alert => alert.AlertID),
            _ => alerts.OrderByDescending(alert => alert.DetectionTime).ThenByDescending(alert => alert.AlertID),
        };

        var loadedAlerts = await orderedAlerts
            .Include(alert => alert.Klant)
            .Include(alert => alert.ThreatObservables)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = loadedAlerts.Select(alert => new FilteredAlertItem(
            alert.AlertID,
            alert.Event,
            alert.AffectedAsset,
            alert.SourceIp,
            alert.Severity,
            alert.ClosedTime is null ? "New" : "Closed",
            alert.KlantID.ToString(),
            alert.Klant.naam,
            new DateTimeOffset(DateTime.SpecifyKind(alert.DetectionTime, DateTimeKind.Utc)),
            alert.ThreatScore,
            alert.ThreatObservables.Count > 0,
            CurrentThreatStatus(alert.ThreatObservables)))
            .ToArray();

        var customers = await db.Klanten.AsNoTracking()
            .Where(customer => beheerder || customer.KlantID == ownCustomerId)
            .OrderBy(customer => customer.naam)
            .Select(customer => new AlertCustomerOption(customer.KlantID.ToString(), customer.naam))
            .ToArrayAsync(cancellationToken);

        return Results.Ok(new FilteredAlertsResponse(
            page,
            pageSize,
            totalCount,
            items,
            customers,
            ownCustomerId?.ToString() ?? ""));
    }

    private static string? CurrentThreatStatus(ICollection<CoreApi.Domain.AlertThreatObservable> observables)
    {
        if (observables.Count == 0)
            return null;
        if (observables.Any(observable => observable.Status == "Malicious"))
            return "Malicious";
        if (observables.Any(observable => observable.Status is "Pending" or "Processing"))
            return "Pending";
        if (observables.Any(observable => observable.Status == "TimedOut"))
            return "TimedOut";
        if (observables.Any(observable => observable.Status == "RateLimited"))
            return "RateLimited";
        if (observables.Any(observable => observable.Status == "Failed"))
            return "Failed";
        if (observables.All(observable => observable.Status == "Skipped"))
            return "Skipped";
        return "Complete";
    }
}
