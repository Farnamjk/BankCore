import { useEffect, useState } from 'react';
import { Button, FlatList, StyleSheet, Text, TouchableOpacity, View } from 'react-native';
import { getAccounts, money, type Account } from '../api';

// The home screen: every account in the bank. Tap one to transfer from it.
export default function AccountsScreen({
  onTransfer,
  onSignOut,
}: {
  onTransfer: (account: Account) => void;
  onSignOut: () => void;
}) {
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  async function load() {
    setLoading(true);
    try {
      const page = await getAccounts();
      setAccounts(page.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not load accounts.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    // Fetch inline here (not via load()): calling a state-setting function
    // directly inside an effect trips the react-hooks/set-state-in-effect rule.
    let cancelled = false;
    (async () => {
      try {
        const page = await getAccounts();
        if (!cancelled) setAccounts(page.items);
      } catch (err) {
        if (!cancelled) setError(err instanceof Error ? err.message : 'Could not load accounts.');
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  if (loading) return <Text style={styles.center}>Loading accounts…</Text>;
  if (error) return <Text style={styles.error}>{error}</Text>;

  return (
    <View style={styles.container}>
      <Text style={styles.title}>Accounts</Text>
      <FlatList
        data={accounts}
        keyExtractor={(a) => String(a.id)}
        refreshing={loading}
        onRefresh={load}
        renderItem={({ item }) => (
          <TouchableOpacity style={styles.card} onPress={() => onTransfer(item)}>
            <Text style={styles.accountNumber}>{item.accountNumber}</Text>
            <Text>{item.customerName} · {item.type}</Text>
            <Text style={styles.balance}>{money(item.balance)}</Text>
            <Text style={styles.hint}>Tap to transfer from this account →</Text>
          </TouchableOpacity>
        )}
      />
      <Button title="Sign out" onPress={onSignOut} />
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, padding: 16, backgroundColor: '#fff' },
  center: { flex: 1, textAlign: 'center', textAlignVertical: 'center' },
  title: { fontSize: 24, fontWeight: '700', marginBottom: 12 },
  card: {
    borderWidth: 1,
    borderColor: '#e5e4e7',
    borderRadius: 8,
    padding: 14,
    marginBottom: 10,
  },
  accountNumber: { fontFamily: 'monospace', fontWeight: '600', fontSize: 16 },
  balance: { fontSize: 20, fontWeight: '700', marginTop: 4 },
  hint: { color: '#0b5fff', fontSize: 13, marginTop: 6 },
  error: { color: '#b00020', margin: 16 },
});
