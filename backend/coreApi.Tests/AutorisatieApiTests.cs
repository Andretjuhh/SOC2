using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.CrudAlert.DeleteAlerts;
using CoreApi.Features.Auth;
using CoreApi.Features.Auth.GetMe;
using CoreApi.Features.Cases;
using CoreApi.Features.Gebruikers.Beheer;
using CoreApi.Features.Tickets;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CoreApi.Tests;

// Een echte HTTP-server met een aparte InMemory-database; geen lokale SQL Server nodig.
public sealed class AutorisatieApiTests
{
    [Theory]
    [InlineData("Geen toegang", false, false, false)]
    [InlineData("Klant", true, false, false)]
    [InlineData("SOC-analist", true, true, false)]
    [InlineData("Beheerder", true, true, true)]
    public async Task DirecteApi_ControleertRolEnKlant(string rolNaam, bool lezen, bool schrijven, bool beheer)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var databaseNaam = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<SOC2DBContext>(options => options.UseInMemoryDatabase(databaseNaam));
        builder.Services.AddSOC2Identity(development: true);
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseDeveloperExceptionPage();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAlertEndpoints();
        app.MapTicketEndpoints();
        app.MapCaseEndpoints();
        app.MapGebruikersBeheerEndpoints();
        app.MapGroup("/api/auth").MapGetMeEndpoint();
        app.MapDelete("/api/alerts", DeleteAlertsHandler.Handle).RequireAuthorization();

        Guid gebruikerId;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
            var klant = new Klant { naam = "Eigen klant", isActief = true };
            var andereKlant = new Klant { naam = "Andere klant", isActief = true };
            var gebruiker = new Gebruiker
            {
                Naam = "Test", UserName = "test", NormalizedUserName = "TEST", IsActief = true, Klant = klant,
                Rol = new Rol { Naam = rolNaam,
                    Rechten = RechtenMatrix.VoorRol(rolNaam).Select(naam => new Recht { Naam = naam }).ToList() }
            };
            gebruikerId = gebruiker.Id;
            db.Gebruikers.Add(gebruiker);
            db.Alerts.AddRange(
                new Alert { AlertID = 1, Event = "Eigen alert", Severity = "High", DetectionTime = DateTime.UtcNow, Klant = klant },
                new Alert { AlertID = 2, Event = "Andere alert", Severity = "High", DetectionTime = DateTime.UtcNow, Klant = andereKlant });
            db.Tickets.AddRange(
                new Ticket { TicketID = 1, Titel = "Eigen ticket", Klant = klant, AangemaaktDoor = gebruiker.Id },
                new Ticket { TicketID = 2, Titel = "Ander ticket", Klant = andereKlant, AangemaaktDoor = gebruiker.Id });
            db.Cases.AddRange(
                new Case { CaseID = 1, Titel = "Eigen case", Klant = klant, AangemaaktDoor = gebruiker.Id, Versie = [1] },
                new Case { CaseID = 2, Titel = "Andere case", Klant = andereKlant, AangemaaktDoor = gebruiker.Id, Versie = [1] });
            await db.SaveChangesAsync();
        }

        // Alleen deze testserver kan een sessie maken zonder het afzonderlijk geteste login/MFA-proces.
        app.MapPost("/test/sessie", async (HttpContext context) =>
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, gebruikerId.ToString())], IdentityConstants.ApplicationScheme));
            await context.SignInAsync(IdentityConstants.ApplicationScheme, principal);
            return Results.NoContent();
        });

        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(app.Urls.Single()), Timeout = TimeSpan.FromSeconds(10)
        };
        foreach (var route in new[] { "/api/alerts", "/api/alerts/filtered", "/api/tickets", "/api/cases", "/api/gebruikers" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync("/api/alerts")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/test/sessie", null)).StatusCode);
        var sessie = await client.GetFromJsonAsync<GetMeResponse>("/api/auth/me");
        Assert.Equal(lezen, sessie!.MagDashboard);
        Assert.Equal(beheer, sessie.MagGebruikersBeheren);

        foreach (var route in new[] { "/api/alerts", "/api/alerts/filtered", "/api/alerts/1", "/api/tickets", "/api/tickets/1", "/api/cases", "/api/cases/1" })
        {
            var response = await client.GetAsync(route);
            Assert.True(response.StatusCode == (lezen ? HttpStatusCode.OK : HttpStatusCode.Forbidden),
                $"{route}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }

        foreach (var route in new[] { "/api/gebruikers", "/api/rollen", "/api/klanten" })
            Assert.Equal(beheer ? HttpStatusCode.OK : HttpStatusCode.Forbidden, (await client.GetAsync(route)).StatusCode);

        foreach (var route in new[] { "/api/alerts/2", "/api/tickets/2", "/api/cases/2" })
            Assert.Equal(!lezen ? HttpStatusCode.Forbidden : beheer ? HttpStatusCode.OK : HttpStatusCode.NotFound,
                (await client.GetAsync(route)).StatusCode);

        if (lezen)
        {
            var overzicht = await client.GetFromJsonAsync<CoreApi.Features.Alerts.FilterAlerts.FilteredAlertsResponse>("/api/alerts/filtered");
            Assert.Equal(beheer ? 2 : 1, overzicht!.Items.Count);
            Assert.Equal(beheer ? 2 : 1, overzicht.Customers.Count);
        }

        var ticket = await client.PostAsJsonAsync("/api/tickets", new { titel = "Nieuw ticket", beschrijving = "Test", prioriteit = 0, categorie = 0 });
        Assert.Equal(schrijven ? HttpStatusCode.Created : HttpStatusCode.Forbidden, ticket.StatusCode);
        var rolWijzigen = await client.PutAsJsonAsync($"/api/gebruikers/{Guid.NewGuid()}/rol",
            new { rolId = Guid.Empty, klantId = (Guid?)null });
        Assert.Equal(beheer ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden, rolWijzigen.StatusCode);
        foreach (var caseId in new[] { 1, 2 })
        {
            var gewijzigd = await client.PatchAsJsonAsync($"/api/cases/{caseId}", new { status = 1, versie = new byte[] { 1 } });
            Assert.Equal(!schrijven ? HttpStatusCode.Forbidden : caseId == 1 || beheer ? HttpStatusCode.OK : HttpStatusCode.NotFound,
                gewijzigd.StatusCode);
        }
        if (!beheer)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync("/api/alerts")).StatusCode);
        if (!schrijven)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/alerts/1/claim", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync("/api/cases/1", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync("/api/tickets/1", new { })).StatusCode);
        }
        await app.StopAsync();
    }
}
