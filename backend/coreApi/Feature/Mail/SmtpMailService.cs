using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CoreApi.Features.Mail;

public sealed class SmtpMailService(IOptions<SmtpOptions> opties, ILogger<SmtpMailService> logger) : IMailService
{
    public async Task<bool> VerstuurAsync(string aan, string onderwerp, string htmlBody, CancellationToken ct)
    {
        var o = opties.Value;
        try
        {
            var bericht = new MimeMessage();
            bericht.From.Add(MailboxAddress.Parse(o.Van));
            bericht.To.Add(MailboxAddress.Parse(aan));
            bericht.Subject = onderwerp;
            bericht.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

            using var client = new SmtpClient { Timeout = 10_000 };
            var beveiliging = o.GebruikTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
            await client.ConnectAsync(o.Host, o.Port, beveiliging, ct);
            if (!string.IsNullOrEmpty(o.Gebruiker))
                await client.AuthenticateAsync(o.Gebruiker, o.Wachtwoord, ct);
            await client.SendAsync(bericht, ct);
            await client.DisconnectAsync(true, ct);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Mail versturen is mislukt.");
            return false;
        }
    }
}
