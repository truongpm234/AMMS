# AMMS — Manufacturing Execution System (Backend)

A production-grade MES API for a small-to-medium **printing & paper packaging factory**.
It covers the full order lifecycle: quoting, multi-level approval, deposit collection,
capacity-aware production scheduling, shop-floor execution via QR codes, and outbound delivery.

> **Stack:** .NET 8 · ASP.NET Core Web API · PostgreSQL · EF Core · SignalR · Hangfire
>
> **Docs policy:** this README is the single source of truth for integration. Run the app and
> use Swagger at `/swagger` for the authoritative endpoint contract — the generated schema is
> always newer than prose.

---

## Table of contents

1. [Tech stack](#1-tech-stack)
2. [Solution layout](#2-solution-layout)
3. [Features](#3-features)
4. [Getting started](#4-getting-started)
5. [Configuration](#5-configuration)
6. [Database](#6-database)
7. [API conventions](#7-api-conventions)
8. [Deposit flow (PayOS)](#8-deposit-flow-payos)
9. [Realtime (SignalR)](#9-realtime-signalr)
10. [Testing](#10-testing)
11. [Operational notes](#11-operational-notes)
12. [Contributing](#12-contributing)

---

## 1. Tech stack

| Concern | Choice |
|---|---|
| Runtime | .NET 8, ASP.NET Core Web API |
| Database | PostgreSQL with a dedicated schema (not `public`) |
| ORM | EF Core 8 + Npgsql |
| Authentication | JWT Bearer tokens |
| Realtime | SignalR hub at `/hubs/realtime` |
| Background jobs | Hangfire, backed by PostgreSQL |
| Transactional email | Resend |
| File storage | Cloudinary |
| Payments | PayOS (Vietnamese payment gateway) |
| Federated login | Google OAuth 2.0 (ID token verification) |
| Testing | xUnit + Moq |

---

## 2. Solution layout

```
AMMS.API              Controllers · Jobs · Middleware · Program.cs
AMMS.Application      Services · Helpers · Interfaces
AMMS.Infrastructure   Repositories · Entities · DbContext
AMMS.Shared           DTOs · Enums · Constants
AMMS.Tests            Unit tests
```

### Layering rules

- **No LINQ-to-Entities or `DbContext` usage outside `AMMS.Infrastructure/Repositories`.**
  Services and controllers talk to repositories through interfaces only.
- Controllers stay thin: bind → validate → call one service method → map to a response.
- `AMMS.Shared` must not reference `AMMS.Application` or `AMMS.Infrastructure`.
- Business rules live in `AMMS.Application/Services` or pure helpers in `AMMS.Application/Helpers`
  (the latter are what the unit tests target).

The largest repository (`ProductionExecutionRepository`) is split across partial class files
grouped by concern — `.Order.cs`, `.Task.cs`, `.Scheduling.cs`, `.TaskScan.cs`, `.ReadHelpers1..5.cs`, etc.
Add new queries to the file matching their concern instead of creating new god-files.

---

## 3. Features

### 3.1 Automated quoting

- Price calculated from product type plus design parameters (size, material, quantity, finishing).
- Stock availability check, material explosion (BOM), and purchase suggestions when stock is short.
- Quote validity window is fixed at **7 days from approval**; every downstream eligibility check
  derives from the stored `quote_expires_at`.

### 3.2 Multi-level order approval

Consultant → Planning manager → Board of directors. Each transition is audited.

### 3.3 Scheduling and group formation

- **Scheduling** accounts for machine capacity, business hours, lunch break, public holidays,
  and configurable lead-time rules (see the `Scheduling` config section).
- **Group formation** uses a greedy algorithm that minimises setup cost across compatible jobs.
  Rules are read from the database at runtime, not hardcoded.

### 3.4 Shop-floor execution

- Mobile-friendly endpoints plus QR codes for team leaders.
- Stage order is strictly enforced:
  **Ralo → Cắt → In → Phủ → Cán → Bồi → Bế → Dứt → Dán** (slitting → cutting → printing → lamination
  → calendering → mounting → die-cutting → punching → gluing).
- Out-of-order scans are rejected; the sequence is defined once in a shared constant.
- Surplus output can be received into inventory as a sub-product.

### 3.5 Notifications and realtime

- SignalR pushes order, machine, and alert state changes.
- Transactional email via **Resend**.
- **One-time passwords are delivered by email only** — SMS delivery was removed.
- Six recurring background jobs (auto-start production, auto-cancel stale orders, auto-complete
  delivered orders, quote expiry, payment reminders, audit-log retention).

### 3.6 Audit log

- A middleware records every mutating request (`POST`/`PUT`/`PATCH`/`DELETE`) with actor, route,
  status code, latency, and correlation id.
- Sensitive fields (password, token, OTP, API key) are **masked before persistence**.
- Rows older than `AuditLog:RetentionDays` (default 365) are purged by a nightly job.

---

## 4. Getting started

### Prerequisites

- .NET 8 SDK
- A reachable PostgreSQL instance (local or hosted)
- Optional: Docker, if you prefer a containerised database

### Clone and build

```bash
git clone <your-repository-url>
cd AMMS
dotnet restore
dotnet build
```

### Configure

Copy the committed template if present, then fill in your own values:

```bash
cp render-env.env .env    # never commit the result
```

In development the simplest path is `AMMS.API/appsettings.Development.json` (git-ignored).
See [section 5](#5-configuration) for the full key reference.

### Run

```bash
dotnet run --project AMMS.API
```

| URL | Purpose |
|---|---|
| `http://localhost:5233` | API root |
| `http://localhost:5233/swagger` | OpenAPI UI (authoritative contract) |
| `http://localhost:5233/health` | Liveness/readiness probe |
| `http://localhost:5233/hangfire` | Hangfire dashboard (admin only) |

Startup fails fast if `Jwt:Key` is missing or shorter than 32 characters.

---

## 5. Configuration

Configuration follows standard ASP.NET Core precedence. **Environment variables override JSON**,
using a double underscore in place of the section separator: `Jwt:Key` → `Jwt__Key`.

### Required in every environment

| Key | Notes |
|---|---|
| `ConnectionStrings__DefaultConnection` | PostgreSQL connection string for application data |
| `ConnectionStrings__HangfireConnection` | May reuse the same database; a separate schema is used |
| `Jwt__Key` | ≥ 32 characters. Rotating this invalidates all issued tokens |
| `Jwt__Issuer`, `Jwt__Audience` | Must match between issuing and validating deployment |
| `Jwt__ExpireMinutes` | Token lifetime in minutes |

### Integrations

| Key group | Purpose |
|---|---|
| `Resend__ApiKey`, `Resend__BaseUrl`, `Resend__FromEmail`, `Resend__UserAgent` | Outbound email |
| `Otp__ExpiryMinutes`, `Otp__MaxAttempts` | OTP lifetime and attempt cap |
| `PayOS__ClientId`, `PayOS__ApiKey`, `PayOS__ChecksumKey` | Payment gateway credentials |
| `PayOS__BaseUrl`, `PayOS__WebhookUrl` | Gateway base URL and public webhook target |
| `PayOS__UseTestAmountDivider`, `PayOS__TestAmountDivider` | Shrink amounts in non-production so testers pay a token sum |
| `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret` | Media storage |
| `GoogleAuth__ClientId` | Must equal the Google OAuth client id registered for your frontend origin |
| `TaskQr__Secret` | Signing key for task QR payloads |
| `KeepAlive__Secret` | Guards the keep-alive endpoint |

### Routing and links

| Key | Purpose |
|---|---|
| `Cors__AllowedOrigins` | Array of allowed browser origins. Falls back to localhost entries when unset |
| `Deal__BaseUrl`, `Deal__BaseUrlFe` | Backend and frontend base URLs used when composing links in emails |
| `Deal__ConsultantEmail` | Fallback recipient for consultant notifications |
| `App__ResetPasswordUrl`, `App__RunEmailDispatcher` | Password-reset landing page; toggle for the in-process email dispatcher |

### Background jobs

| Key | Purpose |
|---|---|
| `Hangfire__EnableDashboard`, `Hangfire__RunServer`, `Hangfire__WorkerCount` | Dashboard and worker tuning |
| `Hangfire__SchemaName`, `Hangfire__DashboardPath` | Storage schema and mount path |
| `Hangfire__SchedulePollingSeconds`, `Hangfire__QueuePollSeconds`, `Hangfire__InvisibilityTimeoutMinutes` | Polling and retry timing |
| `AutoStartProduction__Enabled` / `__Cron` | Starts scheduled production runs |
| `AutoSendDeal__Enabled` / `__Cron` | Sends approved quotes |
| `AutoCompleteDelivered__Enabled` / `__Cron` | Closes delivered orders |
| `AutoCancelPendingRequest__Enabled` / `__Cron` | Cancels stale pending requests |
| `AuditLog__RetentionDays`, `AuditLog__CleanupEnabled`, `AuditLog__CleanupCron` | Audit retention and purge schedule |

### Scheduling rules

`Scheduling__*` keys tune capacity planning without a redeploy. The notable ones:

| Key | Effect |
|---|---|
| `Scheduling__shift_start_hour`, `Scheduling__shift_hours_per_day`, `Scheduling__shift_end_hour` | Working window |
| `Scheduling__work_on_sunday` | Whether Sunday is productive |
| `Scheduling__order_gap_minutes` | Changeover buffer between orders |
| `Scheduling__enforce_fifo_by_order_date` | Queue strictly by order date |
| `Scheduling__InitialLeadMinutes`, `Scheduling__MinimumPlanningLeadMinutes`, `Scheduling__UrgentLeadFloorMinutes` | Lead-time floors |
| `Scheduling__DueDateSafetyHours`, `Scheduling__DeliveryCutoffHour` | Commit-time buffers |
| `Scheduling__AnchorSearchStepMinutes` | Granularity used when searching for a start slot |
| `Scheduling__LongRouteStageThreshold`, `Scheduling__LongRouteExtraLeadMinutes` | Extra lead time for long process routes |
| `Scheduling__LargeOrderQtyThreshold`, `Scheduling__LargeSheetsThreshold`, `Scheduling__LargeOrderExtraLeadMinutes` | Extra lead time for large runs |
| `Scheduling__HighPlateThreshold`, `Scheduling__HighPlateExtraLeadMinutes` | Extra lead time for plate-heavy jobs |

> Credentials must never be committed. Keep `appsettings.json`, `appsettings.*.json` containing
> secrets, and any `*.env` file out of version control — `.gitignore` already covers them.
> For local development prefer `dotnet user-secrets` over editing JSON files.

---

## 6. Database

The project does **not** use EF Core migrations. The schema is provisioned out of band and the
entities map onto it.

### ⚠️ Never run

```bash
dotnet ef migrations add <name>   # would scaffold a script recreating every table
dotnet ef database update         # would apply that script to your database
```

### Supplementary scripts

| File | Purpose |
|---|---|
| `sql/audit_log.sql` | Creates the `audit_log` table and its indexes. Run once with a privileged role |
| `sql/audit_log_cleanup.sql` | Removes rows that predate a masked-field policy change |

### Entity conventions

- Table and column names are `snake_case`; map them explicitly in `AppDbContext`.
- Every entity exposes a concurrency token where concurrent updates are plausible.
- `audit_log` is append-only from the application's perspective; only the retention job deletes from it.

---

## 7. API conventions

### Base and authentication

```
Base URL  : http://localhost:5233 (development)
Auth      : Authorization: Bearer <jwt>
```

The JWT carries a numeric `roleid` claim that drives every authorization policy:

| `roleid` | Role |
|---|---|
| 1 | Admin |
| 2 | Consultant |
| 3 | Manager (planning / production) |
| 4 | Warehouse |
| 5 | Customer |
| 6 | Shop-floor staff |

A token whose `roleid` cannot be resolved is issued with the value `0` and will satisfy **no**
policy — such a user can authenticate but cannot read or write anything.

### Anonymous endpoints

`POST /login`, `POST /login-with-google`, `POST /register`, `POST /forgot-password`,
`POST /reset-password`, `POST /api/Otps/*`, `POST /api/Lookups/send-otp`,
`POST /api/Payments/receipt/*`, `POST /api/payos/webhook`, `GET /health`.

Everything else requires a valid bearer token and an authorized role.

### Rate limiting

Two named policies exist:

- **`otp`** — applied to OTP issuance and verification.
- **`auth`** — applied to login and registration.

Deposit-eligibility reads are intentionally *not* rate limited so the UI can re-poll safely.

### Errors

All failures return RFC 7807 `ProblemDetails`:

```json
{
  "status": 400,
  "title": "Validation failed",
  "detail": "estimate_id is required",
  "error_code": "VALIDATION_ERROR",
  "trace_id": "0HN7..."
}
```

`error_code` is stable and machine-readable — branch on it, not on `title` or `detail`.
`trace_id` matches the server log entry for that request.

### Date and time

Local timestamps are serialized **without an offset** (`"2026-12-02T10:30:00"`) and represent
**Indochina Time (UTC+7)**. A client parsing a value that has no `Z` and no offset must treat it
as UTC+7. This is deliberate: the factory operates in a single time zone.

---

## 8. Deposit flow (PayOS)

This is the flow most integrators get wrong, so it is spelled out end to end.

### Happy path

1. **BE emails the quote.** The link is `{FE_BASE}/checkout/{orderRequestId}` — a path segment only.
   No query string, no token. The frontend resolves the request id from the route.
2. **FE asks whether a deposit is possible:**

   ```
   GET /api/Requests/{requestId}/active-deposit-info
   ```

   Response fields: `can_deposit`, `reason`, `estimate_id`, `deposit_amount`,
   `quote_expires_at`, `active_estimate_count`.

3. **If `can_deposit === true`, create the payment link:**

   ```
   GET /api/Requests/payos-deposit/{requestId}?estimate_id={estimate_id}
   ```

   `estimate_id` is **mandatory**. The response contains `checkoutUrl`; redirect the browser there.

4. **PayOS redirects back** to `/api/Requests/payos/return` (success) or
   `/api/Requests/payos/cancel` (abandoned). Both are handled server-side.

5. **FE polls** `GET /api/Requests/payos/status-by-request-id?orderRequestId=&orderCode=`
   until the status is terminal.

### `reason` values from `active-deposit-info`

Conditions are evaluated **in order; the first match wins**. Localise using `reason`, never the
raw `message`.

| `reason` | Condition | `can_deposit` |
|---|---|---|
| `not_active_estimate` | no `cost_estimate` with `is_active = true` | `false` |
| `request_rejected` | `process_status = Rejected` | `false` |
| `request_cancelled` | `process_status` is cancel-like | `false` |
| `wrong_status` | any status outside `{Verified, Waiting, Accepted}` | `false` |
| `quote_not_initialized` | `quote_expires_at IS NULL` | `false` |
| `quote_expired` | `now() > quote_expires_at` | `false` |
| `null` | status is `Verified`/`Waiting`/`Accepted` **and** the quote is still valid | **`true`** |

### Invariants worth memorising

- `quote_expires_at IS NULL` ⟹ `can_deposit` is **always** `false`.
- `quote_expires_at = verified_at + 7 days`. It never slides on its own.
- `active_estimate_count > 1` signals a data inconsistency — the schema has no unique constraint on
  "one active estimate per request". The backend deterministically chooses the **highest**
  `estimate_id`; surface a warning when the counter is greater than one.
- Call `active-deposit-info` again immediately before `payos-deposit`. A quote can expire between
  page load and button click, and only the fresh check reflects that.

### Legacy endpoint

`GET /api/Requests/accept-pay` still exists and 302-redirects to PayOS, but its `token` parameter is
**deprecated**: the backend ignores the value, and no format was ever defined. Do not build new
integrations against it — use the `payos-deposit` endpoint above.

---

## 9. Realtime (SignalR)

### Connecting

```
/hubs/realtime?access_token=<jwt>
```

The token is passed as a query parameter rather than an `Authorization` header because browsers
cannot set headers on the WebSocket handshake. The server validates it before accepting the
connection.

### Methods

| Method | Joins group |
|---|---|
| `JoinRequestsAll()` / `LeaveRequestsAll()` | `requests:all` |
| `JoinByRole(string role)` / `LeaveRequestsByRole(string role)` | `requests:role:{role}` |
| `JoinRequest(int requestId)` / `LeaveRequest(int requestId)` | `request:{id}` |
| `JoinProd(int prodId)` / `LeaveProd(int prodId)` | `prod-{id}` |
| `JoinOrder(int orderId)` / `LeaveOrder(int orderId)` | `order-{id}` |

The method is **`JoinByRole`**, not `JoinRole`. Calling a non-existent method throws
"Method does not exist" and silently costs the client every role-scoped notification.

### Event names

Event names live in one shared constants class and use **kebab-case**
(`update-ui`, `consultant-create-request`, …). During the migration window the server also emits the
old PascalCase names so older clients keep working; the `[Obsolete]` attributes on those constants
mark them for removal.

---

## 10. Testing

```bash
dotnet test AMMS.sln
```

Current coverage is intentionally narrow and focused on logic that is easy to get silently wrong:

| Test suite | What it protects |
|---|---|
| `GreedyGroupFormationTests` | Grouping produces the expected minimum-setup-cost clustering |
| `WorkCalendarTests` | Working-hour arithmetic across lunch breaks, holidays, and Sunday rules |
| `PayOsReturnDecisionTests` | Return/cancel/webhook decisioning, including duplicate and out-of-order callbacks |

New pure logic — especially anything touching money, dates, or state transitions — should ship with a
test. Repository and controller code is exercised through integration testing rather than mocked
unit tests.

---

## 11. Operational notes

- **Deploying**: supply every required key as an environment variable using `__` separators.
  A startup validation step fails the process when `Jwt:Key` is absent, which is preferable to
  booting with a guessable signing key.
- **CORS**: production must set `Cors__AllowedOrigins` to the real frontend origin(s). Without it the
  service falls back to localhost origins and browser calls from the deployed frontend will fail.
- **Google login**: `GoogleAuth__ClientId` must match the OAuth client, and the deployed frontend
  origin must be listed under *Authorized JavaScript origins* in the Google Cloud console. A
  mismatch surfaces as a token-audience error, not as a credentials error.
- **Hangfire**: the dashboard is restricted to the admin role. Keep `Hangfire__RunServer` true on
  exactly one instance if you ever scale horizontally, otherwise jobs run twice.
- **Audit retention**: purging is cron-driven and timezone-stable; changing `AuditLog__RetentionDays`
  takes effect on the next run, not retroactively for the current day.
- **PayOS test mode**: `PayOS__UseTestAmountDivider` lets non-production environments charge a token
  amount. Never enable it in production.

---

## 12. Contributing

1. Branch from `main`.
2. Keep `dotnet build` at **0 errors** and `dotnet test` green.
3. Match the existing layering rules (section 2) — a PR that puts EF queries in a service will be
   asked to move them.
4. Write commit messages in Conventional Commits style: `feat(scope): …`, `fix(scope): …`,
   `refactor(scope): …`, `chore: …`.
5. Do not commit credentials, connection strings, generated swagger dumps, or large binary documents.

---

*Licensed for internal use. Contact the maintainers for access to deployment credentials.*
