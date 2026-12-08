using CoreApi.Data;
using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.CrudAlert.ClaimAlert;
using CoreApi.Features.Alerts.ListAlerts;
using CoreApi.Features.Alerts.ThreatIntelligence;
using Microsoft.AspNetCore.Http.HttpResults;
using Xunit;

namespace CoreApi.Tests.AlertTests;

[Collection("Shared database")]
public sealed class AlertOwnerUpdateTests(TicketTestDatabase database)
{
    [Fact]
    public async Task ClaimAlert_ReturnsTheNewOwnerImmediately()
    {
        var scenario = await AlertTestDataFactory.CreateAsync(database);
        var updates = new AlertUpdateNotifier();
        using var cancellation = new CancellationTokenSource();
        await using var subscription = updates.Subscribe(scenario.CustomerId, cancellation.Token).GetAsyncEnumerator();
        var updateTask = subscription.MoveNextAsync().AsTask();

        await using var db = database.NieuweContext();
        var result = await ClaimAlertHandler.Handle(
            scenario.AlertId,
            scenario.FirstUser,
            db,
            updates,
            CancellationToken.None);

        var response = Assert.IsType<Ok<AlertListItemResponse>>(result).Value;
        Assert.NotNull(response);
        Assert.Equal("First analyst", response.Owner);
        Assert.True(response.ClaimedByYou);
        Assert.NotNull(response.FirstResponseTime);
        Assert.True(await updateTask.WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.Equal(scenario.AlertId, subscription.Current.AlertId);

        var storedAlert = await db.Alerts.FindAsync(scenario.AlertId);
        Assert.NotNull(storedAlert?.FirstResponseTime);
    }

    [Fact]
    public async Task ListAlerts_AfterClaim_ReturnsTheUpdatedOwnerOnNextRefresh()
    {
        var scenario = await AlertTestDataFactory.CreateAsync(database);

        await using (var claimDb = database.NieuweContext())
        {
            var claimResult = await ClaimAlertHandler.Handle(
                scenario.AlertId,
                scenario.FirstUser,
                claimDb,
                new AlertUpdateNotifier(),
                CancellationToken.None);
            Assert.IsType<Ok<AlertListItemResponse>>(claimResult);
        }

        await using var listDb = database.NieuweContext();
        var listResult = await ListAlertsHandler.Handle(
            null,
            scenario.SecondUser,
            listDb,
            CancellationToken.None);

        var response = Assert.IsType<Ok<List<AlertListItemResponse>>>(listResult).Value;
        var alert = Assert.Single(response!);
        Assert.Equal("First analyst", alert.Owner);
        Assert.False(alert.ClaimedByYou);
    }
}
