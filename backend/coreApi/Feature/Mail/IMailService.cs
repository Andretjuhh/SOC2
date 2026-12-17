namespace CoreApi.Features.Mail;

public interface IMailService
{
    Task<bool> VerstuurAsync(string aan, string onderwerp, string htmlBody, CancellationToken ct);
}
