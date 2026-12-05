import { useEffect, useState } from 'react';
import { Button, StyleSheet, Text, TextInput, View } from 'react-native';
import { getAccounts, money, transfer, type Account } from '../api';

// Move money between two accounts. The API posts both legs atomically:
// either both balances change or neither does.
export default function TransferScreen({
  fromAccount,
  onDone,
}: {
  fromAccount: Account;
  onDone: () => void;
}) {
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [toId, setToId] = useState('');
  const [amount, setAmount] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    getAccounts()
      .then((page) => {
        const others = page.items.filter((a) => a.id !== fromAccount.id);
        setAccounts(others);
        if (others.length > 0) setToId(String(others[0].id));
      })
      .catch((err: unknown) => setError(err instanceof Error ? err.message : 'Could not load accounts.'));
  }, [fromAccount.id]);

  async function handleTransfer() {
    const value = Number(amount);
    if (!toId || !value || value <= 0) {
      setError('Pick a destination account and an amount greater than zero.');
      return;
    }
    setError('');
    setMessage('');
    setBusy(true);
    try {
      const result = await transfer(fromAccount.id, Number(toId), value);
      setMessage(
        `Transferred ${money(result.debit.amount)} — source is now ${money(result.debit.balanceAfter)}, ` +
          `destination is now ${money(result.credit.balanceAfter)}.`,
      );
      setAmount('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'The transfer failed.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <View style={styles.container}>
      <Text style={styles.title}>Transfer money</Text>
      <Text>
        From: {fromAccount.accountNumber} ({money(fromAccount.balance)})
      </Text>

      <Text style={styles.label}>To account (tap to cycle)</Text>
      <Text style={styles.destination}>
        {accounts.find((a) => String(a.id) === toId)?.accountNumber ?? '—'}
      </Text>
      <View style={styles.choices}>
        {accounts.map((a) => (
          <Button
            key={a.id}
            title={a.accountNumber}
            onPress={() => setToId(String(a.id))}
            color={String(a.id) === toId ? '#0b5fff' : '#888'}
          />
        ))}
      </View>

      <Text style={styles.label}>Amount</Text>
      <TextInput
        style={styles.input}
        value={amount}
        onChangeText={setAmount}
        keyboardType="decimal-pad"
        placeholder="0.00"
      />

      {error ? <Text style={styles.error}>{error}</Text> : null}
      {message ? <Text style={styles.success}>{message}</Text> : null}

      <Button title={busy ? 'Transferring…' : 'Transfer'} onPress={handleTransfer} disabled={busy} />
      <View style={styles.spacer} />
      <Button title="← Back to accounts" onPress={onDone} />
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, padding: 24, backgroundColor: '#fff' },
  title: { fontSize: 24, fontWeight: '700', marginBottom: 12 },
  label: { fontWeight: '600', marginTop: 16 },
  input: {
    borderWidth: 1,
    borderColor: '#c9c7ce',
    borderRadius: 6,
    padding: 10,
    marginTop: 4,
    fontSize: 16,
  },
  destination: { fontFamily: 'monospace', fontSize: 18, marginTop: 4 },
  choices: { flexDirection: 'row', flexWrap: 'wrap', gap: 8, marginTop: 8 },
  error: { color: '#b00020', marginVertical: 12 },
  success: { color: '#14532d', marginVertical: 12 },
  spacer: { height: 24 },
});
