using CoreApi.Data;
using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.CreateAlert;
using CoreApi.Features.Alerts.ListAlerts;
using CoreApi.Features.Alerts.ThreatIntelligence;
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
                new ThreatEnrichmentQueue(),
                new AlertUpdateNotifier(),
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
                         ("Later low alert", "Low", baseTime.AddHours(1)),
                         ("Later medium alert", "Medium", baseTime.AddHours(1)),
                         ("Later high alert", "High", baseTime.AddHours(1)),
                         ("Critical alert", "Critical", baseTime),
                         ("High alert A", "High", baseTime),
                         ("High alert B", "High", baseTime),
                         ("Earlier medium alert", "Medium", baseTime),
                         ("Earlier low alert", "Low", baseTime)
                     })
            {
                var result = await CreateAlertHandler.Handle(
                    new CreateAlertRequest(alert.Item1, alert.Item2, "test-host", alert.Item3),
                    scenario.FirstUser,
                    createDb,
                    new ThreatEnrichmentQueue(),
                    new AlertUpdateNotifier(),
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
        var testAlerts = alerts.Where(alert => alert.Title != "Alert test").ToList();

        Assert.Equal(
            ["P1", "P2", "P2", "P2", "P3", "P3", "P4", "P4"],
            testAlerts.Select(alert => alert.Priority));
        Assert.Equal("P1", testAlerts[0].Priority);
        Assert.Equal("Critical alert", testAlerts[0].Title);

        foreach (var priority in new[] { "P2", "P3", "P4" })
        {
            var deadlines = testAlerts
                .Where(alert => alert.Priority == priority)
                .Select(alert => alert.ApplicableSlaDeadline!.Value)
                .ToArray();

            Assert.Equal(deadlines.OrderBy(deadline => deadline), deadlines);
        }

        Assert.Equal(
            testAlerts.Single(alert => alert.Title == "High alert A").ApplicableSlaDeadline,
            testAlerts.Single(alert => alert.Title == "High alert B").ApplicableSlaDeadline);
    }

    [Fact]
    public async Task ListAlerts_EqualPriorityAndApplicableSla_KeepBothAlertsAtSameDeadline()
    {
        var scenario = await AlertTestDataFactory.CreateAsync(database);
        var detectionTime = new DateTime(2026, 11, 23, 9, 0, 0, DateTimeKind.Utc);
        var sharedDeadline = detectionTime.AddHours(2);

        await using (var setupDb = database.NieuweContext())
        {
            var customerId = await setupDb.Alerts
                .Where(alert => alert.AlertID == scenario.AlertId)
                .Select(alert => alert.KlantID)
                .SingleAsync();

            setupDb.Alerts.AddRange(
                new CoreApi.Domain.Alert
                {
                    Event = "Equal response SLA",
                    Severity = "High",
                    AffectedAsset = "response-host",
                    DetectionTime = detectionTime,
                    ResponseSlaDeadline = sharedDeadline,
                    ResolutionSlaDeadline = sharedDeadline.AddHours(2),
                    KlantID = customerId,
                },
                new CoreApi.Domain.Alert
                {
                    Event = "Equal resolution SLA",
                    Severity = "High",
                    AffectedAsset = "resolution-host",
                    DetectionTime = detectionTime,
                    FirstResponseTime = detectionTime.AddMinutes(15),
                    ResponseSlaDeadline = detectionTime.AddMinutes(10),
                    ResolutionSlaDeadline = sharedDeadline,
                    AssignedUserId = scenario.FirstUserId,
                    KlantID = customerId,
                });
            await setupDb.SaveChangesAsync();
        }

        await using var listDb = database.NieuweContext();
        var listResult = await ListAlertsHandler.Handle(
            null,
            scenario.SecondUser,
            listDb,
            CancellationToken.None);

        var alerts = Assert.IsType<Ok<List<AlertListItemResponse>>>(listResult).Value!;
        var equalSlaAlerts = alerts
            .Where(alert => alert.Title.StartsWith("Equal ", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(2, equalSlaAlerts.Count);
        Assert.All(equalSlaAlerts, alert => Assert.Equal("P2", alert.Priority));
        Assert.All(
            equalSlaAlerts,
            alert => Assert.Equal(new DateTimeOffset(sharedDeadline), alert.ApplicableSlaDeadline));
    }

    [Fact]
    public async Task ListAlerts_AfterAlertIsClosed_RemovesItFromTheNextRefresh()
    {
        var scenario = await AlertTestDataFactory.CreateAsync(database);

        await using (var listDb = database.NieuweContext())
        {
            var initial = Assert.IsType<Ok<List<AlertListItemResponse>>>(
                await ListAlertsHandler.Handle(null, scenario.SecondUser, listDb, CancellationToken.None)).Value!;
            Assert.Contains(initial, alert => alert.AlertId == scenario.AlertId);
        }

        await using (var closeDb = database.NieuweContext())
        {
            var alert = await closeDb.Alerts.SingleAsync(item => item.AlertID == scenario.AlertId);
            alert.ClosedTime = new DateTime(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc);
            await closeDb.SaveChangesAsync();
        }

        await using var refreshDb = database.NieuweContext();
        var refreshed = Assert.IsType<Ok<List<AlertListItemResponse>>>(
            await ListAlertsHandler.Handle(null, scenario.SecondUser, refreshDb, CancellationToken.None)).Value!;

        Assert.DoesNotContain(refreshed, alert => alert.AlertId == scenario.AlertId);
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
