using CoreApi.Features.Gebruikers.CreateGebruiker;
using CoreApi.Features.Mail;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Xunit;

namespace CoreApi.Tests;

public sealed class RegistratieMailTests : MfaTestBase
{
    private static CreateGebruikerRequest Verzoek(string email = "patrick@patrick.nl") =>
        new("Patrick Jansen", "patrick", email, Password);

    private Task<IResult> Registreer(IMailService mail, CreateGebruikerRequest? verzoek = null) =>
        CreateGebruikerHandler.Handle(verzoek ?? Verzoek(), db, users, mail, default);

    [Fact]
    public async Task NieuweGebruiker_KrijgtEenMailMetSleutel_EnMfaStaatAan()
    {
        var mail = new FakeMailService();

        var result = await Registreer(mail);

        Assert.True(Assert.IsType<Created<CreateGebruikerResponse>>(result).Value!.MailVerstuurd);
        
        var gebruiker = (await users.FindByNameAsync("patrick"))!;
        var sleutel = await users.GetAuthenticatorKeyAsync(gebruiker);
        var bericht = Assert.Single(mail.Verstuurd);
        
        Assert.Equal("patrick@patrick.nl", bericht.Aan);
        Assert.Equal(WelkomstMail.Onderwerp, bericht.Onderwerp);
        Assert.Contains(sleutel!, bericht.Body);
        Assert.True(await users.GetTwoFactorEnabledAsync(gebruiker));
    }

    [Fact]
    public async Task MailMislukt_AccountBlijftBestaan()
    {
        var result = await Registreer(new MislukteMailService());

        Assert.False(Assert.IsType<Created<CreateGebruikerResponse>>(result).Value!.MailVerstuurd);
        var gebruiker = (await users.FindByNameAsync("patrick"))!;
        
        Assert.True(await users.GetTwoFactorEnabledAsync(gebruiker));
    }

    [Fact]
    public async Task OngeldigVerzoek_VerstuurtGeenMail()
    {
        var mail = new FakeMailService();

        await Registreer(mail, Verzoek(email: "geen-email"));

        Assert.Empty(mail.Verstuurd);
    }

    [Fact]
    public async Task BestaandeGebruikersnaam_VerstuurtGeenTweedeMail()
    {
        var mail = new FakeMailService();
        await Registreer(mail);

        var result = await Registreer(mail);

        Assert.Equal(409, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        Assert.Single(mail.Verstuurd);
    }

    [Theory]
    [InlineData("patrick@patrick.nl")]
    [InlineData("PATRICK@patrick.nl")]
    public async Task BestaandEmailadres_WordtGeweigerd(string email)
    {
        var mail = new FakeMailService();
        await Registreer(mail);

        var result = await Registreer(mail, new("Nieuw Nieuweman", "nieuweman", email, Password));

        Assert.Equal(409, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        Assert.Null(await users.FindByNameAsync("nieuweman"));
        Assert.Single(mail.Verstuurd);
    }

    private sealed class MislukteMailService : IMailService
    {
        public Task<bool> VerstuurAsync(string aan, string onderwerp, string htmlBody, CancellationToken ct) =>
            Task.FromResult(false);
    }
}
