import { Link, NavLink, useNavigate } from 'react-router-dom';
import { api, type Me, type Role } from '../api.ts';
import { ROLE } from '../format.ts';
import { useSignIn } from '../queries.ts';
import { ErrorNote } from './ErrorNote.tsx';

export function Header({ me }: { me: Me }) {
  const switchRole = useSignIn(api.switchRole);
  const navigate = useNavigate();
  const logout = useSignIn<void>(() => api.logout().then(() => navigate('/')));

  return (
    <header className="header">
      <Link className="wordmark" to="/">Kvitt</Link>
      <nav aria-label="Huvudmeny">
        <NavLink to="/" className={({ isActive }) => (isActive || location.pathname.startsWith('/faktura') ? 'active' : '')}>Fakturor</NavLink>
        <NavLink to="/bestallningar">Beställningar</NavLink>
        {me.role === 'Admin' && <NavLink to="/anvandare">Användare</NavLink>}
      </nav>
      <div className="who">
        {me.isDemo ? (
          <label>
            <span>Prova som</span>
            <select value={me.role} disabled={switchRole.isPending} onChange={(e) => switchRole.mutate(e.target.value as Role)}>
              {(['Registrar', 'Approver', 'Admin'] as const).map((role) => <option key={role} value={role}>{ROLE[role].toLowerCase()}</option>)}
            </select>
          </label>
        ) : (
          <span>{me.name}, {me.company}</span>
        )}
        <button className="link" onClick={() => logout.mutate()} disabled={logout.isPending}>{me.isDemo ? 'Avsluta' : 'Logga ut'}</button>
      </div>
      <ErrorNote error={switchRole.error ?? logout.error} />
    </header>
  );
}
