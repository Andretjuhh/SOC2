namespace CoreApi.Features.Mail;

public sealed class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool GebruikTls { get; set; } = true;
    public string Gebruiker { get; set; } = "";
    public string Wachtwoord { get; set; } = "";
    public string Van { get; set; } = "";
}
