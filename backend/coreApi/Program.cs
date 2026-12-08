using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using CoreApi.Data;
using CoreApi.Features.Auth;
using CoreApi.Features.Auth.DevLogin;
using CoreApi.Features.Gebruikers.SetupMfa;
using CoreApi.Features.Gebruikers.CreateGebruiker;
using CoreApi.Features.Gebruikers.Beheer;
using CoreApi.Features.Klant.CreateKlant;
using CoreApi.Features.Mail;
using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.CrudAlert.DeleteAlerts;
using CoreApi.Features.Cases;
using CoreApi.Features.Tickets;
using Microsoft.EntityFrameworkCore;
using CoreApi.Features.Alerts.ThreatIntelligence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddDbContext<SOC2DBContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddOptions<ThreatIntelligenceOptions>()
    .Bind(builder.Configuration.GetSection(ThreatIntelligenceOptions.SectionName))
    .Validate(options => options.TimeoutSeconds is > 0 and <= 120,
        "ThreatIntelligence:TimeoutSeconds must be between 1 and 120.")
    .ValidateOnStart();
builder.Services.AddHttpClient<AbuseIpDbService>((services, client) =>
    client.Timeout = TimeSpan.FromSeconds(services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ThreatIntelligenceOptions>>().Value.TimeoutSeconds));
builder.Services.AddHttpClient("VirusTotal", (services, client) =>
    client.Timeout = TimeSpan.FromSeconds(services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ThreatIntelligenceOptions>>().Value.TimeoutSeconds));
builder.Services.AddScoped<IThreatIntelLookup, ThreatIntelligenceLookup>();
builder.Services.AddSingleton<IThreatEnrichmentQueue, ThreatEnrichmentQueue>();
builder.Services.AddSingleton<AlertUpdateNotifier>();
builder.Services.AddHostedService<ThreatEnrichmentWorker>();
builder.Services.AddSOC2Identity(builder.Environment.IsDevelopment());
builder.Services.AddScoped<AccountSeeder>();
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<IMailService, SmtpMailService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<MfaChallengeStore>();
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();

// Oude tickets bijwerken: alsnog aan hun alert koppelen (zie AlertKoppeling) en de statusregel
// toepassen (zie TicketRegels). Lukt het niet, dan start de API gewoon.
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
        var gekoppeld = await AlertKoppeling.KoppelOudeTicketsAsync(db);
        if (gekoppeld > 0)
            app.Logger.LogInformation("{Aantal} oude ticket(s) gekoppeld aan hun alert.", gekoppeld);
        await TicketRegels.CorrigeerBestaandeTicketsAsync(db);
    }
    catch (Exception fout)
    {
        app.Logger.LogWarning(fout, "Ticketstatussen konden niet worden gecorrigeerd.");
    }
}

if (args.Contains("--seed") && !app.Environment.IsDevelopment())
    throw new InvalidOperationException("De ontwikkelaccounts mogen alleen in Development worden aangemaakt.");

if (app.Environment.IsDevelopment())
{
    await using (var scope = app.Services.CreateAsyncScope())
    {
        await scope.ServiceProvider.GetRequiredService<AccountSeeder>().SeedAsync();
    }
    app.Logger.LogInformation("Testaccounts gecontroleerd: klant, analist, beheerder.");
    if (args.Contains("--seed")) return;

    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapGroup("/api/dev").WithTags("Development").MapDevLoginEndpoint()
        .RequireRateLimiting("login");
    app.MapGroup("/api/gebruikers").WithTags("Gebruikers").MapCreateGebruikerEndpoint();
    app.MapGroup("/api/gebruikers").WithTags("Gebruikers").MapSetupMfaEndpoint()
        .RequireRateLimiting("login");
    app.MapGroup("/api/klanten").WithTags("Klanten").MapCreateKlantEndpoint();
    app.MapDelete("/api/alerts", DeleteAlertsHandler.Handle)
        .RequireAuthorization()
        .WithName("DeleteAllAlertsForDevelopment")
        .WithTags("Alerts")
        .WithSummary("Delete all alerts from the development database")
        .Produces<int>(200);
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapAuthEndpoints();
app.MapGebruikersBeheerEndpoints();
app.MapTicketEndpoints();
app.MapAlertEndpoints();
app.MapCaseEndpoints();

app.MapGet("/health", () => TypedResults.Ok(new { status = "Healthy" }))
    .WithName("HealthCheck")
    .WithTags("Health");

app.Run();
