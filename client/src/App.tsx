import { Navigate, Route, Routes } from 'react-router-dom';
import { ErrorNote } from './components/ErrorNote.tsx';
import { Header } from './components/Header.tsx';
import { InvoicesPage } from './pages/InvoicesPage.tsx';
import { OrdersPage } from './pages/OrdersPage.tsx';
import { StartPage } from './pages/StartPage.tsx';
import { UsersPage } from './pages/UsersPage.tsx';
import { useMe } from './queries.ts';

export function App() {
  const { data: me, error, isPending } = useMe();

  if (isPending) return <p className="loading" role="status">Laddar…</p>;
  if (error) return <main className="page"><ErrorNote error={error} /></main>;
  if (!me) return <StartPage />;

  return (
    <>
      <a className="skip" href="#innehall">Hoppa till innehållet</a>
      <Header me={me} />
      <main id="innehall" tabIndex={-1}>
        <Routes>
          <Route path="/" element={<InvoicesPage me={me} />} />
          <Route path="/faktura/:id" element={<InvoicesPage me={me} />} />
          <Route path="/bestallningar" element={<OrdersPage me={me} />} />
          {me.role === 'Admin' && <Route path="/anvandare" element={<UsersPage />} />}
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
    </>
  );
}
