import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useRef } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api.ts';
import { EXAMPLES, loadExample } from '../examples.ts';
import { ErrorNote } from './ErrorNote.tsx';

/** Ladda upp en egen fil eller välj ett exempel. Därefter öppnas fakturan. Exempel som redan ligger i listan visas inte. */
export function Upload({ isDemo, registered }: { isDemo: boolean; registered: string[] }) {
  const examples = isDemo ? EXAMPLES.filter((e) => !registered.includes(e.number)) : [];
  const input = useRef<HTMLInputElement>(null);
  const client = useQueryClient();
  const navigate = useNavigate();
  const upload = useMutation({
    mutationFn: async (source: File | string) => api.upload(typeof source === 'string' ? await loadExample(source) : source),
    onSuccess: async ({ id }) => {
      await client.invalidateQueries({ queryKey: ['invoices'] });
      navigate(`/faktura/${id}`);
    },
  });

  return (
    <section className="upload" aria-labelledby="upload-title">
      <h2 id="upload-title">Lägg in en faktura</h2>
      {isDemo && registered.length === 0 && <p>Välj ett exempel. Kvitt kontrollerar det direkt.</p>}
      {examples.length > 0 && (
        <ul className="examples">
          {examples.map((e) => (
            <li key={e.file}>
              <button disabled={upload.isPending} onClick={() => upload.mutate(e.file)}>
                <strong>{e.title}</strong>
                <span>{e.about}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
      <input
        ref={input}
        id="invoice-file"
        className="visually-hidden"
        type="file"
        accept=".xml,application/xml,text/xml"
        onChange={(e) => {
          const file = e.target.files?.[0];
          if (file) upload.mutate(file);
          // Så att samma fil går att välja igen efter ett fel.
          e.target.value = '';
        }}
      />
      <label className={`button${examples.length ? ' plain' : ''}`} htmlFor="invoice-file">{isDemo ? 'Välj en egen e-faktura (XML)' : 'Välj e-faktura (XML)'}</label>
      <ErrorNote error={upload.error} />
    </section>
  );
}
