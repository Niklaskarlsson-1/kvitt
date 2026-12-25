import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { api, type NewUser, type Role } from '../api.ts';
import { ErrorNote } from '../components/ErrorNote.tsx';
import { ROLE } from '../format.ts';

const EMPTY: NewUser = { name: '', email: '', password: '', role: 'Registrar' };

export function UsersPage() {
  const client = useQueryClient();
  const { data: users, error } = useQuery({ queryKey: ['users'], queryFn: api.users });
  const [user, setUser] = useState(EMPTY);
  const create = useMutation({
    mutationFn: api.createUser,
    onSuccess: () => {
      setUser(EMPTY);
      return client.invalidateQueries({ queryKey: ['users'] });
    },
  });

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    create.mutate(user);
  };

  return (
    <div className="page">
      <title>Användare – Kvitt</title>
      <h1>Användare</h1>
      <p className="lead">Den som lägger in en faktura kan aldrig godkänna den själv.</p>
      <ErrorNote error={error} />
      <ul className="people">
        {users?.map((u) => (
          <li key={u.id}>
            <strong>{u.name}</strong>
            <span>{ROLE[u.role]}</span>
            <span>{u.email ?? 'Exempelperson'}</span>
          </li>
        ))}
      </ul>
      <form className="form" onSubmit={onSubmit} aria-labelledby="new-user">
        <h2 id="new-user">Lägg till en användare</h2>
        <div className="row">
          <label className="field">
            <span>Namn</span>
            <input required maxLength={100} autoComplete="off" value={user.name} onChange={(e) => setUser({ ...user, name: e.target.value })} />
          </label>
          <label className="field">
            <span>E-post</span>
            <input type="email" required maxLength={200} autoComplete="off" value={user.email} onChange={(e) => setUser({ ...user, email: e.target.value })} />
          </label>
          <label className="field">
            <span>Lösenord, minst 10 tecken</span>
            <input type="password" required minLength={10} maxLength={200} autoComplete="new-password" value={user.password} onChange={(e) => setUser({ ...user, password: e.target.value })} />
          </label>
          <label className="field">
            <span>Uppgift</span>
            <select value={user.role} onChange={(e) => setUser({ ...user, role: e.target.value as Role })}>
              {Object.entries(ROLE).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </label>
        </div>
        <button className="button" disabled={create.isPending}>Lägg till</button>
        {create.isSuccess && <p role="status">Användaren är tillagd.</p>}
        <ErrorNote error={create.error} />
      </form>
    </div>
  );
}
