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
        var options = opties.Value;
        try
        {
            var bericht = new MimeMessage();
            bericht.From.Add(MailboxAddress.Parse(options.Van));
            bericht.To.Add(MailboxAddress.Parse(aan));
            bericht.Subject = onderwerp;
            bericht.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

            using var client = new SmtpClient { Timeout = 10_000 };
            var beveiliging = options.GebruikTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
            await client.ConnectAsync(options.Host, options.Port, beveiliging, ct);
            if (!string.IsNullOrEmpty(options.Gebruiker))
                await client.AuthenticateAsync(options.Gebruiker, options.Wachtwoord, ct);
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
