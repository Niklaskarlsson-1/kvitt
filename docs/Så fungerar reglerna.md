# Så fungerar reglerna

En genomgång av koden i `src/Kvitt.Core`, för att kunna förklara den.

## Vägen genom koden

1. `InvoiceReader` läser XML-filen och gör om den till en `Invoice`.
2. `InvoiceChecks` går igenom fakturan och ger en lista med `Finding`: fel eller varningar.
3. Finns det minst ett fel går fakturan inte att godkänna. Vid varningar bestämmer en människa.

Koden känner inte till någon databas eller webbsida. Därför går den att testa på under en sekund.

## Fyra val som är bra att kunna förklara

**Varför `decimal` för pengar?**
Vanliga decimaltal i datorn är inte exakta. I JavaScript blir `0.1 + 0.2` lika med `0.30000000000000004`. Med `decimal` blir det exakt 0,3. Annars kan en korrekt faktura se fel ut på ett öre.

**Varför skilja på fel och varning?**
En summa som är fel uträknad är alltid fel. Men 12 dörrar i stället för 10 kan vara en överenskommelse. Det vet bara en människa.

**Varför får momsen skilja upp till en krona?**
Leverantörer avrundar olika. Peppols egna regler tillåter det. Utan marginalen hade riktiga fakturor stoppats.

**Vad kan gå fel när man läser en fil från någon annan?**
En XML-fil kan innehålla en instruktion som säger "hämta den här filen från servern". Det kallas XXE. `InvoiceReader` stänger av det och begränsar storleken. Ett test försöker göra attacken.

## C# om man kan TypeScript

| C# | Ungefär samma i TypeScript |
|---|---|
| `record InvoiceLine(string Name, decimal Amount)` | en `type` med skrivskyddade fält |
| `lines.Sum(l => l.Amount)` | `lines.reduce((s, l) => s + l.amount, 0)` |
| `lines.Select(…)`, `lines.Where(…)` | `lines.map(…)`, `lines.filter(…)` |
| `string?` | `string \| null` |
| `invoice with { Number = "2" }` | `{ ...invoice, number: "2" }` |
| `yield return` | `yield` i en generator |

## Testa dig själv

1. Vad händer om fakturan har rätt summa, men en rad har fel belopp? Vilken kontroll hittar det?
2. Varför jämförs antalet per vara och inte per rad?
3. Varför ligger reglerna i ett eget projekt?

## Begränsningar

- Ett urval av Peppols regler. Fakturan är inte fullständigt granskad enligt Peppol.
- Kreditfakturor stöds inte än.
- Delas en beställning upp på flera fakturor får varje faktura en varning om antalet.
