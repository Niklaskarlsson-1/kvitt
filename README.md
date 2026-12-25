# Kvitt

**Betala bara för det ni beställde.** Kvitt tar emot e-fakturor, räknar efter summor och moms, jämför med beställningen och låter rätt person godkänna. Byggt i C# och .NET med React.

**[Prova live på kvitt-ec11.onrender.com](https://kvitt-ec11.onrender.com)**. Första besöket kan ta upp till en minut medan servern startar.

[![CI](https://github.com/Niklaskarlsson-1/kvitt/actions/workflows/ci.yml/badge.svg)](https://github.com/Niklaskarlsson-1/kvitt/actions/workflows/ci.yml)

![En faktura på tolv dörrar, där beställningen gällde tio](docs/bilder/faktura.jpg)

Du behöver inget konto: välj en påhittad faktura, se vad som är fel och byt roll för att godkänna eller neka den.

| Startsida | I mobilen |
|---|---|
| ![Startsidan](docs/bilder/start.jpg) | ![En faktura med fel summa i mobilen](docs/bilder/mobil.jpg) |

## Vad som kontrolleras

| Kontroll | Vid fel |
|---|---|
| Filen är en e-faktura (Peppol BIS Billing 3) med de uppgifter som krävs | stopp |
| Varje rad: antal gånger pris | stopp |
| Radernas summa, summa utan moms, med moms och att betala | stopp |
| Momsen för varje momssats och totalt | stopp |
| Samma faktura finns inte redan | stopp |
| Beställningen finns, med rätt leverantör och valuta | varning |
| Varor, antal och pris stämmer med beställningen | varning |

Det är ett urval av [Peppols regler](https://docs.peppol.eu/poacc/billing/3.0/rules/ubl-tc434/), inte en fullständig kontroll.

## Vem får göra vad

Tre roller: en registrerar, en godkänner och en administrerar. Man kan inte godkänna en faktura som man själv har registrerat, och ett företag kan aldrig se ett annat företags fakturor. Alla händelser sparas i en historik.

## Så är det byggt

| Del | Gör |
|---|---|
| `src/Kvitt.Core` | läser fakturan och kontrollerar den, utan databas eller webb |
| `src/Kvitt.Api` | API, inloggning, roller och databas |
| `client` | webbsidan i React |
| `tests` | regler för sig, och hela API:et mot en riktig PostgreSQL |

Några problem som är lösta:

- **Dubbletter** stoppas av databasen, även när samma faktura laddas upp åtta gånger samtidigt.
- **Två beslut samtidigt:** bara det första gäller.
- **Företag hålls isär** med ett filter på varje databasfråga, så att det inte går att glömma.
- **Skadliga XML-filer** kan inte läsa filer på servern eller fylla minnet.

## Teknik

C# och .NET 10, ASP.NET Core, Entity Framework Core, PostgreSQL, xUnit och Testcontainers. React, TypeScript, Vite, TanStack Query och Vitest. Docker och GitHub Actions.

## Kom igång

Kräver .NET 10, Node 22 och Docker.

```bash
docker compose up -d                 # databasen
dotnet run --project src/Kvitt.Api   # API:et på http://localhost:5113
dotnet test                          # serverns tester, med en egen tillfällig databas
```

I ett annat fönster, i mappen `client`:

```bash
npm install
npm run dev    # webbsidan på http://localhost:5174
npm test       # webbsidans tester
```

## I drift

`Dockerfile` bygger webbsidan och servern till en image, och `render.yaml` beskriver tjänsten på Render. Databasens adress anges i `DATABASE_URL`. Tabellerna skapas när servern startar.

I `exempel/` finns fem påhittade fakturor, en korrekt och fyra med problem. Hur koden fungerar står i [Så fungerar reglerna](docs/Så%20fungerar%20reglerna.md), [Så fungerar API och databas](docs/Så%20fungerar%20API%20och%20databas.md) och [Så fungerar webbsidan](docs/Så%20fungerar%20webbsidan.md).
