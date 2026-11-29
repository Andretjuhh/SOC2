using CoreApi.Data;
using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.CreateAlert;
using CoreApi.Features.Alerts.ListAlerts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CoreApi.Tests.AlertTests;

[Collection("Shared database")]
public sealed class AlertListRefreshTests(TicketTestDatabase database)
{
    [Fact]
    public async Task ListAlerts_AfterAlertCreated_IncludesTheNewAlert()
    {
        var scenario = await AlertTestDataFactory.CreateAsync(database);

        await using (var createDb = database.NieuweContext())
        {
            var createResult = await CreateAlertHandler.Handle(
                new CreateAlertRequest(
                    "Newly received test alert",
                    "High",
                    "test-host-2",
                    DateTime.UtcNow),
                scenario.FirstUser,
                createDb,
                CancellationToken.None);

            var created = Assert.IsType<Created<AlertResponse>>(createResult).Value;
            Assert.NotNull(created);
            Assert.Equal("P2", created.Priority);
            Assert.NotNull(created.ResponseSlaDeadline);
            Assert.NotNull(created.ResolutionSlaDeadline);
        }

        await using var listDb = database.NieuweContext();
        var listResult = await ListAlertsHandler.Handle(
            null,
            scenario.SecondUser,
            listDb,
            CancellationToken.None);

        var response = Assert.IsType<Ok<List<AlertListItemResponse>>>(listResult).Value;
        Assert.Contains(response!, alert => alert.Title == "Newly received test alert");
    }

    [Fact]
    public async Task ListAlerts_SortsBySeverityThenEarliestApplicableDeadline()
    {
        var scenario = await AlertTestDataFactory.CreateAsync(database);
        var baseTime = new DateTime(2026, 11, 23, 9, 0, 0, DateTimeKind.Utc);

        await using (var createDb = database.NieuweContext())
        {
            foreach (var alert in new[]
                     {
                         ("Later high alert", "High", baseTime.AddHours(1)),
                         ("Critical alert", "Critical", baseTime),
                         ("Earlier high alert", "High", baseTime)
                     })
            {
                var result = await CreateAlertHandler.Handle(
                    new CreateAlertRequest(alert.Item1, alert.Item2, "test-host", alert.Item3),
                    scenario.FirstUser,
                    createDb,
                    CancellationToken.None);
                Assert.IsType<Created<AlertResponse>>(result);
            }
        }

        await using var listDb = database.NieuweContext();
        var listResult = await ListAlertsHandler.Handle(
            null,
            scenario.SecondUser,
            listDb,
            CancellationToken.None);

        var response = Assert.IsType<Ok<List<AlertListItemResponse>>>(listResult).Value;
        var alerts = response!;
        Assert.Equal(
            ["Critical alert", "Earlier high alert", "Later high alert"],
            alerts.Where(alert => alert.Title != "Alert test")
                .Select(alert => alert.Title));
        Assert.Equal("P1", alerts.Single(alert => alert.Title == "Critical alert").Priority);
    }

    [Fact]
    public async Task ListAlerts_FiltersByStatusAndNeverReturnsClosedAlerts()
    {
        var scenario = await AlertTestDataFactory.CreateAsync(database);

        await using (var db = database.NieuweContext())
        {
            var klantId = await db.Alerts
                .Where(alert => alert.AlertID == scenario.AlertId)
                .Select(alert => alert.KlantID)
                .SingleAsync();

            db.Alerts.AddRange(
                new CoreApi.Domain.Alert
                {
                    Event = "Claimed alert",
                    Severity = "High",
                    AffectedAsset = "claimed-host",
                    DetectionTime = DateTime.UtcNow,
                    KlantID = klantId,
                    AssignedUserId = scenario.FirstUserId,
                    FirstResponseTime = DateTime.UtcNow
                },
                new CoreApi.Domain.Alert
                {
                    Event = "Closed alert",
                    Severity = "Critical",
                    AffectedAsset = "closed-host",
                    DetectionTime = DateTime.UtcNow.AddHours(-1),
                    ClosedTime = DateTime.UtcNow,
                    KlantID = klantId
                });
            await db.SaveChangesAsync();
        }

        await using var listDb = database.NieuweContext();
        var allActive = Assert.IsType<Ok<List<AlertListItemResponse>>>(
            await ListAlertsHandler.Handle(null, scenario.SecondUser, listDb, CancellationToken.None)).Value!;
        Assert.Equal(2, allActive.Count);
        Assert.Contains(allActive, alert => alert.Status == AlertStatus.Open);
        Assert.Contains(allActive, alert => alert.Status == AlertStatus.InProgress);
        Assert.DoesNotContain(allActive, alert => alert.Title == "Closed alert");

        var openOnly = Assert.IsType<Ok<List<AlertListItemResponse>>>(
            await ListAlertsHandler.Handle(AlertStatus.Open, scenario.SecondUser, listDb, CancellationToken.None)).Value!;
        Assert.All(openOnly, alert => Assert.Equal(AlertStatus.Open, alert.Status));

        var inProgressOnly = Assert.IsType<Ok<List<AlertListItemResponse>>>(
            await ListAlertsHandler.Handle(AlertStatus.InProgress, scenario.SecondUser, listDb, CancellationToken.None)).Value!;
        Assert.All(inProgressOnly, alert => Assert.Equal(AlertStatus.InProgress, alert.Status));
        Assert.Contains(inProgressOnly, alert => alert.Title == "Claimed alert");
    }
}
