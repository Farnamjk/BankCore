import { useEffect, useState } from 'react';
import {
  deposit,
  formatDate,
  getAccount,
  getStatement,
  money,
  withdraw,
  type Account,
  type Transaction,
} from '../api';

// One account: balance, deposit/withdraw, and its statement (Dapper report).
export default function AccountDetailPage({ accountId, onBack }: { accountId: number; onBack: () => void }) {
  const [account, setAccount] = useState<Account | null>(null);
  const [statement, setStatement] = useState<Transaction[]>([]);
  const [amount, setAmount] = useState('');
  const [description, setDescription] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  async function load() {
    try {
      const [a, s] = await Promise.all([getAccount(accountId), getStatement(accountId)]);
      setAccount(a);
      setStatement(s);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not load the account.');
    }
  }

  useEffect(() => {
    load();
    // Only runs when the page opens (accountId never changes while mounted).
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  async function handleMove(kind: 'deposit' | 'withdraw') {
    const value = Number(amount);
    if (!value || value <= 0) {
      setError('Enter an amount greater than zero.');
      return;
    }
    setError('');
    setMessage('');
    setBusy(true);
    try {
      const tx =
        kind === 'deposit'
          ? await deposit(accountId, value, description || undefined)
          : await withdraw(accountId, value, description || undefined);
      setMessage(`${kind === 'deposit' ? 'Deposited' : 'Withdrew'} ${money(tx.amount)} — new balance ${money(tx.balanceAfter)}.`);
      setAmount('');
      setDescription('');
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'The movement failed.');
    } finally {
      setBusy(false);
    }
  }

  if (!account) return <p>{error || 'Loading account…'}</p>;

  return (
    <div>
      <button className="link" onClick={onBack}>
        ← Back to accounts
      </button>
      <h2>
        {account.accountNumber} — {account.customerName}
      </h2>
      <p className="balance">
        Balance: <strong>{money(account.balance)}</strong> {account.currency}
        {account.type === 'Savings' && (
          <span className="muted"> · earns {(account.annualInterestRate * 100).toFixed(2)}% per year</span>
        )}
      </p>

      <div className="card">
        <h3>Deposit / Withdraw</h3>
        <div className="row">
          <input
            type="number"
            min="0.01"
            step="0.01"
            placeholder="Amount"
            value={amount}
            onChange={(e) => setAmount(e.target.value)}
          />
          <input
            type="text"
            placeholder="Description (optional)"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </div>
        <div className="row">
          <button onClick={() => handleMove('deposit')} disabled={busy}>
            Deposit
          </button>
          <button onClick={() => handleMove('withdraw')} disabled={busy}>
            Withdraw
          </button>
        </div>
        {message && <p className="success">{message}</p>}
        {error && <p className="error">{error}</p>}
      </div>

      <h3>Statement</h3>
      {statement.length === 0 ? (
        <p className="muted">No movements yet.</p>
      ) : (
        <table>
          <thead>
            <tr>
              <th>Date</th>
              <th>Type</th>
              <th>Description</th>
              <th>Amount</th>
              <th>Balance after</th>
            </tr>
          </thead>
          <tbody>
            {statement.map((t) => (
              <tr key={t.id}>
                <td>{formatDate(t.createdAt)}</td>
                <td>{t.type}</td>
                <td>
                  {t.description}
                  {t.reference && <span className="muted"> ({t.reference})</span>}
                </td>
                <td className={t.type === 'Withdrawal' || t.type === 'TransferOut' ? 'negative' : 'positive'}>
                  {t.type === 'Withdrawal' || t.type === 'TransferOut' ? '−' : '+'}
                  {money(t.amount)}
                </td>
                <td>{money(t.balanceAfter)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}
