# Så fungerar webbsidan

En genomgång av koden i `client`, för att kunna förklara den.

## Var ligger vad?

| Fil | Gör |
|---|---|
| `api.ts` | alla anrop till API:et och formen på svaren |
| `queries.ts` | vem som är inloggad, och vad som händer när man byter |
| `pages/` | en fil per sida |
| `components/InvoiceSheet.tsx` | själva fakturan, med felen under raden de gäller |
| `components/Decision.tsx` | godkänna och neka |

## Fyra val som är bra att kunna förklara

**Varför räknar webbsidan inte ut något själv?**
Alla kontroller görs på servern. Webbsidan visar bara svaret. Då finns reglerna på ett ställe, och ingen kan lura dem genom att ändra i webbläsaren.

**Hur vet webbsidan om knappen Godkänn ska visas?**
Servern skickar `canDecide` och `canBeApproved` med fakturan. Webbsidan kan alltså inte tycka annorlunda än servern.

**Vad händer med det man har hämtat när man byter roll?**
Allt hämtas om. Annars skulle den nya personen kunna se det som den förra fick se.

**Varför används TanStack Query?**
Det sköter hämtning, laddning, fel och omhämtning. När en faktura godkänns uppdateras både listan och fakturan.

## Testa dig själv

1. Vad händer på skärmen om någon annan hinner godkänna före dig?
2. Varför flyttas fokus till resultatet när man har godkänt?
3. Hur hamnar ett fel under rätt rad på fakturan? Följ `Line` från `InvoiceChecks.cs` till `InvoiceSheet.tsx`.
