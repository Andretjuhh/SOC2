using CoreApi.Features.Mail;

namespace CoreApi.Tests;

public sealed class FakeMailService : IMailService
{
    public List<(string Aan, string Onderwerp, string Body)> Verstuurd { get; } = [];

    public Task<bool> VerstuurAsync(string aan, string onderwerp, string htmlBody, CancellationToken ct)
    {
        Verstuurd.Add((aan, onderwerp, htmlBody));
        return Task.FromResult(true);
    }
}
