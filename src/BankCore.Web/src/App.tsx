import { useState } from 'react';
import './App.css';
import { clearSession, getToken, getUserEmail } from './api';
import LoginPage from './pages/LoginPage';
import AccountsPage from './pages/AccountsPage';
import AccountDetailPage from './pages/AccountDetailPage';
import TransferPage from './pages/TransferPage';
import TransactionsPage from './pages/TransactionsPage';

// No router library on purpose: the whole navigation is one `view` string.
// Views: "accounts" | "account" | "transfer" | "transactions".
type View = 'accounts' | 'account' | 'transfer' | 'transactions';

export default function App() {
  // A saved token means "still signed in" (survives a page reload).
  const [signedIn, setSignedIn] = useState<boolean>(getToken() !== null);
  const [view, setView] = useState<View>('accounts');
  const [openAccountId, setOpenAccountId] = useState<number | null>(null);

  function handleLoggedIn() {
    setSignedIn(true);
    setView('accounts');
  }

  function handleLogout() {
    clearSession();
    setSignedIn(false);
  }

  function openAccount(id: number) {
    setOpenAccountId(id);
    setView('account');
  }

  function goToAccounts() {
    setOpenAccountId(null);
    setView('accounts');
  }

  if (!signedIn) {
    return (
      <div className="app">
        <header>
          <h1>BankCore</h1>
          <p className="muted">Mini core banking — React + ASP.NET Core</p>
        </header>
        <main>
          <LoginPage onLoggedIn={handleLoggedIn} />
        </main>
      </div>
    );
  }

  return (
    <div className="app">
      <header>
        <h1>BankCore</h1>
        <nav>
          <button className={view === 'accounts' || view === 'account' ? 'active' : ''} onClick={goToAccounts}>
            Accounts
          </button>
          <button className={view === 'transfer' ? 'active' : ''} onClick={() => setView('transfer')}>
            Transfer
          </button>
          <button className={view === 'transactions' ? 'active' : ''} onClick={() => setView('transactions')}>
            Transactions
          </button>
          <span className="spacer" />
          <span className="muted small">{getUserEmail()}</span>
          <button onClick={handleLogout}>Sign out</button>
        </nav>
      </header>
      <main>
        {view === 'accounts' && <AccountsPage onOpenAccount={openAccount} />}
        {view === 'account' && openAccountId !== null && (
          <AccountDetailPage accountId={openAccountId} onBack={goToAccounts} />
        )}
        {view === 'transfer' && <TransferPage onDone={goToAccounts} />}
        {view === 'transactions' && <TransactionsPage />}
      </main>
      <footer className="muted small">BankCore demo — API at http://localhost:5000</footer>
    </div>
  );
}
