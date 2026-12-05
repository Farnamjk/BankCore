import { useEffect, useState } from 'react';
import { getAccounts, getSummary, money, type Account, type BankSummary } from '../api';

// The home page: every account in the bank + bank-wide totals.
export default function AccountsPage({ onOpenAccount }: { onOpenAccount: (id: number) => void }) {
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [summary, setSummary] = useState<BankSummary | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    async function load() {
      try {
        const [page, sum] = await Promise.all([getAccounts(), getSummary()]);
        setAccounts(page.items);
        setSummary(sum);
      } catch (err) {
        setError(err instanceof Error ? err.message : 'Could not load accounts.');
      } finally {
        setLoading(false);
      }
    }
    load();
  }, []);

  if (loading) return <p>Loading accounts…</p>;
  if (error) return <p className="error">{error}</p>;

  return (
    <div>
      {summary && (
        <div className="stats">
          <div className="stat">
            <span>Total balance</span>
            <strong>{money(summary.totalBalance)}</strong>
          </div>
          <div className="stat">
            <span>Accounts</span>
            <strong>{summary.totalAccounts}</strong>
          </div>
          <div className="stat">
            <span>Customers</span>
            <strong>{summary.totalCustomers}</strong>
          </div>
          <div className="stat">
            <span>Interest paid</span>
            <strong>{money(summary.totalInterestPaid)}</strong>
          </div>
        </div>
      )}

      <h2>Accounts</h2>
      <table>
        <thead>
          <tr>
            <th>Account</th>
            <th>Owner</th>
            <th>Type</th>
            <th>Balance</th>
            <th>Rate</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          {accounts.map((a) => (
            <tr key={a.id}>
              <td className="mono">{a.accountNumber}</td>
              <td>{a.customerName}</td>
              <td>{a.type}</td>
              <td>{money(a.balance)}</td>
              <td>{a.type === 'Savings' ? `${(a.annualInterestRate * 100).toFixed(2)}%` : '—'}</td>
              <td>
                <button onClick={() => onOpenAccount(a.id)}>Open</button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
