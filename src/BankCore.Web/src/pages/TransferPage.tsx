import { useEffect, useState } from 'react';
import { getAccounts, money, transfer, type Account } from '../api';

// Move money between two accounts. The API posts both legs atomically:
// either both balances change or neither does.
export default function TransferPage({ onDone }: { onDone: () => void }) {
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [fromId, setFromId] = useState('');
  const [toId, setToId] = useState('');
  const [amount, setAmount] = useState('');
  const [description, setDescription] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    getAccounts()
      .then((page) => {
        setAccounts(page.items);
        if (page.items.length >= 2) {
          setFromId(String(page.items[0].id));
          setToId(String(page.items[1].id));
        }
      })
      .catch((err: unknown) => setError(err instanceof Error ? err.message : 'Could not load accounts.'));
  }, []);

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    const value = Number(amount);
    if (!fromId || !toId || !value || value <= 0) {
      setError('Pick two different accounts and an amount greater than zero.');
      return;
    }
    if (fromId === toId) {
      setError('Cannot transfer to the same account.');
      return;
    }
    setError('');
    setMessage('');
    setBusy(true);
    try {
      const result = await transfer(Number(fromId), Number(toId), value, description || undefined);
      setMessage(
        `Transferred ${money(result.debit.amount)} — source is now ${money(result.debit.balanceAfter)}, ` +
          `destination is now ${money(result.credit.balanceAfter)}.`,
      );
      setAmount('');
      setDescription('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'The transfer failed.');
    } finally {
      setBusy(false);
    }
  }

  function label(a: Account): string {
    return `${a.accountNumber} — ${a.customerName} (${money(a.balance)})`;
  }

  return (
    <div className="card narrow">
      <h2>Transfer money</h2>
      <form onSubmit={handleSubmit}>
        <label>
          From
          <select value={fromId} onChange={(e) => setFromId(e.target.value)}>
            {accounts.map((a) => (
              <option key={a.id} value={a.id}>
                {label(a)}
              </option>
            ))}
          </select>
        </label>
        <label>
          To
          <select value={toId} onChange={(e) => setToId(e.target.value)}>
            {accounts.map((a) => (
              <option key={a.id} value={a.id}>
                {label(a)}
              </option>
            ))}
          </select>
        </label>
        <label>
          Amount
          <input type="number" min="0.01" step="0.01" value={amount} onChange={(e) => setAmount(e.target.value)} required />
        </label>
        <label>
          Description (optional)
          <input type="text" value={description} onChange={(e) => setDescription(e.target.value)} />
        </label>
        {error && <p className="error">{error}</p>}
        {message && <p className="success">{message}</p>}
        <button type="submit" disabled={busy}>
          {busy ? 'Transferring…' : 'Transfer'}
        </button>
      </form>
      <p>
        <button className="link" onClick={onDone}>
          ← Back to accounts
        </button>
      </p>
    </div>
  );
}
