using CoreApi.Features.Alerts;
using CoreApi.Features.Alerts.ThreatIntelligence;
using Xunit;

namespace CoreApi.Tests;

public sealed class ThreatIntelligenceTests
{
    [Theory]
    [InlineData("118.25.6.39", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("10.0.0.1", false)]
    [InlineData("192.168.1.20", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("fc00::1", false)]
    [InlineData("2001:4860:4860::8888", true)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("geen-ip", false)]
    public void BronIp_WordtAlsExternGevalideerd(string value, bool expected)
    {
        Assert.Equal(expected, IpAddressValidator.IsValidExternalIpv4OrIpv6(value));
    }

    [Theory]
    [InlineData(0, "Low")]
    [InlineData(19, "Low")]
    [InlineData(20, "Medium")]
    [InlineData(49, "Medium")]
    [InlineData(50, "High")]
    [InlineData(79, "High")]
    [InlineData(80, "Critical")]
    [InlineData(100, "Critical")]
    public void Dreigingsscore_BepaaltPrioriteit(int score, string expected)
    {
        Assert.Equal(expected, ThreatPolicy.ToSeverity(score));
    }

    [Fact]
    public void AbuseIpDbScore_VerhoogtInterneScoreMet100EnBeperktOp100()
    {
        Assert.Equal(100, ThreatPolicy.AddProviderScore(0, 100));
        Assert.Equal(100, ThreatPolicy.AddProviderScore(60, 100));
    }

    [Theory]
    [InlineData("domain", "host.example.com", true)]
    [InlineData("hash", "0123456789abcdef0123456789abcdef", true)]
    [InlineData("sha256", "not-a-hash", false)]
    [InlineData("domain", "localhost", false)]
    public void ObservableWordtPerTypeGevalideerd(string kind, string value, bool expected) =>
        Assert.Equal(expected, ThreatObservableValidator.IsValidValue(kind, value));
}
