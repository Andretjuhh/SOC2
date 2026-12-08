using System.Collections.Concurrent;
using System.Security.Claims;
using CoreApi.Data;
using CoreApi.Domain;
using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.CreateAlert;
using CoreApi.Features.Alerts.GetAlert;
using CoreApi.Features.Alerts.CrudAlert.ThreatCheck;
using CoreApi.Features.Alerts.Sla;
using CoreApi.Features.Alerts.ThreatIntelligence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CoreApi.Tests;

public sealed class ThreatEnrichmentIntegrationTests
{
    [Fact]
    public async Task CreateHandler_QueuesEnrichmentAndMixedObservablesAreEvaluatedPerItem()
    {
        var fake = new FakeLookup((kind, value, _) => Task.FromResult(value switch
        {
            "8.8.8.8" => Result("AbuseIPDB", ThreatObservableStatuses.Malicious, 85),
            "safe.example.com" => Result("VirusTotal", ThreatObservableStatuses.Safe, 0),
            _ => Result("VirusTotal", ThreatObservableStatuses.Unknown, null),
        }));
        await using var host = await TestHost.CreateAsync(fake);
        var (customer, user) = await host.AddUserAsync();
        await host.StartWorkerAsync();

        var result = await host.CreateAlertAsync(user, customer.KlantID,
            metadata: new AlertMetadataInput(
                "10.0.0.5",
                [
                    new(ThreatObservableKinds.IpAddress, "8.8.8.8"),
                    new(ThreatObservableKinds.Domain, "safe.example.com"),
                    new(ThreatObservableKinds.FileHash, new string('a', 64)),
                ]));

        Assert.Equal(StatusCodes.Status201Created, ((IStatusCodeHttpResult)result).StatusCode);
        var alert = await host.WaitForAsync(item =>
            item.ThreatObservables.Count == 4
            && item.ThreatObservables.All(observable =>
                observable.Status is not (ThreatObservableStatuses.Pending or ThreatObservableStatuses.Processing)));
        Assert.Equal(85, alert.ThreatScore);
        Assert.Equal("Critical", alert.Severity);
        Assert.Equal("Malicious", alert.ThreatObservables.Single(item => item.Value == "8.8.8.8").Status);
        Assert.Equal("Skipped", alert.ThreatObservables.Single(item => item.Value == "10.0.0.5").Status);
        Assert.Equal("Safe", alert.ThreatObservables.Single(item => item.Value == "safe.example.com").Status);
        Assert.Equal("Unknown", alert.ThreatObservables.Single(item => item.Kind == ThreatObservableKinds.FileHash).Status);
        Assert.DoesNotContain(fake.Calls, call => call.Value == "10.0.0.5");

        await host.Queue.EnqueueAsync(alert.AlertID);
        await Task.Delay(100);
        var repeated = await host.ReadAlertAsync(alert.AlertID);
        Assert.Equal(85, repeated.ThreatScore);
        Assert.Equal(3, fake.Calls.Count);
    }

    [Fact]
    public async Task InternalOrInvalidIpIsSavedButNeverSentToProvider()
    {
        var fake = new FakeLookup((_, _, _) => throw new InvalidOperationException("Provider should not be called."));
        await using var host = await TestHost.CreateAsync(fake);
        var (customer, user) = await host.AddUserAsync();
        await host.StartWorkerAsync();

        var result = await host.CreateAlertAsync(user, customer.KlantID, sourceIp: "127.0.0.1");

        Assert.Equal(StatusCodes.Status201Created, ((IStatusCodeHttpResult)result).StatusCode);
        var alert = await host.WaitForAsync(item => item.ThreatObservables.Any(observable => observable.Value == "127.0.0.1"));
        Assert.Equal("Medium", alert.Severity);
        Assert.Equal(0, alert.ThreatScore);
        Assert.Equal("Skipped", Assert.Single(alert.ThreatObservables).Status);
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task SafeAndUnknownResultsKeepTheOriginalPriority()
    {
        var fake = new FakeLookup((_, value, _) => Task.FromResult(
            Result("VirusTotal",
                value == "safe.example.com" ? ThreatObservableStatuses.Safe : ThreatObservableStatuses.Unknown,
                value == "safe.example.com" ? 0 : null)));
        await using var host = await TestHost.CreateAsync(fake);
        var (customer, user) = await host.AddUserAsync();
        await host.StartWorkerAsync();
        await host.CreateAlertAsync(user, customer.KlantID, observables:
        [
            new(ThreatObservableKinds.Domain, "safe.example.com"),
            new(ThreatObservableKinds.FileHash, new string('b', 64)),
        ]);

        var alert = await host.WaitForAsync(item => item.ThreatObservables.Count == 2
            && item.ThreatObservables.All(observable =>
                observable.Status is ThreatObservableStatuses.Safe or ThreatObservableStatuses.Unknown));

        Assert.Equal("Medium", alert.Severity);
        Assert.Equal(0, alert.ThreatScore);
        Assert.Equal(2, fake.Calls.Count);
    }

    [Fact]
    public async Task TimedOutLookupCanBeRetriedOnceWithoutApplyingTheScoreTwice()
    {
        var calls = 0;
        var fake = new FakeLookup((_, _, _) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
                throw new OperationCanceledException("simulated provider timeout");
            return Task.FromResult(Result("AbuseIPDB", ThreatObservableStatuses.Malicious, 90));
        });
        await using var host = await TestHost.CreateAsync(fake);
        var (customer, user) = await host.AddUserAsync();
        await host.StartWorkerAsync();
        await host.CreateAlertAsync(user, customer.KlantID, sourceIp: "8.8.4.4");
        var timedOut = await host.WaitForObservableStatusAsync("8.8.4.4", ThreatObservableStatuses.TimedOut);
        Assert.Equal("Medium", timedOut.Severity);

        var retry = await host.RetryAsync(user, timedOut.AlertID);
        Assert.Equal(StatusCodes.Status202Accepted, ((IStatusCodeHttpResult)retry).StatusCode);
        var enriched = await host.WaitForObservableStatusAsync("8.8.4.4", ThreatObservableStatuses.Malicious);
        Assert.Equal(90, enriched.ThreatScore);
        Assert.Equal("Critical", enriched.Severity);

        await host.Queue.EnqueueAsync(enriched.AlertID);
        await Task.Delay(100);
        Assert.Equal(90, (await host.ReadAlertAsync(enriched.AlertID)).ThreatScore);
        Assert.Equal(2, fake.Calls.Count);
    }

    [Fact]
    public async Task RateLimitIsRecordedAndRetryAfterIsRespected()
    {
        var fake = new FakeLookup((_, _, _) => throw new ThreatProviderRequestException(
            429, """{"message":"rate limited"}""", DateTimeOffset.UtcNow.AddMinutes(2)));
        await using var host = await TestHost.CreateAsync(fake);
        var (customer, user) = await host.AddUserAsync();
        await host.StartWorkerAsync();
        await host.CreateAlertAsync(user, customer.KlantID, sourceIp: "1.1.1.1");
        var limited = await host.WaitForObservableStatusAsync("1.1.1.1", ThreatObservableStatuses.RateLimited);
        Assert.NotNull(limited.ThreatObservables.Single().ApiResponse);

        var context = new DefaultHttpContext();
        var retry = await host.RetryAsync(user, limited.AlertID, context.Response);
        Assert.Equal(StatusCodes.Status429TooManyRequests, ((IStatusCodeHttpResult)retry).StatusCode);
        Assert.NotEmpty(context.Response.Headers.RetryAfter.ToString());
        Assert.Single(fake.Calls);
    }

    [Fact]
    public async Task OtherCustomerCannotReadOrRetryThreatEnrichment()
    {
        var fake = new FakeLookup((_, _, _) => Task.FromResult(Result("AbuseIPDB", ThreatObservableStatuses.Safe, 0)));
        await using var host = await TestHost.CreateAsync(fake);
        var (customerA, userA) = await host.AddUserAsync();
        var (customerB, userB) = await host.AddUserAsync();
        await host.StartWorkerAsync();
        await host.CreateAlertAsync(userA, customerA.KlantID, sourceIp: "8.8.8.8");
        var alert = await host.WaitForObservableStatusAsync("8.8.8.8", ThreatObservableStatuses.Safe);

        var read = await host.ReadAlertAsync(userB, alert.AlertID);
        var retry = await host.RetryAsync(userB, alert.AlertID);

        Assert.Equal(StatusCodes.Status404NotFound, ((IStatusCodeHttpResult)read).StatusCode);
        Assert.Equal(StatusCodes.Status404NotFound, ((IStatusCodeHttpResult)retry).StatusCode);
        Assert.NotEqual(customerA.KlantID, customerB.KlantID);
    }

    [Fact]
    public async Task RealtimeAlertUpdatesAreScopedToTheCustomer()
    {
        var notifier = new AlertUpdateNotifier();
        using var cancellation = new CancellationTokenSource();
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();
        await using var updatesA = notifier.Subscribe(customerA, cancellation.Token).GetAsyncEnumerator();
        await using var updatesB = notifier.Subscribe(customerB, cancellation.Token).GetAsyncEnumerator();
        var receivedA = updatesA.MoveNextAsync().AsTask();
        var receivedB = updatesB.MoveNextAsync().AsTask();

        notifier.Publish(customerA, 42);

        Assert.True(await receivedA.WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.Equal(42, updatesA.Current.AlertId);
        Assert.NotSame(receivedB, await Task.WhenAny(receivedB, Task.Delay(100)));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await receivedB;
        });
    }

    private static ThreatLookupResult Result(string provider, string verdict, int? score) =>
        new(provider, verdict, score, "https://example.test/indicator", ["actor-one"], """{"data":{"ok":true}}""");

    private sealed class FakeLookup(Func<string, string, CancellationToken, Task<ThreatLookupResult>> handler)
        : IThreatIntelLookup
    {
        public ConcurrentQueue<(string Kind, string Value)> Calls { get; } = new();

        public Task<ThreatLookupResult> LookupAsync(string kind, string value, CancellationToken cancellationToken)
        {
            Calls.Enqueue((kind, value));
            return handler(kind, value, cancellationToken);
        }
    }

    private sealed class TestHost : IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly ThreatEnrichmentWorker _worker;
        private readonly AlertUpdateNotifier _updates;

        private TestHost(ServiceProvider services, ThreatEnrichmentWorker worker)
        {
            _services = services;
            _worker = worker;
            Queue = services.GetRequiredService<IThreatEnrichmentQueue>();
            _updates = services.GetRequiredService<AlertUpdateNotifier>();
        }

        public IThreatEnrichmentQueue Queue { get; }
        public static async Task<TestHost> CreateAsync(IThreatIntelLookup lookup)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            var databaseName = Guid.NewGuid().ToString();
            services.AddDbContext<SOC2DBContext>(options => options.UseInMemoryDatabase(databaseName));
            services.AddSingleton<IThreatEnrichmentQueue, ThreatEnrichmentQueue>();
            services.AddSingleton<AlertUpdateNotifier>();
            services.AddSingleton<IThreatIntelLookup>(lookup);
            var provider = services.BuildServiceProvider();
            var worker = new ThreatEnrichmentWorker(
                provider.GetRequiredService<IThreatEnrichmentQueue>(),
                provider.GetRequiredService<IServiceScopeFactory>(),
                provider.GetRequiredService<AlertUpdateNotifier>(),
                provider.GetRequiredService<ILogger<ThreatEnrichmentWorker>>());
            await Task.CompletedTask;
            return new TestHost(provider, worker);
        }

        public async Task StartWorkerAsync() => await _worker.StartAsync(CancellationToken.None);

        public async Task<(Klant Customer, Gebruiker User)> AddUserAsync()
        {
            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
            var suffix = Guid.NewGuid().ToString("N");
            var customer = new Klant
            {
                naam = "Threat test",
                email = $"{suffix}@example.test",
                isActief = true
            };
            customer.SlaPolicy = SlaPolicyDefaults.CreateFor(customer.KlantID);
            var role = new Rol { Naam = RechtenMatrix.Analist };
            role.Rechten.Add(new Recht { Naam = RechtenMatrix.AlertsLezen });
            role.Rechten.Add(new Recht { Naam = RechtenMatrix.AlertsSchrijven });
            var user = new Gebruiker
            {
                UserName = $"analyst-{suffix}",
                NormalizedUserName = $"ANALYST-{suffix}",
                Naam = "Threat test analyst",
                IsActief = true,
                Klant = customer,
                Rol = role,
            };
            db.Gebruikers.Add(user);
            await db.SaveChangesAsync();
            return (customer, user);
        }

        public async Task<IResult> CreateAlertAsync(
            Gebruiker user,
            Guid customerId,
            string? sourceIp = null,
            IReadOnlyList<ThreatObservableInput>? observables = null,
            AlertMetadataInput? metadata = null)
        {
            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
            var storedUser = await AlertToegang.HaalGebruikerOp(Principal(user.Id), db, CancellationToken.None);
            Assert.NotNull(storedUser);
            Assert.True(AlertToegang.MagSchrijven(storedUser),
                $"Stored role '{storedUser.Rol.Naam}' has rights: {string.Join(',', storedUser.Rol.Rechten.Select(right => right.Naam))}");
            var request = new CreateAlertRequest(
                "Unusual sign-in", "Medium", "test-host", DateTime.UtcNow,
                SourceIp: sourceIp, KlantId: customerId, Observables: observables, Metadata: metadata);
            return await CreateAlertHandler.Handle(
                request,
                Principal(user.Id),
                db,
                Queue,
                _updates,
                CancellationToken.None);
        }

        public async Task<IResult> RetryAsync(Gebruiker user, int alertId, HttpResponse? response = null)
        {
            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
            return await RetryThreatCheckHandler.Handle(
                alertId, Principal(user.Id), db, Queue, _updates,
                response ?? new DefaultHttpContext().Response, CancellationToken.None);
        }

        public async Task<Alert> WaitForObservableStatusAsync(string value, string status) =>
            await WaitForAsync(alert => alert.ThreatObservables.Any(item => item.Value == value && item.Status == status));

        public async Task<Alert> ReadAlertAsync(int alertId)
        {
            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
            return await db.Alerts.Include(item => item.ThreatObservables)
                .SingleAsync(item => item.AlertID == alertId);
        }

        public async Task<IResult> ReadAlertAsync(Gebruiker user, int alertId)
        {
            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
            return await GetAlertHandler.Handle(alertId, Principal(user.Id), db, CancellationToken.None);
        }

        public async Task<Alert> WaitForAlertAsync(string observable) =>
            await WaitForAsync(alert => alert.ThreatObservables.Any(item => item.Value == observable));

        public async Task<Alert> WaitForAsync(Func<Alert, bool> condition)
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                await using var scope = _services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
                var alert = await db.Alerts.Include(item => item.ThreatObservables).FirstOrDefaultAsync();
                if (alert is not null && condition(alert))
                    return alert;
                await Task.Delay(20);
            }
            throw new TimeoutException("Background Threat Intelligence processing did not complete.");
        }

        public async ValueTask DisposeAsync()
        {
            await _worker.StopAsync(CancellationToken.None);
            await _services.DisposeAsync();
        }
    }

    private static ClaimsPrincipal Principal(Guid userId) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
            "Test"));
}
