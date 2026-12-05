import { useEffect, useState } from 'react';
import { StatusBar } from 'expo-status-bar';
import { getToken, clearSession, type Account } from './src/api';
import LoginScreen from './src/screens/LoginScreen';
import AccountsScreen from './src/screens/AccountsScreen';
import TransferScreen from './src/screens/TransferScreen';

// No router library on purpose: the whole navigation is one `view` string,
// exactly like the web app (src/BankCore.Web/src/App.tsx). Three screens:
// "login" | "accounts" | "transfer".
type View = 'login' | 'accounts' | 'transfer';

export default function App() {
  const [view, setView] = useState<View>('login');
  const [fromAccount, setFromAccount] = useState<Account | null>(null);
  const [checkingSession, setCheckingSession] = useState(true);

  // A saved token means "still signed in" (survives closing the app).
  useEffect(() => {
    getToken().then((token) => {
      if (token) setView('accounts');
      setCheckingSession(false);
    });
  }, []);

  function handleLoggedIn() {
    setView('accounts');
  }

  async function handleSignOut() {
    await clearSession();
    setFromAccount(null);
    setView('login');
  }

  function handleTransfer(account: Account) {
    setFromAccount(account);
    setView('transfer');
  }

  if (checkingSession) return null;

  if (view === 'login') {
    return (
      <>
        <LoginScreen onLoggedIn={handleLoggedIn} />
        <StatusBar style="auto" />
      </>
    );
  }

  if (view === 'transfer' && fromAccount) {
    return (
      <>
        <TransferScreen fromAccount={fromAccount} onDone={() => setView('accounts')} />
        <StatusBar style="auto" />
      </>
    );
  }

  return (
    <>
      <AccountsScreen onTransfer={handleTransfer} onSignOut={handleSignOut} />
      <StatusBar style="auto" />
    </>
  );
}
