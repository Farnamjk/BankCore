import { useEffect, useState } from 'react';
import { formatDate, getTransactions, money, type Transaction } from '../api';

// Every money movement in the bank, newest first.
export default function TransactionsPage() {
  const [transactions, setTransactions] = useState<Transaction[]>([]);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    getTransactions()
      .then((page) => setTransactions(page.items))
      .catch((err: unknown) => setError(err instanceof Error ? err.message : 'Could not load transactions.'))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return <p>Loading transactions…</p>;
  if (error) return <p className="error">{error}</p>;

  return (
    <div>
      <h2>Transactions</h2>
      {transactions.length === 0 ? (
        <p className="muted">No transactions yet.</p>
      ) : (
        <table>
          <thead>
            <tr>
              <th>Date</th>
              <th>Account</th>
              <th>Type</th>
              <th>Description</th>
              <th>Amount</th>
              <th>Balance after</th>
            </tr>
          </thead>
          <tbody>
            {transactions.map((t) => (
              <tr key={t.id}>
                <td>{formatDate(t.createdAt)}</td>
                <td className="mono">{t.accountNumber}</td>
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
