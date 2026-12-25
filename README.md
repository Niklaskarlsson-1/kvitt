# Kvitt

Tar emot e-fakturor, kontrollerar att de stämmer och låter rätt person godkänna dem.

> Under uppbyggnad. Inläsningen och kontrollerna är klara. API, databas och webbsida kommer härnäst.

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

## Kör testerna

Kräver .NET 10.

```bash
dotnet test
```

I `exempel/` finns fem påhittade fakturor, en korrekt och fyra med problem. Hur koden fungerar står i [Så fungerar reglerna](docs/Så%20fungerar%20reglerna.md).
