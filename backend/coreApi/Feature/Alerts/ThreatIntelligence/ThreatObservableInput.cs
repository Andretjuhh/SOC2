using System.Net;
using System.Net.Sockets;
using CoreApi.Domain;

namespace CoreApi.Features.Alerts.ThreatIntelligence;

public sealed record ThreatObservableInput(string? Kind, string Value)
{
    public string? Type { get; init; }
    public string EffectiveKind => string.IsNullOrWhiteSpace(Kind) ? Type ?? string.Empty : Kind;
}

public static class ThreatObservableValidator
{
    public static AlertThreatObservable CreateResult(int alertId, string kind, string value)
    {
        var normalizedKind = NormalizeKind(kind);
        var normalizedValue = value.Trim();
        var valid = normalizedKind switch
        {
            ThreatObservableKinds.IpAddress =>
                IpAddressValidator.IsValidExternalIpv4OrIpv6(normalizedValue),
            ThreatObservableKinds.Domain => IsExternalDomain(normalizedValue),
            ThreatObservableKinds.FileHash => IsFileHash(normalizedValue),
            _ => false,
        };
        var isInternalIp = normalizedKind == ThreatObservableKinds.IpAddress
            && IPAddress.TryParse(normalizedValue, out _)
            && !IpAddressValidator.IsValidExternalIpv4OrIpv6(normalizedValue);

        return new AlertThreatObservable
        {
            AlertId = alertId,
            Kind = normalizedKind,
            Value = normalizedValue,
            Status = valid ? ThreatObservableStatuses.Pending : ThreatObservableStatuses.Skipped,
            ErrorMessage = valid ? null : isInternalIp
                ? "Intern of niet-publiek IP-adres; externe controle overgeslagen."
                : "Ongeldige of niet-ondersteunde observable; externe controle overgeslagen.",
        };
    }

    public static bool IsValidValue(string kind, string value) =>
        CreateResult(0, kind, value).Status == ThreatObservableStatuses.Pending;

    public static string NormalizeKind(string kind) =>
        kind.Trim().ToLowerInvariant() switch
        {
            "ip" or "ipaddress" or "ip_address" or "ipv4" or "ipv6" => ThreatObservableKinds.IpAddress,
            "domain" or "hostname" or "fqdn" => ThreatObservableKinds.Domain,
            "hash" or "filehash" or "file_hash" or "file-hash" or "md5" or "sha1" or "sha256"
                => ThreatObservableKinds.FileHash,
            var other => other,
        };

    private static bool IsExternalDomain(string value)
    {
        if (value.Length is < 4 or > 253
            || value.Contains("://", StringComparison.Ordinal)
            || value.Contains('/')
            || value.Contains(':')
            || value.EndsWith('.'))
            return false;

        var hostType = Uri.CheckHostName(value);
        var lower = value.ToLowerInvariant();
        return hostType == UriHostNameType.Dns
            && value.Contains('.')
            && lower != "localhost"
            && !lower.EndsWith(".localhost", StringComparison.Ordinal)
            && !lower.EndsWith(".local", StringComparison.Ordinal)
            && !lower.EndsWith(".internal", StringComparison.Ordinal)
            && !IPAddress.TryParse(value, out _);
    }

    private static bool IsFileHash(string value) =>
        value.Length is 32 or 40 or 64
        && value.All(character => Uri.IsHexDigit(character));
}
