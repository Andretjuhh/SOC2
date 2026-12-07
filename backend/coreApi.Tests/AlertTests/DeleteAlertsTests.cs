using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts.CrudAlert.DeleteAlerts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CoreApi.Tests.AlertTests;

[Collection("Shared database")]
public sealed class DeleteAlertsTests(TicketTestDatabase database)
{
    [Fact]
    public async Task DeleteAlerts_RemovesAlertsAcrossAllCustomers()
    {
        await AlertTestDataFactory.CreateAsync(database);
        await using (var setupDb = database.NieuweContext())
        {
            var otherCustomer = new Klant
            {
                naam = "Other alert customer",
                email = $"{Guid.NewGuid():N}@example.test",
                isActief = true,
            };
            setupDb.Alerts.Add(new Alert
            {
                Event = "Other customer's alert",
                Severity = "Low",
                AffectedAsset = "other-host",
                DetectionTime = DateTime.UtcNow,
                Klant = otherCustomer,
            });
            await setupDb.SaveChangesAsync();
        }

        await using (var deleteDb = database.NieuweContext())
        {
            var result = await DeleteAlertsHandler.Handle(
                deleteDb,
                CancellationToken.None);

            Assert.Equal(2, Assert.IsType<Ok<int>>(result).Value);
        }

        await using var verifyDb = database.NieuweContext();
        Assert.False(await verifyDb.Alerts.AnyAsync());
    }
}
