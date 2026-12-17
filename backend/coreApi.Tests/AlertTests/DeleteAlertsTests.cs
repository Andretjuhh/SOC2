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
        var scenario = await AlertTestDataFactory.CreateAsync(database);
        await using (var setupDb = database.NieuweContext())
        {
            var beheerder = await setupDb.Gebruikers.Include(user => user.Rol).ThenInclude(rol => rol.Rechten).SingleAsync(user => user.Id == scenario.FirstUserId);
            beheerder.Rol.Naam = RechtenMatrix.Beheerder;
            beheerder.Rol.Rechten.Add(new Recht { Naam = RechtenMatrix.GebruikersBeheren });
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
                CancellationToken.None, scenario.FirstUser);

            Assert.Equal(2, Assert.IsType<Ok<int>>(result).Value);
        }

        await using var verifyDb = database.NieuweContext();
        Assert.False(await verifyDb.Alerts.AnyAsync());
    }
}
