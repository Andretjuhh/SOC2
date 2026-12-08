# Threat Intelligence voor alerts

## Providers en configuratie

Alertverrijking start na opslag van de alert via een achtergrondqueue. De API-sleutel wordt alleen door de backend gelezen en mag niet in frontendconfiguratie worden gezet.

- IP-adressen worden bij AbuseIPDB gecontroleerd (`GET /api/v2/check`, `ipAddress`, `maxAgeInDays=90`, header `Key`).
- Domeinen en bestandshashes worden bij VirusTotal gecontroleerd (`GET /api/v3/domains/{domain}` of `/files/{hash}`, header `x-apikey`).
- De standaard timeout is 2 seconden en kan worden gewijzigd met `ThreatIntelligence__TimeoutSeconds` (1–120).
- Configureer `ThreatIntelligence__ApiKey` voor AbuseIPDB.
- Configureer `ThreatIntelligence__VirusTotalApiKey` voor domeinen en hashes. Zonder die sleutel wordt de observable als `Failed` geregistreerd; de alert wordt niet geblokkeerd.

De keys moeten als backend environment variables of .NET user-secrets worden aangeleverd. De namen volgen de ASP.NET Core configuratiesyntaxis met dubbele underscores.

## Observable- en oordeelstatussen

De create-API accepteert optioneel `sourceIp`, `observables: [{ "kind": "ip|domain|hash", "value": "..." }]` en dezelfde velden onder `metadata`. Inkomende items mogen `kind` of `type` gebruiken. Een `sourceIp` wordt ook als IP-observable gecontroleerd. De beslissing om te controleren wordt per item gemaakt:

- Ongeldige, interne, lokale of niet-ondersteunde waarden worden opgeslagen als `Skipped`; ze worden niet naar een externe provider gestuurd.
- Een geldige publieke IP, DNS-domeinnaam of 32-, 40- of 64-teken hex-bestandshash wordt `Pending` en asynchroon gecontroleerd.
- Resultaten zijn `Malicious`, `Safe` of `Unknown`. API-problemen zijn `TimedOut`, `RateLimited` of `Failed`.
- Providerresponse, reputatiescore, bronlink, aliassen en controletijd worden per observable opgeslagen. Het API-detail toont status, beschikbare velden, foutreden en `RetryAfterUtc`.
- Een herstart van de backend zet onderbroken `Processing`-items terug naar de queue.

## Score en prioriteit

AbuseIPDB `abuseConfidenceScore` is een confidence-percentage van 0–100. VirusTotal wordt uitgedrukt als het percentage `malicious` engine-resultaten van alle gerapporteerde `malicious`, `suspicious`, `harmless` en `undetected` resultaten. Een percentage van 80 of hoger geldt als `Malicious`; de waarde `> 80%` is dus betekenisvol voor beide gebruikte provider-schalen.

Een schadelijke, nog niet toegepaste observable verhoogt de interne score met de reputatiescore, begrensd op 100. Prioriteitsgrenzen:

- `Critical`: score >= 80
- `High`: score >= 50
- `Medium`: score >= 20
- `Low`: lager dan 20

De verrijking verlaagt nooit een bestaande prioriteit. Een `Safe` of `Unknown` resultaat wijzigt score en prioriteit niet. De unieke alert/type/waarde-combinatie plus `ThreatScoreApplied` voorkomt een dubbele scoreverhoging bij herverwerking. Herpogingen verwerken alleen mislukte observables van dezelfde alert. Een provider-`Retry-After` wordt opgeslagen en een vroegtijdige handmatige herpoging krijgt HTTP 429 met `Retry-After`.

## Updates in de UI

`GET /api/alerts/updates` is een geautoriseerde, klantgebonden Server-Sent Events-stroom. Nieuwe alerts en verrijkingsresultaten publiceren een alert-id. Niet-beheerders krijgen alleen updates van hun eigen klant; beheerders met de bestaande beheerrechten krijgen de updates die zij al mogen inzien. De alertpagina haalt na zo'n event de actuele resultaatpagina met filters en sortering opnieuw op. Daardoor blijven actieve filters behouden en bepaalt de backend de nieuwe positie bij sortering op prioriteit.

De alertdetailroute toont per observable oordeel, score, aliassen, bronlink en tijdstip. Een ontbrekende waarde wordt als `Niet beschikbaar` getoond; mislukte controles tonen een herpoging.
