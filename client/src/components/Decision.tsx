import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import { api, type InvoiceDetail, type Me } from '../api.ts';
import { formatTime } from '../format.ts';
import { useSignIn } from '../queries.ts';
import { ErrorNote } from './ErrorNote.tsx';

/** Godkänn eller neka, eller en förklaring till varför det inte går. */
export function Decision({ detail, me }: { detail: InvoiceDetail; me: Me }) {
  const client = useQueryClient();
  const [rejecting, setRejecting] = useState<boolean | null>(null);
  const result = useRef<HTMLDivElement>(null);
  const [comment, setComment] = useState('');
  const switchRole = useSignIn(api.switchRole);
  const decide = useMutation({
    mutationFn: (reason: string | null) => (reason === null ? api.approve(detail.id) : api.reject(detail.id, reason)),
    // Hämtas om även när det gick fel: någon annan kan ha hunnit före.
    onSettled: () => client.invalidateQueries(),
  });

  // Knappen man tryckte på försvinner. Flytta fokus till resultatet, så att tangentbord och skärmläsare följer med.
  const justDecided = decide.isSuccess && detail.status !== 'Pending';
  useEffect(() => {
    if (justDecided) result.current?.focus();
  }, [justDecided]);

  const onReject = (e: FormEvent) => {
    e.preventDefault();
    decide.mutate(comment);
  };

  if (detail.status !== 'Pending') {
    const last = detail.history[detail.history.length - 1];
    return (
      <div className={`decision decided ${detail.status === 'Approved' ? 'good' : 'bad'}`} role="status" ref={result} tabIndex={-1}>
        <p>
          <strong>{detail.status === 'Approved' ? 'Godkänd' : 'Nekad'}</strong> av {last.user}, {formatTime(last.at)}
        </p>
        {last.comment && <p>{last.comment}</p>}
        <ErrorNote error={decide.error} />
      </div>
    );
  }

  if (!detail.canDecide) {
    return (
      <div className="decision">
        <p>{me.role === 'Registrar' ? 'Nu väntar fakturan på någon som får godkänna den.' : 'Du har registrerat fakturan själv. Därför måste någon annan godkänna den.'}</p>
        {me.isDemo && (
          <button className="button" disabled={switchRole.isPending} onClick={() => switchRole.mutate('Approver')}>
            Fortsätt som Charlie Chef
          </button>
        )}
        <ErrorNote error={switchRole.error} />
      </div>
    );
  }

  return (
    <div className="decision">
      {!detail.canBeApproved && <p>Summorna är fel. Leverantören måste skicka en ny faktura, så den här går bara att neka.</p>}
      {rejecting ? (
        <form onSubmit={onReject}>
          <label className="field">
            <span>Varför nekas fakturan?</span>
            <textarea autoFocus required maxLength={1000} rows={3} value={comment} onChange={(e) => setComment(e.target.value)} />
          </label>
          <div className="buttons">
            <button className="button danger" disabled={decide.isPending || !comment.trim()}>Neka fakturan</button>
            <button className="button plain" type="button" onClick={() => setRejecting(false)}>Avbryt</button>
          </div>
        </form>
      ) : (
        <div className="buttons">
          {detail.canBeApproved && <button className="button" disabled={decide.isPending} onClick={() => decide.mutate(null)}>Godkänn</button>}
          <button className="button danger" autoFocus={rejecting === false} disabled={decide.isPending} onClick={() => setRejecting(true)}>Neka</button>
        </div>
      )}
      <ErrorNote error={decide.error} />
    </div>
  );
}
