using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts.FilterAlerts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CoreApi.Tests;

public sealed class FilterAlertsTests
{
    [Fact]
    public async Task Handle_AppliesCombinedFiltersSearchAndSort()
    {
        await using var db = CreateContext();
        var (principal, customer, otherCustomer) = await SeedAlerts(db);

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            priority: "high",
            customerId: customer.KlantID.ToString(),
            status: "new",
            from: new DateOnly(2026, 11, 22),
            to: new DateOnly(2026, 11, 23),
            search: "suspicious",
            sortOrder: "oldest");

        var response = Assert.IsType<Ok<FilteredAlertsResponse>>(result).Value!;
        Assert.Equal(2, response.TotalCount);
        Assert.Equal(new[] { 2, 1 }, response.Items.Select(alert => alert.Id));
        Assert.All(response.Items, alert => Assert.Equal(customer.KlantID.ToString(), alert.CustomerId));
        Assert.Equal(customer.KlantID.ToString(), response.OwnCustomerId);
        Assert.DoesNotContain(response.Items, alert => alert.CustomerId == otherCustomer.KlantID.ToString());
    }

    [Fact]
    public async Task Handle_ReturnsAlertsAndCustomerOptionsForAllCustomers()
    {
        await using var db = CreateContext();
        var (principal, customer, otherCustomer) = await SeedAlerts(db);

        var allResult = await FilterAlertsHandler.Handle(principal, db, CancellationToken.None);
        var allResponse = Assert.IsType<Ok<FilteredAlertsResponse>>(allResult).Value!;
        Assert.Equal(5, allResponse.TotalCount);
        Assert.Contains(allResponse.Items, alert => alert.CustomerId == customer.KlantID.ToString());
        Assert.Contains(allResponse.Items, alert => alert.CustomerId == otherCustomer.KlantID.ToString());

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            search: "contoso");

        var response = Assert.IsType<Ok<FilteredAlertsResponse>>(result).Value!;
        var alert = Assert.Single(response.Items);
        Assert.Equal(otherCustomer.KlantID.ToString(), alert.CustomerId);
        Assert.Contains(response.Customers, option => option.Id == customer.KlantID.ToString());
        Assert.Contains(response.Customers, option => option.Id == otherCustomer.KlantID.ToString());
        Assert.Equal(customer.KlantID.ToString(), response.OwnCustomerId);
    }

    [Fact]
    public async Task Handle_FiltersByMultipleCustomers()
    {
        await using var db = CreateContext();
        var (principal, customer, otherCustomer) = await SeedAlerts(db);

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            customerIds: $"{customer.KlantID},{otherCustomer.KlantID}");

        var response = Assert.IsType<Ok<FilteredAlertsResponse>>(result).Value!;
        Assert.Equal(5, response.TotalCount);
        Assert.Contains(response.Items, alert => alert.CustomerId == customer.KlantID.ToString());
        Assert.Contains(response.Items, alert => alert.CustomerId == otherCustomer.KlantID.ToString());
    }

    [Fact]
    public async Task Handle_ReturnsEmptyResultsWhenNothingMatches()
    {
        await using var db = CreateContext();
        var (principal, customer, _) = await SeedAlerts(db);

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            customerId: customer.KlantID.ToString(),
            search: "does-not-exist");

        var response = Assert.IsType<Ok<FilteredAlertsResponse>>(result).Value!;
        Assert.Equal(0, response.TotalCount);
        Assert.Empty(response.Items);
    }

    [Theory]
    [InlineData("198.51.100.10", 1)]
    [InlineData("ioc.example", 2)]
    public async Task Handle_SearchesSourceIpAndObservableValues(string search, int expectedAlertId)
    {
        await using var db = CreateContext();
        var (principal, _, _) = await SeedAlerts(db);
        var alert = await db.Alerts.SingleAsync(item => item.AlertID == 1);
        alert.SourceIp = "198.51.100.10";
        db.AlertThreatObservables.Add(new AlertThreatObservable
        {
            AlertId = 2,
            Kind = "Domain",
            Value = "ioc.example",
            Status = "Pending",
        });
        await db.SaveChangesAsync();

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            search: search);

        var response = Assert.IsType<Ok<FilteredAlertsResponse>>(result).Value!;
        var matchingAlert = Assert.Single(response.Items);
        Assert.Equal(expectedAlertId, matchingAlert.Id);
    }

    [Fact]
    public async Task Handle_ReflectsAlertsAddedAfterTheInitialLoad()
    {
        await using var db = CreateContext();
        var (principal, customer, _) = await SeedAlerts(db);

        var initialResult = await FilterAlertsHandler.Handle(principal, db, CancellationToken.None);
        var initialResponse = Assert.IsType<Ok<FilteredAlertsResponse>>(initialResult).Value!;
        Assert.DoesNotContain(initialResponse.Items, alert => alert.Id == 6);

        db.Alerts.Add(CreateAlert(
            6,
            customer,
            "New alert",
            "endpoint-new",
            "Critical",
            new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();

        var refreshedResult = await FilterAlertsHandler.Handle(principal, db, CancellationToken.None);
        var refreshedResponse = Assert.IsType<Ok<FilteredAlertsResponse>>(refreshedResult).Value!;
        Assert.Contains(refreshedResponse.Items, alert => alert.Id == 6);
    }

    [Fact]
    public async Task Handle_SortsByPriorityWhenRequested()
    {
        await using var db = CreateContext();
        var (principal, _, _) = await SeedAlerts(db);

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            sortOrder: "priority");

        var response = Assert.IsType<Ok<FilteredAlertsResponse>>(result).Value!;
        Assert.Equal("High", response.Items[0].Priority);
        Assert.Equal("Low", response.Items[^1].Priority);
    }

    [Fact]
    public async Task Handle_RejectsAnInvalidDateRange()
    {
        await using var db = CreateContext();
        var (principal, _, _) = await SeedAlerts(db);

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            from: new DateOnly(2026, 11, 24),
            to: new DateOnly(2026, 11, 23));

        Assert.Equal(StatusCodes.Status400BadRequest, ((IStatusCodeHttpResult)result).StatusCode);
    }

    [Fact]
    public async Task Handle_RejectsAnInvalidCustomerId()
    {
        await using var db = CreateContext();
        var (principal, _, _) = await SeedAlerts(db);

        var result = await FilterAlertsHandler.Handle(
            principal,
            db,
            CancellationToken.None,
            customerId: "not-a-customer-id");

        Assert.Equal(StatusCodes.Status400BadRequest, ((IStatusCodeHttpResult)result).StatusCode);
    }

    private static SOC2DBContext CreateContext() => new(
        new DbContextOptionsBuilder<SOC2DBContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static async Task<(ClaimsPrincipal Principal, Klant Customer, Klant OtherCustomer)> SeedAlerts(
        SOC2DBContext db)
    {
        var customer = new Klant { naam = "Acme", email = "acme@example.test", isActief = true };
        var otherCustomer = new Klant { naam = "Contoso", email = "contoso@example.test", isActief = true };
        var role = new Rol { Naam = RechtenMatrix.Beheerder,
            Rechten = RechtenMatrix.VoorRol(RechtenMatrix.Beheerder).Select(naam => new Recht { Naam = naam }).ToList() };
        var userName = $"alert-user-{Guid.NewGuid():N}";
        var user = new Gebruiker
        {
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Naam = "Alert test user",
            IsActief = true,
            Klant = customer,
            Rol = role,
        };
        var alerts = new[]
        {
            CreateAlert(1, customer, "Suspicious sign-in", "endpoint-a", "High", new DateTime(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc)),
            CreateAlert(2, customer, "Suspicious process", "endpoint-b", "High", new DateTime(2026, 11, 22, 12, 0, 0, DateTimeKind.Utc)),
            CreateAlert(3, customer, "Suspicious resolved event", "endpoint-c", "High", new DateTime(2026, 11, 23, 13, 0, 0, DateTimeKind.Utc), DateTime.UtcNow),
            CreateAlert(4, customer, "Suspicious low priority", "endpoint-d", "Low", new DateTime(2026, 11, 23, 14, 0, 0, DateTimeKind.Utc)),
            CreateAlert(5, otherCustomer, "Suspicious other tenant", "endpoint-e", "High", new DateTime(2026, 11, 23, 15, 0, 0, DateTimeKind.Utc)),
        };

        db.Klanten.AddRange(customer, otherCustomer);
        db.Rollen.Add(role);
        db.Gebruikers.Add(user);
        db.Alerts.AddRange(alerts);
        await db.SaveChangesAsync();

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())],
            "Test"));

        return (principal, customer, otherCustomer);
    }

    private static Alert CreateAlert(
        int id,
        Klant customer,
        string title,
        string asset,
        string severity,
        DateTime detectedAt,
        DateTime? closedAt = null) => new()
    {
        AlertID = id,
        Event = title,
        AffectedAsset = asset,
        Severity = severity,
        DetectionTime = detectedAt,
        ClosedTime = closedAt,
        Klant = customer,
        KlantID = customer.KlantID,
    };
}
