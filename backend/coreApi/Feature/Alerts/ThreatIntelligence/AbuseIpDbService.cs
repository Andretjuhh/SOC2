using System.Text.Json;
using Microsoft.Extensions.Options;

namespace CoreApi.Features.Alerts.ThreatIntelligence;

public sealed class AbuseIpDbService(
    HttpClient httpClient,
    IOptions<ThreatIntelligenceOptions> options)
{
    private readonly ThreatIntelligenceOptions _options = options.Value;

    public async Task<ThreatLookupResult?> LookupAsync(
        string ipAddress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException(
                "ThreatIntelligence:ApiKey is not configured. Store the AbuseIPDB key in user secrets or an environment variable.");

        if (httpClient.BaseAddress is null)
            httpClient.BaseAddress = new Uri(_options.BaseUrl);

        httpClient.DefaultRequestHeaders.Remove("Key");
        httpClient.DefaultRequestHeaders.Add("Key", _options.ApiKey);
        httpClient.DefaultRequestHeaders.Accept.Clear();
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        using var response = await httpClient.GetAsync(
            $"check?ipAddress={Uri.EscapeDataString(ipAddress)}&maxAgeInDays={_options.MaxAgeInDays}",
            cancellationToken);

        var rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw ThreatProviderRequestException.FromResponse(response, rawResponse);

        using var document = JsonDocument.Parse(rawResponse);
        var data = document.RootElement.TryGetProperty("data", out var dataElement)
            ? dataElement
            : default;
        int? confidence = null;
        if (data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty("abuseConfidenceScore", out var scoreElement)
            && scoreElement.TryGetInt32(out var score))
            confidence = score;
        if (confidence is null)
            throw new InvalidOperationException("AbuseIPDB returned no abuseConfidenceScore.");

        var verdict = confidence.Value >= ThreatPolicy.MaliciousAt
            ? ThreatObservableStatuses.Malicious
            : confidence.Value == 0
                ? ThreatObservableStatuses.Safe
                : ThreatObservableStatuses.Unknown;
        return new ThreatLookupResult(_options.Provider, verdict, confidence.Value,
            $"https://www.abuseipdb.com/check/{Uri.EscapeDataString(ipAddress)}", [], rawResponse);
    }
}

public sealed record ThreatLookupResult(
    string Provider,
    string Verdict,
    int? ReputationScore,
    string SourceUrl,
    IReadOnlyList<string> ActorAliases,
    string ApiResponse);

public sealed class ThreatProviderRequestException(
    int statusCode,
    string responseBody,
    DateTimeOffset? retryAfterUtc) : HttpRequestException(
        $"Threat Intelligence provider returned HTTP {statusCode}.",
        null,
        (System.Net.HttpStatusCode)statusCode)
{
    public string ResponseBody { get; } = responseBody;
    public DateTimeOffset? RetryAfterUtc { get; } = retryAfterUtc;

    public static ThreatProviderRequestException FromResponse(HttpResponseMessage response, string body)
    {
        var retryAfter = response.Headers.RetryAfter?.Date
            ?? (response.Headers.RetryAfter?.Delta is TimeSpan delta ? DateTimeOffset.UtcNow + delta : null);
        return new ThreatProviderRequestException((int)response.StatusCode, body, retryAfter);
    }
}

public interface IThreatIntelLookup
{
    Task<ThreatLookupResult> LookupAsync(string kind, string value, CancellationToken cancellationToken);
}

public sealed class ThreatIntelligenceLookup(
    AbuseIpDbService abuseIpDb,
    IHttpClientFactory clients,
    IOptions<ThreatIntelligenceOptions> options) : IThreatIntelLookup
{
    private readonly ThreatIntelligenceOptions _options = options.Value;

    public async Task<ThreatLookupResult> LookupAsync(
        string kind,
        string value,
        CancellationToken cancellationToken)
    {
        if (kind == ThreatObservableKinds.IpAddress)
            return await abuseIpDb.LookupAsync(value, cancellationToken)
                ?? throw new InvalidOperationException("AbuseIPDB returned no result.");

        if (kind is not (ThreatObservableKinds.Domain or ThreatObservableKinds.FileHash))
            throw new InvalidOperationException($"Unsupported observable type: {kind}.");
        if (string.IsNullOrWhiteSpace(_options.VirusTotalApiKey))
            throw new InvalidOperationException(
                "ThreatIntelligence:VirusTotalApiKey is not configured for domain and file hash lookups.");

        var endpoint = kind == ThreatObservableKinds.Domain ? "domains" : "files";
        var httpClient = clients.CreateClient("VirusTotal");
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_options.VirusTotalBaseUrl.TrimEnd('/')}/api/v3/{endpoint}/{Uri.EscapeDataString(value)}");
        request.Headers.Add("x-apikey", _options.VirusTotalApiKey);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            var unknownResource = kind == ThreatObservableKinds.Domain ? "domain" : "file";
            return new ThreatLookupResult(
                "VirusTotal",
                ThreatObservableStatuses.Unknown,
                null,
                $"https://www.virustotal.com/gui/{unknownResource}/{Uri.EscapeDataString(value)}",
                [],
                rawResponse);
        }
        if (!response.IsSuccessStatusCode)
            throw ThreatProviderRequestException.FromResponse(response, rawResponse);

        using var document = JsonDocument.Parse(rawResponse);
        var attributes = document.RootElement.GetProperty("data").GetProperty("attributes");
        var stats = attributes.TryGetProperty("last_analysis_stats", out var analysisStats)
            ? analysisStats
            : default;
        var malicious = TryGetInt(stats, "malicious");
        var suspicious = TryGetInt(stats, "suspicious");
        var harmless = TryGetInt(stats, "harmless");
        var undetected = TryGetInt(stats, "undetected");
        var total = malicious + suspicious + harmless + undetected;
        int? reputationScore = total == 0 ? null : (int)Math.Round(malicious * 100d / total);
        var verdict = reputationScore is null
            ? ThreatObservableStatuses.Unknown
            : reputationScore >= ThreatPolicy.MaliciousAt
                ? ThreatObservableStatuses.Malicious
                : reputationScore == 0
                    ? ThreatObservableStatuses.Safe
                    : ThreatObservableStatuses.Unknown;
        var aliases = new List<string>();
        if (attributes.TryGetProperty("names", out var names) && names.ValueKind == JsonValueKind.Array)
            aliases.AddRange(names.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!).Where(name => !string.IsNullOrWhiteSpace(name)));
        if (attributes.TryGetProperty("popular_threat_classification", out var classification)
            && classification.TryGetProperty("suggested_threat_label", out var label)
            && label.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(label.GetString()))
            aliases.Add(label.GetString()!);

        var resource = kind == ThreatObservableKinds.Domain ? "domain" : "file";
        var sourceUrl = $"https://www.virustotal.com/gui/{resource}/{Uri.EscapeDataString(value)}";
        return new ThreatLookupResult("VirusTotal", verdict, reputationScore, sourceUrl,
            aliases.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), rawResponse);
    }

    private static int TryGetInt(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.TryGetInt32(out var result) ? result : 0;
}

public static class ThreatObservableKinds
{
    public const string IpAddress = "ip";
    public const string Domain = "domain";
    public const string FileHash = "hash";
}

public static class ThreatObservableStatuses
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Malicious = "Malicious";
    public const string Safe = "Safe";
    public const string Unknown = "Unknown";
    public const string Skipped = "Skipped";
    public const string TimedOut = "TimedOut";
    public const string RateLimited = "RateLimited";
    public const string Failed = "Failed";
}
