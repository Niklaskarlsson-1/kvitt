# Kvitt

Tar emot e-fakturor, kontrollerar att de stämmer och låter rätt person godkänna dem.

> Under uppbyggnad. Allt går att köra lokalt. Publicering kommer härnäst.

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

## Teknik

C# och .NET 10, ASP.NET Core, Entity Framework Core, PostgreSQL, xUnit och Testcontainers. React, TypeScript, Vite, TanStack Query och Vitest.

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

I `exempel/` finns fem påhittade fakturor, en korrekt och fyra med problem. Hur koden fungerar står i [Så fungerar reglerna](docs/Så%20fungerar%20reglerna.md), [Så fungerar API och databas](docs/Så%20fungerar%20API%20och%20databas.md) och [Så fungerar webbsidan](docs/Så%20fungerar%20webbsidan.md).
