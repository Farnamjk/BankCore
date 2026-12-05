import { useState } from 'react';
import { login } from '../api';

// The sign-in page. Demo accounts (seeded by the API on first run):
//   admin@bankcore.local / Admin123!  (Admin — can move money)
//   user@bankcore.local  / User123!   (Customer — read-only)
export default function LoginPage({ onLoggedIn }: { onLoggedIn: () => void }) {
  const [email, setEmail] = useState('admin@bankcore.local');
  const [password, setPassword] = useState('Admin123!');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError('');
    setBusy(true);
    try {
      await login(email, password);
      onLoggedIn();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Login failed.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="card narrow">
      <h2>Sign in to BankCore</h2>
      <p className="muted">Mini core banking demo — accounts, transfers, interest.</p>
      <form onSubmit={handleSubmit}>
        <label>
          Email
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
        </label>
        <label>
          Password
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
        </label>
        {error && <p className="error">{error}</p>}
        <button type="submit" disabled={busy}>
          {busy ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
      <p className="muted small">
        Demo admin: admin@bankcore.local / Admin123!
        <br />
        Demo customer: user@bankcore.local / User123!
      </p>
    </div>
  );
}
