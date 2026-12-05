# BankCore API

A miniature core banking backend — customers, accounts, transactions,
atomic transfers, daily interest on savings accounts, JWT authentication
and a Dapper reporting layer. Built as a portfolio sample for a banking
software interview: the domain is banking, the stack is the one banking
software companies use (ASP.NET Core, Entity Framework Core, SQL Server,
Dapper, React).

## Architecture

```
BankCore.sln
├── src/BankCore.Domain/         # Entities only, no dependencies
│   └── Entities/                # Customer, Account, Transaction,
│                                # User, RefreshToken, AuditLog
│                                # + AccountType/TransactionType/UserRole
├── src/BankCore.Application/    # Business logic, no EF Core specifics
│   ├── DTOs/                    # Create/Read DTOs (validated)
│   ├── Common/                  # PagedResult<T>, PagedQuery
│   ├── Interfaces/              # IAppDbContext, IPasswordHasher,
│   │                           # IJwtTokenService, IReportingService
│   └── Services/                # Customer/Account/Transfer/Interest/
│                                # Auth/Audit
├── src/BankCore.Infrastructure/ # EF Core, security, reporting, jobs
│   ├── Persistence/             # AppDbContext (+ configuration, indexes,
│   │                           # soft-delete filter, audit interceptor)
│   ├── Persistence/Seed/        # DbSeeder (demo data on first run)
│   ├── Reporting/               # DapperReportingService (raw SQL)
│   ├── Security/                # BCrypt password hashing, JWT creation
│   └── Jobs/                    # Daily interest + maintenance jobs
├── src/BankCore.Api/            # HTTP layer only
│   ├── Controllers/             # Customers, Accounts, Transactions,
│   │                           # Reports, Auth, Audit
│   ├── Middleware/              # Global exception handling (ProblemDetails),
│   │                           # security headers
│   └── Program.cs               # DI, auth + policies, rate limiting, CORS,
│                                # Serilog, health checks, API versioning
├── src/BankCore.Web/            # React + TypeScript frontend (Vite)
└── src/BankCore.Mobile/         # React Native (Expo) app
└── tests/BankCore.Tests/        # xUnit: unit + integration tests
```

Rules the code follows:

- Controllers are thin: they only translate HTTP ↔ service calls.
- All business rules live in the Application services. The transfer rule
  is the heart of the sample: both accounts are loaded and everything is
  validated **before** either balance is touched, and both balance
  updates + both transaction rows commit in **one database transaction**
  — money is never created, lost, or half-moved.
- The Application layer never references Infrastructure: services depend
  on the `IAppDbContext` abstraction, so the data layer can be swapped.
- Errors are uniform: the exception middleware returns RFC 7807
  `ProblemDetails` (404 for missing resources, 400 for business-rule
  violations such as insufficient funds, 401 for bad credentials,
  403 for a Customer trying to write, 409 for concurrency conflicts,
  429 when the rate limit is hit).
- Validation is done with data annotations; invalid payloads return 400.
- Two data-access styles, on purpose: EF Core owns the writes
  (transactions, balances, audit); **Dapper** owns the read/report
  queries (account statement, bank summary). The reporting service takes
  its connection string from the EF Core DbContext, so both styles always
  talk to the same database.

## Features

- **Customers + accounts** — checking (no interest) and savings accounts
  with unique 10-digit account numbers, per-account currency (USD),
  and an annual interest rate on savings only.
- **Transactions** — every money movement is a ledger row with the
  balance after the movement, so a statement never has to be recomputed.
  Deposit, withdrawal (never below zero), transfer in/out, interest.
- **Atomic transfers** — `POST /api/transactions/transfer` validates
  both accounts, the amount, and the balance first, then posts both legs
  in one transaction. Same-account transfers and over-balance transfers
  are rejected with 400 and a precise message ("Insufficient funds in
  account 1000000001: requested 9999.00, available 900.00.").
- **Daily interest** — savings accounts earn `balance × rate / 365`,
  rounded to cents, once a day. Runs nightly via a Hangfire recurring
  job and on demand via `POST /api/admin/jobs/run-interest` (Admin).
- **Audit log** — every create/update/delete of a customer or account is
  recorded (who, when, old/new values as JSON) via an EF Core
  save-changes interceptor. `GET /api/audit` (Admin). Balance changes
  show the old and new balance in the audit trail.
- **JWT auth + roles** — short-lived access tokens (15 min) + rotating
  refresh tokens (7 days, SHA-256 hashed in the DB). Policies `AdminOnly`,
  `CanManageCustomers`, `CanManageAccounts`, `CanManageTransactions`
  guard the write endpoints. A Customer token can read but gets 403 on writes.
- **Rate limiting** — 5 requests/min per IP on `/api/auth/*`, 100/min
  per IP globally (preflight `OPTIONS` exempt). Exceeding it returns 429
  with a `ProblemDetails` body.
- **Soft delete** — `Customer` has `IsDeleted` + `DeletedAt` and a global
  query filter hides it. `DELETE` sets the flag; `POST
  /api/customers/{id}/restore` (Admin) brings it back.
- **Optimistic concurrency** — `Account` carries a `RowVersion`
  concurrency token (exposed as base64 in the DTOs). A write with a stale
  `RowVersion` returns 409 Conflict with a clear message.
- **Health checks** — `GET /health` (liveness) and `GET /health/ready`
  (checks the database), both returning JSON.
- **API versioning** — URL-segment versioning. `/api/v1/...` works, and the
  existing unversioned `/api/...` routes keep working (default v1). The
  Swagger document lists the plain `/api/...` routes.
- **Dapper reporting** — `GET /api/reports/accounts/{id}/statement`
  (the account's ledger, newest first) and `GET /api/reports/summary`
  (bank-wide totals) run as raw SQL through Dapper.

## How to run

Requirements: .NET 8 SDK (for the API), Node.js 20+ (for the web frontend
and the mobile app).

```bash
dotnet run --project src/BankCore.Api
```

The API listens on **http://localhost:5000** and Swagger UI is at
**http://localhost:5000/swagger**. The OpenAPI definition is at
**http://localhost:5000/swagger/v1/swagger.json**.

### Windows build (no .NET installation required to run)

Publish a self-contained Windows build yourself (the CI workflow also
builds one on every push — download it from the Actions tab → the
`BankCore-Windows` artifact):

```bash
dotnet publish src/BankCore.Api -c Release -r win-x64 --self-contained -o publish-win
```

Unzip the output anywhere on Windows and double-click
`BankCore.Api.exe`. A console window opens; then open
http://localhost:5000/swagger in a browser. The database file `bank.db`
is created next to the exe on first run and seeded automatically.
Close the console window to stop the API.

### Run the tests

```bash
dotnet test
```

51 tests (unit + integration), all passing. Integration tests run against a
throwaway SQLite file, so they never touch your real `bank.db`.

### React frontend

```bash
cd src/BankCore.Web
npm install
npm run dev     # http://localhost:5173
```

Login, accounts list, account detail + statement, deposit/withdraw,
transfer form, transactions list. Talks to the API at
http://localhost:5000 (see `API_BASE` in `src/api.ts`).

### React Native app (Expo)

```bash
cd src/BankCore.Mobile
npm install
npx expo start  # scan the QR code with Expo Go on your phone
```

Login, accounts list, transfer. **On a real phone, `localhost` means the
phone itself**: set `API_BASE` in `src/api.ts` to your laptop's Wi-Fi
address (for example `http://192.168.1.5:5000`) and keep the API running
on the laptop. There is no emulator here; on-device testing is done from
a phone with Expo Go.

### Run with Docker

```bash
docker compose up --build
```

The api runs on http://localhost:5000 backed by SQL Server 2022 (the
compose file switches the provider with environment variables — no code
change). Stop with `docker compose down` (add `-v` to wipe the database
volume).

## Demo accounts (seeded on first run)

| Email | Password | Role |
|---|---|---|
| admin@bankcore.local | Admin123! | Admin |
| user@bankcore.local | User123! | Customer |

## Endpoints

Base URL: `http://localhost:5000`. Every route below also works as
`/api/v1/...` (e.g. `/api/v1/accounts`).

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| POST | `/api/auth/register` | — | Register (Customer role), returns JWT + refresh token |
| POST | `/api/auth/login` | — | Login, returns JWT (15 min) + refresh token (7 days) |
| POST | `/api/auth/refresh` | — | Exchange a refresh token for a new token pair (rotates) |
| POST | `/api/auth/revoke` | — | Revoke a refresh token |
| GET | `/api/customers?page=1&pageSize=20&search=` | Any user | List customers (paged, search) |
| GET | `/api/customers/{id}` | Any user | One customer |
| POST | `/api/customers` | Admin | Create customer |
| PUT | `/api/customers/{id}` | Admin | Update customer |
| DELETE | `/api/customers/{id}` | Admin | Soft-delete customer |
| POST | `/api/customers/{id}/restore` | Admin | Restore a soft-deleted customer |
| GET | `/api/accounts?page=1&pageSize=20&customerId=&type=&search=` | Any user | List accounts (paged, filter, search) |
| GET | `/api/accounts/{id}` | Any user | One account |
| GET | `/api/accounts/by-number/{accountNumber}` | Any user | One account by number |
| POST | `/api/accounts` | Admin | Open account (optional opening deposit) |
| PUT | `/api/accounts/{id}/rate` | Admin | Change the savings interest rate (send `rowVersion`; stale → 409) |
| POST | `/api/accounts/{id}/deposit` | Admin | Deposit (records a transaction) |
| POST | `/api/accounts/{id}/withdraw` | Admin | Withdraw (fails with 400 when over balance) |
| GET | `/api/transactions?accountId=&type=` | Any user | List transactions (paged, filtered) |
| GET | `/api/transactions/{id}` | Any user | One transaction |
| POST | `/api/transactions/transfer` | Admin | Transfer between accounts (atomic, both legs) |
| GET | `/api/reports/accounts/{id}/statement` | Any user | Account statement (Dapper) |
| GET | `/api/reports/summary` | Any user | Bank-wide totals (Dapper) |
| GET | `/api/audit?entityName=&action=` | Admin | Audit log (paged) |
| POST | `/api/admin/jobs/run-interest` | Admin | Run daily interest now (Hangfire job) |
| POST | `/api/admin/jobs/run-cleanup` | Admin | Run maintenance cleanup now |
| GET | `/health` | — | Liveness: `{"status":"Healthy"}` |
| GET | `/health/ready` | — | Readiness: checks the database |

Authorization: send `Authorization: Bearer <token>` (use the **Authorize** button
in Swagger UI). Writes require the **Admin** role — a Customer token gets 403.
No token at all gets 401.

### Money rules

- A withdrawal or transfer is validated **before** any balance changes:
  the balance never goes below zero.
- A transfer posts two transaction rows (TransferOut on the source,
  TransferIn on the destination) with each account's new balance, inside
  one database transaction — both legs commit together or neither does.
- Interest is `balance × annual rate / 365`, rounded to cents, paid once a
  day to savings accounts with a positive balance. Checking accounts never
  earn interest.
- Every balance change writes a transaction row **and** an audit row, so
  the ledger and the audit trail always agree with the balance.

## Configuration (appsettings.json)

| Section | What it does |
|---|---|
| `Database:Provider` | `Sqlite` (default) or `SqlServer`. |
| `ConnectionStrings:Default` | SQLite file (default `bank.db` next to the exe). |
| `ConnectionStrings:SqlServer` | SQL Server connection string. |
| `Jwt:Key` / `Jwt:ExpiryMinutes` | Signing key (demo key — change in production) and access-token lifetime. |
| `Cors:AllowedOrigins` | Origins allowed to call the API (default includes the Vite dev server on port 5173). |
| `Hangfire:AuditRetentionDays` | How long audit rows are kept by the nightly cleanup (default 90). |

## Switching to SQL Server

The default database is SQLite (zero setup). The provider is chosen by
configuration — no code change needed:

```bash
Database__Provider=SqlServer \
ConnectionStrings__SqlServer='Server=localhost,1433;Database=bankcore;User Id=sa;Password=BankCore-Dev-123;TrustServerCertificate=true' \
dotnet run --project src/BankCore.Api
```

(or set `Database:Provider` / `ConnectionStrings:SqlServer` in
`appsettings.json`). The SQL Server provider is already referenced; the same
migrations-free `EnsureCreated` + seeding path runs on both providers.
`docker-compose.yml` uses exactly this switch.

## Demo flow (for a live walkthrough)

1. Run the exe (or `dotnet run`), open http://localhost:5000/swagger.
2. `POST /api/auth/login` as `admin@bankcore.local` / `Admin123!`,
   copy the token, click **Authorize** and paste `Bearer <token>`. (The
   login response also contains a `refreshToken` — `POST /api/auth/refresh`
   swaps it for a fresh pair without logging in again.)
3. `GET /api/accounts` — 4 seeded accounts; try `?search=1000000002`
   and `GET /api/accounts/by-number/1000000002`. `GET /api/v1/accounts`
   returns the same list (versioned route).
4. `POST /api/accounts` — open a savings account for Sara (customer 1)
   with an opening deposit of 1000.
5. `POST /api/accounts/{id}/deposit` — deposit 500, note the new balance.
6. `POST /api/transactions/transfer` — move 200 from Sara's checking
   (1000000001, balance 4250.00) to her savings (1000000002, balance
   12800.00). Both balances move: 4050.00 and 13000.00.
7. `POST /api/transactions/transfer` with amount 99999 — rejected with
   400 and a clear "Insufficient funds" message; nothing changes.
8. `POST /api/accounts/{id}/withdraw` with more than the balance —
   rejected with 400 the same way.
9. `POST /api/admin/jobs/run-interest` — daily interest is paid to the
   savings accounts (Sara's savings earns about 0.88 per day at 2.5%).
10. `GET /api/reports/accounts/2/statement` — the Dapper statement shows
    every movement with the balance after each one.
11. `GET /api/audit?entityName=Account` — every balance change above is
    listed with who did it and when, old and new balance.
12. Remove the token (or use the Customer account) and retry a POST — 401/403.
13. `GET /health` and `GET /health/ready` — both `Healthy`.

## Seed data

2 customers (Sara Ahmadi, David Chen), 4 accounts, 9 transactions, and the
two demo accounts above. The seeded transactions add up exactly to each
account's balance:

| Account | Owner | Type | Balance | Rate |
|---|---|---|---|---|
| 1000000001 | Sara Ahmadi | Checking | 4250.00 | 0% |
| 1000000002 | Sara Ahmadi | Savings | 12800.00 | 2.5% |
| 1000000003 | David Chen | Checking | 980.50 | 0% |
| 1000000004 | David Chen | Savings | 25000.00 | 3.0% |

Seeding runs only when the database is empty.

## Launch-directory independence

The exe finds everything next to itself, no matter where it is launched from
(double-click, terminal, shortcut, Wine):

- The SQLite file is resolved against `AppContext.BaseDirectory`, so
  `bank.db` is always created beside the exe.
- The content root is `AppContext.BaseDirectory`, so `appsettings.json` is
  always found beside the exe (a missing `Jwt:Key` now fails fast at
  startup with a clear message instead of a 500 on the first request).
