// Tiny API client for the BankCore API — the mobile twin of the web
// client's src/api.ts. Plain fetch, no libraries. The token is stored in
// AsyncStorage so it survives closing the app.
//
// IMPORTANT: on a real phone, "localhost" means the phone itself, not the
// computer running the API. When you run this on your phone with Expo Go,
// set API_BASE to your laptop's Wi-Fi address, for example:
//   http://192.168.1.5:5000
// (Find it with `ipconfig` on Windows.) The API must be running on the laptop.
import AsyncStorage from '@react-native-async-storage/async-storage';

export const API_BASE = 'http://localhost:5000';

export interface AuthResponse {
  token: string;
  email: string;
  role: string;
  expiresAt: string;
  refreshToken?: string;
  refreshTokenExpiresAt?: string;
}

export interface Account {
  id: number;
  accountNumber: string;
  customerId: number;
  customerName: string | null;
  type: string; // "Checking" | "Savings"
  currency: string;
  balance: number;
  annualInterestRate: number;
  createdAt: string;
  rowVersion: string | null;
}

export interface Transaction {
  id: number;
  accountId: number;
  accountNumber: string | null;
  type: string;
  amount: number;
  balanceAfter: number;
  description: string;
  reference: string | null;
  createdAt: string;
}

export interface Paged<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

const TOKEN_KEY = 'bankcore-token';
const EMAIL_KEY = 'bankcore-email';

export async function getToken(): Promise<string | null> {
  return AsyncStorage.getItem(TOKEN_KEY);
}

export async function getUserEmail(): Promise<string | null> {
  return AsyncStorage.getItem(EMAIL_KEY);
}

async function saveSession(auth: AuthResponse) {
  await AsyncStorage.setItem(TOKEN_KEY, auth.token);
  await AsyncStorage.setItem(EMAIL_KEY, auth.email);
}

export async function clearSession() {
  await AsyncStorage.removeItem(TOKEN_KEY);
  await AsyncStorage.removeItem(EMAIL_KEY);
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = await getToken();
  const response = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...options.headers,
    },
  });

  if (response.status === 401) {
    await clearSession();
    throw new Error('Your session expired. Please log in again.');
  }

  const text = await response.text();
  const data = text ? (JSON.parse(text) as T) : ({} as T);

  if (!response.ok) {
    const problem = data as { detail?: string; title?: string };
    throw new Error(problem.detail || problem.title || `Request failed (${response.status}).`);
  }
  return data;
}

export async function login(email: string, password: string): Promise<AuthResponse> {
  const auth = await request<AuthResponse>('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  });
  await saveSession(auth);
  return auth;
}

export function getAccounts(): Promise<Paged<Account>> {
  return request<Paged<Account>>('/api/accounts?pageSize=100');
}

export function transfer(
  fromAccountId: number,
  toAccountId: number,
  amount: number,
  description?: string,
): Promise<{ debit: Transaction; credit: Transaction }> {
  return request<{ debit: Transaction; credit: Transaction }>('/api/transactions/transfer', {
    method: 'POST',
    body: JSON.stringify({ fromAccountId, toAccountId, amount, description }),
  });
}

export function money(amount: number): string {
  return `$${amount.toFixed(2)}`;
}
