// Exempelfakturorna hämtas först när någon väljer dem.
const files = import.meta.glob<string>('../../exempel/*.xml', { query: '?raw', import: 'default' });

export const EXAMPLES = [
  { file: 'fel-antal', number: '2027-102', title: 'För många dörrar', about: '12 på fakturan, 10 beställda' },
  { file: 'fel-summa', number: '2027-103', title: 'Fel summa', about: 'Raderna är fel ihopräknade' },
  { file: 'fel-moms', number: '2027-104', title: 'Fel moms', about: 'Momsen är 100 kr för hög' },
  { file: 'okand-bestallning', number: '2027-105', title: 'Okänd beställning', about: 'Numret finns inte hos er' },
  { file: 'korrekt', number: '2027-101', title: 'Allt stämmer', about: 'Går att godkänna direkt' },
] as const;

export const loadExample = (file: string) => files[`../../exempel/${file}.xml`]();
