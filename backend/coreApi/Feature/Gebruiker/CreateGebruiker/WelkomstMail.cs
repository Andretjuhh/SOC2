using System.Net;

namespace CoreApi.Features.Gebruikers.CreateGebruiker;

public static class WelkomstMail
{
    public const string Onderwerp = "Je SOC2-account";

    public static string Maak(string naam, string gebruikersnaam, string wachtwoord, string mfaSleutel) =>
        $"""
        <p>Hallo {WebUtility.HtmlEncode(naam)},</p>
        <p>Er is een account voor je aangemaakt.</p>
        <p>Gebruikersnaam: <b>{WebUtility.HtmlEncode(gebruikersnaam)}</b><br>
           Wachtwoord: <b>{WebUtility.HtmlEncode(wachtwoord)}</b></p>
        <p><b>MFA activeren</b></p>
        <ol>
          <li>Open je authenticator-app en kies voor handmatig een account toevoegen.</li>
          <li>Vul als naam SOC2 in en als sleutel: <b>{mfaSleutel}</b></li>
          <li>Kies "time-based" als de app daarom vraagt. (Google Authenticator)</li>
          <li>Log in en voer de 6-cijferige code uit de app in.</li>
        </ol>
        """;
}
