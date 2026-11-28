# AMMS — Manufacturing Execution System (Backend)

A production-grade MES API for a small-to-medium **printing & paper packaging factory**.
It covers the full order lifecycle: quoting, multi-level approval, deposit collection,
capacity-aware production scheduling, shop-floor execution via QR codes, and outbound delivery.

> **Stack:** .NET 8 · ASP.NET Core Web API · PostgreSQL · EF Core · SignalR · Hangfire
>
> Run the app and use Swagger at `/swagger` for the authoritative endpoint contract — the
> generated schema is always newer than this document.

---

## Contents

1. [Tech stack](#1-tech-stack)
2. [Solution layout](#2-solution-layout)
3. [Features](#3-features)
4. [Getting started](#4-getting-started)
5. [API conventions](#5-api-conventions)
6. [Deposit flow (PayOS)](#6-deposit-flow-payos)
7. [Realtime (SignalR)](#7-realtime-signalr)
8. [Operational notes](#8-operational-notes)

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
  and configurable lead-time rules.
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
- Recurring background jobs handle production start, stale-order cancellation, delivery
  completion, quote expiry, payment reminders, and audit-log retention.

### 3.6 Audit log

- A middleware records every mutating request (`POST`/`PUT`/`PATCH`/`DELETE`) with actor, route,
  status code, latency, and correlation id.
- Sensitive fields (password, token, OTP, API key) are **masked before persistence**.
- Old rows are purged on a schedule.

---

## 4. Getting started

### Prerequisites

- .NET 8 SDK
- A reachable PostgreSQL instance (local or hosted)
- Optional: Docker, if you prefer a containerised database

### Build and run

```bash
git clone <your-repository-url>
cd AMMS
dotnet restore
dotnet build
dotnet run --project AMMS.API
```

| URL | Purpose |
|---|---|
| `http://localhost:5233` | API root |
| `http://localhost:5233/swagger` | OpenAPI UI (authoritative contract) |
| `http://localhost:5233/health` | Liveness/readiness probe |
| `http://localhost:5233/hangfire` | Hangfire dashboard (admin only) |

### Configuration

All settings are supplied through configuration — `appsettings.json`, environment variables, or
user-secrets. **Nothing is committed**: `appsettings*.json` and `*.env` files are git-ignored, so
you must provide your own values before the API will start.

Environment variables use a double underscore in place of the section separator:
`SomeSection:SomeKey` becomes `SomeSection__SomeKey`.

The keys you will need group into: database connections, JWT signing, email delivery, payment
gateway, file storage, Google OAuth, CORS origins, and background-job tuning. The exact key names
are documented by the `appsettings` template you receive with the deployment — treat that template
as the reference rather than this document.

> Startup fails fast if the JWT signing key is missing or too short. That is intentional: booting
> with a guessable key is worse than not booting.

### Database

The project does **not** use EF Core migrations. The schema is provisioned out of band and the
entities map onto it.

```bash
# Do not run these — they would scaffold and apply a script recreating every table
dotnet ef migrations add <name>
dotnet ef database update
```

Supplementary scripts live in `sql/` (for example the audit-log table and a one-off cleanup script).
Run them once with a privileged role.

---

## 5. API conventions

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

A token whose `roleid` cannot be resolved is issued with the value `0` and satisfies **no** policy —
such a user can authenticate but cannot read or write anything.

Anonymous endpoints cover login, registration, password reset, OTP delivery, receipt downloads,
the payment webhook, and the health probe. Everything else requires a bearer token and an
authorized role.

### Date and time

Local timestamps are serialized **without an offset** (`"2026-12-02T10:30:00"`) and represent
**Indochina Time (UTC+7)**. A client parsing a value that has no `Z` and no offset must treat it
as UTC+7. This is deliberate: the factory operates in a single time zone.

---

## 6. Deposit flow (PayOS)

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

## 7. Realtime (SignalR)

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
old PascalCase names so older clients keep working.

---

## 8. Operational notes

- **Deploying**: supply every required setting as an environment variable. A startup validation
  step fails the process when the JWT signing key is absent.
- **CORS**: production must whitelist the real frontend origin(s). Without it the service falls
  back to localhost origins and browser calls from the deployed frontend will fail.
- **Google login**: the OAuth client id must match the value configured for the deployment, and the
  deployed frontend origin must be listed under *Authorized JavaScript origins* in the Google Cloud
  console. A mismatch surfaces as a token-audience error, not as a credentials error.
- **Hangfire**: the dashboard is restricted to the admin role. Keep the server enabled on exactly
  one instance if you ever scale horizontally, otherwise jobs run twice.
- **PayOS test mode**: a divider setting lets non-production environments charge a token amount.
  Never enable it in production.

---

*Licensed for internal use. Contact the maintainers for access to deployment credentials.*
