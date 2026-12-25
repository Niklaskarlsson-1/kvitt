# Så fungerar API och databas

En genomgång av koden i `src/Kvitt.Api`, för att kunna förklara den.

## Vad händer när någon laddar upp en faktura?

1. Kakan visar vem personen är, vilket företag det gäller och vilken roll personen har.
2. Rollen kontrolleras. Den som bara godkänner får nej (403).
3. Filen läses, högst 1 MB. Går den inte att läsa blir svaret 422 med en förklaring.
4. Beställningen hämtas och reglerna i `Kvitt.Core` körs.
5. Fakturan, det som hittades och en rad i historiken sparas tillsammans.
6. Finns fakturan redan säger databasen nej, och svaret blir 409.

## Fem val som är bra att kunna förklara

**Hur vet du att ett företag inte ser ett annats fakturor?**
Varje fråga till databasen får automatiskt ett filter på företaget (`KvittDb`). Det gäller även om någon glömmer att skriva det. Ett test försöker läsa och godkänna ett annat företags faktura och får 404.

**Varför får man inte godkänna sin egen faktura?**
Annars kan en person ensam lägga in en falsk faktura och få den betald. Regeln finns i API:et. Att bara gömma knappen räcker inte, för vem som helst kan anropa API:et direkt.

**Vad händer om två personer laddar upp samma faktura samtidigt?**
Att först leta efter en dubblett och sedan spara räcker inte, för båda kan leta innan någon har sparat. Därför har databasen ett unikt index. Ett test laddar upp samma faktura åtta gånger samtidigt, och en sparas.

**Vad händer om en chef godkänner medan en annan nekar?**
Ändringen görs bara om fakturan fortfarande väntar. Databasen släpper igenom den första. Den andra får svaret att fakturan redan är avgjord.

**Varför sparas filen och inte alla rader?**
Filen är originalet. Raderna läses från den när fakturan visas, så de kan aldrig skilja sig från det leverantören skickade.

## Roller

| | Registrerar | Godkänner | Administratör |
|---|---|---|---|
| Se fakturor och beställningar | ja | ja | ja |
| Ladda upp fakturor | ja | nej | ja |
| Godkänna och neka | nej | ja | ja, men inte sina egna |
| Lägga till beställningar och användare | nej | nej | ja |

## Demon

Varje besökare får ett eget exempelföretag med tre personer och kan byta mellan dem. Personerna har inget lösenord. Rollbytet fungerar bara i demoföretag. Gamla demoföretag tas bort när någon startar en ny demo efter ett dygn. En demo rymmer 20 fakturor.

## Ord att kunna

| Ord | Betyder |
|---|---|
| Entity Framework Core | översätter C# till SQL, ungefär som Prisma |
| Migration | en ändring av databasens tabeller, sparad som kod |
| Minimal API | adresser och funktioner i .NET, ungefär som Express |
| Dependency injection | funktionen får det den behöver, till exempel databasen, i stället för att skapa det själv |
| Transaktion | flera ändringar som sparas tillsammans, eller inte alls |

## Testa dig själv

1. Var kontrolleras det att en faktura med fel summa inte kan godkännas?
2. Varför kan en nekad faktura laddas upp igen med samma nummer?
3. Varför kör testerna mot en riktig PostgreSQL och inte en låtsasdatabas?

## Vad är annorlunda i drift?

- **Ett paket.** `Dockerfile` bygger webbsidan och servern till en image. Servern skickar ut både webbsidan och API:et, så de har samma adress.
- **Inloggningen överlever en omstart.** Kakan skyddas av nycklar. De sparas i databasen, annars skulle alla loggas ut varje gång Render startar om servern.
- **Begränsning per besökare.** På Render kommer alla anrop från Renders egen adress. Besökarens riktiga adress läses därför ur ett sidhuvud, men bara när `ClientIpHeader` är satt. Annars kan vem som helst hitta på en adress.
- **Skyddande rubriker.** `WebPage.cs` säger åt webbläsaren att bara köra sidans egna filer och att aldrig spara svar från API:et.
