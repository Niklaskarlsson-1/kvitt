import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api.ts';
import { ErrorNote } from '../components/ErrorNote.tsx';
import { useSignIn } from '../queries.ts';

export function StartPage() {
  const navigate = useNavigate();
  // En ny demo är tom, så en gammal länk till en faktura skulle inte leda någonstans.
  const demo = useSignIn<void>(() => api.startDemo().then(() => navigate('/')));
  const login = useSignIn(({ email, password }: { email: string; password: string }) => api.login(email, password));
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');

  const onLogin = (e: FormEvent) => {
    e.preventDefault();
    login.mutate({ email, password });
  };

  return (
    <main className="start">
      <div className="start-text">
        <p className="wordmark">Kvitt</p>
        <h1>Betala bara för det ni beställde.</h1>
        <p>Kvitt jämför fakturan med beställningen och räknar efter summor och moms. Sedan godkänner eller nekar rätt person.</p>
        <button className="button big" disabled={demo.isPending} onClick={() => demo.mutate()}>
          {demo.isPending ? 'Startar…' : 'Prova med exempelfakturor'}
        </button>
        <p className="small">Du behöver inget konto. Företagen och fakturorna är påhittade.</p>
        <ErrorNote error={demo.error} />

        <details>
          <summary>Logga in</summary>
          <form onSubmit={onLogin}>
            <label className="field">
              <span>E-post</span>
              <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} />
            </label>
            <label className="field">
              <span>Lösenord</span>
              <input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} />
            </label>
            <button className="button" disabled={login.isPending}>Logga in</button>
            <ErrorNote error={login.error} />
          </form>
        </details>
      </div>

      <figure className="start-sheet">
        <div className="sheet">
          <p className="sheet-title">Påhittade Dörrar AB</p>
          <dl className="excerpt">
            <div><dt>Innerdörr vit 9x21</dt><dd className="marked">12</dd></div>
            <div><dt>Gångjärn</dt><dd>30</dd></div>
            <div><dt>Frakt</dt><dd>1</dd></div>
          </dl>
          <span className="mark warn"><strong>Varning:</strong> Ni beställde 10 dörrar.</span>
        </div>
        <figcaption>Exempel: 4 000 kr för mycket, plus moms</figcaption>
      </figure>
    </main>
  );
}
