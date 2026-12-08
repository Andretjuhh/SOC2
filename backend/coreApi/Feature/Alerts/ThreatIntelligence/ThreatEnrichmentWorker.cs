using System.Text.Json;
using CoreApi.Data;
using CoreApi.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.ThreatIntelligence;

public sealed class ThreatEnrichmentWorker(
    IThreatEnrichmentQueue queue,
    IServiceScopeFactory scopeFactory,
    AlertUpdateNotifier updates,
    ILogger<ThreatEnrichmentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RecoverPendingWorkAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            int alertId;
            try
            {
                alertId = await queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await ProcessAlertAsync(alertId, stoppingToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Threat Intelligence verwerking mislukt voor alert {AlertId}.", alertId);
            }
        }
    }

    private async Task RecoverPendingWorkAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
        var interrupted = await db.AlertThreatObservables
            .Where(item => item.Status == ThreatObservableStatuses.Processing)
            .ToListAsync(cancellationToken);
        foreach (var observable in interrupted)
            observable.Status = ThreatObservableStatuses.Pending;
        if (interrupted.Count > 0)
            await db.SaveChangesAsync(cancellationToken);

        var alertIds = await db.AlertThreatObservables
            .Where(item => item.Status == ThreatObservableStatuses.Pending)
            .Select(item => item.AlertId)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        foreach (var alertId in alertIds)
            await queue.EnqueueAsync(alertId, cancellationToken);
    }

    private async Task ProcessAlertAsync(int alertId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SOC2DBContext>();
        var lookup = scope.ServiceProvider.GetRequiredService<IThreatIntelLookup>();
        var alert = await db.Alerts.Include(item => item.ThreatObservables)
            .SingleOrDefaultAsync(item => item.AlertID == alertId, cancellationToken);
        if (alert is null)
            return;

        foreach (var observable in alert.ThreatObservables
                     .Where(item => item.Status == ThreatObservableStatuses.Pending))
        {
            observable.Status = ThreatObservableStatuses.Processing;
            await db.SaveChangesAsync(cancellationToken);

            try
            {
                var result = await lookup.LookupAsync(observable.Kind, observable.Value, cancellationToken);
                observable.Provider = result.Provider;
                observable.Status = result.Verdict;
                observable.ReputationScore = result.ReputationScore;
                observable.SourceUrl = result.SourceUrl;
                observable.ActorAliasesJson = JsonSerializer.Serialize(result.ActorAliases);
                observable.ApiResponse = result.ApiResponse;
                observable.CheckedAt = DateTime.UtcNow;
                observable.ErrorMessage = null;
                observable.RetryAfterUtc = null;

                if (result.Verdict == ThreatObservableStatuses.Malicious && !observable.ThreatScoreApplied)
                {
                    var score = Math.Clamp(result.ReputationScore ?? 0, 0, 100);
                    alert.ThreatScore = ThreatPolicy.AddProviderScore(alert.ThreatScore, score);
                    alert.Severity = ThreatPolicy.RaiseSeverity(alert.Severity, ThreatPolicy.ToSeverity(alert.ThreatScore));
                    observable.ThreatScoreApplied = true;
                    alert.ThreatProvider = result.Provider;
                    alert.ThreatProviderConfidenceScore = score;
                    alert.ThreatCheckedAt = observable.CheckedAt;
                }

                logger.LogInformation(
                    "Threat Intelligence {Verdict} voor {Kind} {Value} op alert {AlertId}.",
                    observable.Status, observable.Kind, observable.Value, alertId);
            }
            catch (ThreatProviderRequestException exception) when ((int?)exception.StatusCode == 429)
            {
                observable.Status = ThreatObservableStatuses.RateLimited;
                observable.Provider = ProviderName(observable.Kind);
                observable.ApiResponse = exception.ResponseBody;
                observable.CheckedAt = DateTime.UtcNow;
                observable.RetryAfterUtc = exception.RetryAfterUtc?.UtcDateTime;
                observable.ErrorMessage = "Aanvraaglimiet bereikt.";
                logger.LogWarning("Threat Intelligence rate limit voor alert {AlertId}, observable {Observable}.", alertId, observable.Value);
            }
            catch (ThreatProviderRequestException exception)
            {
                observable.Status = ThreatObservableStatuses.Failed;
                observable.Provider = ProviderName(observable.Kind);
                observable.ApiResponse = exception.ResponseBody;
                observable.CheckedAt = DateTime.UtcNow;
                observable.ErrorMessage = $"Provider gaf HTTP {(int?)exception.StatusCode}.";
                logger.LogWarning(exception, "Threat Intelligence API-fout voor alert {AlertId}.", alertId);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                observable.Status = ThreatObservableStatuses.TimedOut;
                observable.Provider = ProviderName(observable.Kind);
                observable.CheckedAt = DateTime.UtcNow;
                observable.ErrorMessage = "Threat Intelligence-aanvraag is verlopen.";
                logger.LogWarning("Threat Intelligence-time-out voor alert {AlertId}, observable {Observable}.", alertId, observable.Value);
            }
            catch (Exception exception)
            {
                observable.Status = ThreatObservableStatuses.Failed;
                observable.Provider = ProviderName(observable.Kind);
                observable.CheckedAt = DateTime.UtcNow;
                observable.ErrorMessage = exception.Message;
                logger.LogError(exception, "Threat Intelligence-verrijking mislukt voor alert {AlertId}.", alertId);
            }

            await db.SaveChangesAsync(cancellationToken);
            updates.Publish(alert.KlantID, alert.AlertID);
        }
    }

    private static string ProviderName(string kind) =>
        kind == ThreatObservableKinds.IpAddress ? "AbuseIPDB" : "VirusTotal";
}
