// Tiny API client for the BankCore API. Plain fetch, no libraries:
// every function below is one HTTP call, and the token lives in
// localStorage so a page reload keeps you signed in.

// Change this if the API runs somewhere else.
export const API_BASE = 'http://localhost:5000';

// --- Types (they match the API's JSON responses) ---------------------------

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
  type: string; // Deposit | Withdrawal | TransferIn | TransferOut | Interest
  amount: number;
  balanceAfter: number;
  description: string;
  reference: string | null;
  createdAt: string;
}

export interface TransferResult {
  debit: Transaction;
  credit: Transaction;
}

export interface Paged<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface BankSummary {
  totalCustomers: number;
  totalAccounts: number;
  totalBalance: number;
  totalDeposits: number;
  totalWithdrawals: number;
  totalTransferred: number;
  totalInterestPaid: number;
}

// --- Token storage ----------------------------------------------------------

export function getToken(): string | null {
  return localStorage.getItem('bankcore-token');
}

export function getUserEmail(): string | null {
  return localStorage.getItem('bankcore-email');
}

function saveSession(auth: AuthResponse) {
  localStorage.setItem('bankcore-token', auth.token);
  localStorage.setItem('bankcore-email', auth.email);
  if (auth.refreshToken) {
    localStorage.setItem('bankcore-refresh-token', auth.refreshToken);
  }
}

export function clearSession() {
  localStorage.removeItem('bankcore-token');
  localStorage.removeItem('bankcore-email');
  localStorage.removeItem('bankcore-refresh-token');
}

// --- Low-level request helper -----------------------------------------------

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = getToken();
  const response = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...options.headers,
    },
  });

  if (response.status === 401) {
    // Token expired or invalid: forget the session so the login page shows.
    clearSession();
    throw new Error('Your session expired. Please log in again.');
  }

  const text = await response.text();
  const data = text ? (JSON.parse(text) as T) : ({} as T);

  if (!response.ok) {
    // The API returns RFC 7807 ProblemDetails: { title, detail, status }.
    const problem = data as { detail?: string; title?: string };
    throw new Error(problem.detail || problem.title || `Request failed (${response.status}).`);
  }
  return data;
}

// --- Auth -------------------------------------------------------------------

export async function login(email: string, password: string): Promise<AuthResponse> {
  const auth = await request<AuthResponse>('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  });
  saveSession(auth);
  return auth;
}

// --- Accounts ---------------------------------------------------------------

export function getAccounts(): Promise<Paged<Account>> {
  return request<Paged<Account>>('/api/accounts?pageSize=100');
}

export function getAccount(id: number): Promise<Account> {
  return request<Account>(`/api/accounts/${id}`);
}

export function createAccount(input: {
  customerId: number;
  type: string;
  annualInterestRate: number;
  initialDeposit: number;
}): Promise<Account> {
  return request<Account>('/api/accounts', {
    method: 'POST',
    body: JSON.stringify(input),
  });
}

// --- Money movements --------------------------------------------------------

export function deposit(accountId: number, amount: number, description?: string): Promise<Transaction> {
  return request<Transaction>(`/api/accounts/${accountId}/deposit`, {
    method: 'POST',
    body: JSON.stringify({ amount, description: description ?? 'Deposit' }),
  });
}

export function withdraw(accountId: number, amount: number, description?: string): Promise<Transaction> {
  return request<Transaction>(`/api/accounts/${accountId}/withdraw`, {
    method: 'POST',
    body: JSON.stringify({ amount, description: description ?? 'Withdrawal' }),
  });
}

export function transfer(fromAccountId: number, toAccountId: number, amount: number, description?: string): Promise<TransferResult> {
  return request<TransferResult>('/api/transactions/transfer', {
    method: 'POST',
    body: JSON.stringify({ fromAccountId, toAccountId, amount, description }),
  });
}

// --- Reports (Dapper) -------------------------------------------------------

export function getStatement(accountId: number): Promise<Transaction[]> {
  return request<Transaction[]>(`/api/reports/accounts/${accountId}/statement`);
}

export function getSummary(): Promise<BankSummary> {
  return request<BankSummary>('/api/reports/summary');
}

export function getTransactions(accountId?: number): Promise<Paged<Transaction>> {
  const query = accountId ? `?accountId=${accountId}&pageSize=100` : '?pageSize=100';
  return request<Paged<Transaction>>(`/api/transactions${query}`);
}

// --- Helpers ----------------------------------------------------------------

export function money(amount: number): string {
  return `$${amount.toFixed(2)}`;
}

export function formatDate(iso: string): string {
  return new Date(iso).toLocaleString();
}
