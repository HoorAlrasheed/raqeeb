<p align="center">
  <img src="docs/banner.svg" alt="Raqeeb — AI usage governance for organizations" width="100%">
</p>

<p align="center">
  <a href="https://github.com/HoorAlrasheed/raqeeb/actions/workflows/ci.yml"><img src="https://github.com/HoorAlrasheed/raqeeb/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10">
  <img src="https://img.shields.io/badge/ASP.NET%20Core-Web%20API-0B1A33" alt="ASP.NET Core Web API">
  <img src="https://img.shields.io/badge/tests-72%20passing-2E9E8F" alt="72 tests passing">
</p>

**Raqeeb** (Arabic for *overseer*) is a backend that lets an organization adopt AI tools safely.
Departments request the AI tools they want to use, risk officers classify each one on a four-level
risk scale and approve or reject it, approved tools are reached only through a metered gateway with
per-key daily limits, employees report incidents that can suspend a tool automatically, and every
step is written to an append-only audit trail.

> Raqeeb is an independent project. It is not affiliated with any organization, and the
> gateway returns simulated model output instead of calling a real AI provider.

---

## The problem

Employees already paste work data into AI tools. Most organizations can't answer simple questions:
*Which AI tools are we using? Who approved them? Do they touch personal data? What happens when one
misbehaves?* Raqeeb turns those questions into a workflow with owners, rules and evidence.

## How a tool moves through Raqeeb

```mermaid
stateDiagram-v2
    [*] --> PendingReview: Department lead requests a tool
    PendingReview --> PendingReview: Risk officer assesses risk level
    PendingReview --> Rejected: Assessed Unacceptable (automatic)
    PendingReview --> Rejected: Any officer rejects
    PendingReview --> Approved: Enough approvals (2 for High risk)
    Approved --> Suspended: Critical incident, or 3 open High incidents
    Suspended --> Approved: Officer reinstates after incidents are resolved
```

```mermaid
flowchart LR
    App[Internal app] -- X-Api-Key --> GW[Gateway]
    GW -->|key valid?| K[(API keys - hashed)]
    GW -->|tool approved?| T[(AI tools)]
    GW -->|atomic daily quota| U[(Usage)]
    GW --> M[Simulated model]
    GW -. every action .-> A[(Audit log - append only)]
```

## Roles

| Role | Can do |
|---|---|
| `PLATFORM_ADMIN` | Create accounts and departments, manage keys, read the audit log |
| `DEPARTMENT_LEAD` | Request tools for their department, issue and revoke API keys, report incidents |
| `RISK_OFFICER` | Assess risk, approve or reject, resolve incidents, reinstate suspended tools |
| `EMPLOYEE` | See their department's tools, report incidents |
| `AUDITOR` | Read-only: every tool, incident, dashboard and the full audit log |

Leads and employees only ever see their own department. Anything outside it answers **404**, so
the API doesn't reveal that it exists.

## Governance rules (all enforced and tested)

- **Separation of duties** — nobody can assess or review a tool they requested.
- **Risk-based approval** — Minimal and Limited tools need one approval; High risk needs two
  different officers; Unacceptable is rejected automatically.
- **Personal data** — a tool that processes personal data can't be classified as Minimal risk.
- **One review per officer**, and a rejection is final.
- **Keys only for approved tools**; the key is shown once and only its SHA-256 hash is stored.
- **Daily quota** — enforced with a single atomic SQL statement, so 25 parallel calls against a
  limit of 5 give exactly 5 successes. Over the limit returns **429** with `Retry-After`.
- **Automatic suspension** — one Critical incident, or three open High incidents, suspends the tool
  and the gateway starts refusing its keys immediately.
- **Reinstatement** only when no High or Critical incident is still open.
- **Incident SLAs** — Critical 4h, High 24h, Medium 72h, Low 7 days. A background service flags
  overdue incidents and audits it.
- **Audit trail** — written in the same transaction as the change it describes, and the database
  context refuses to update or delete audit rows.

## Security

- ASP.NET Core Identity with strong password rules and lockout after 5 failed attempts.
- Short-lived JWT access tokens (15 min) and refresh tokens with **rotation and reuse detection**:
  reusing an old refresh token revokes every session of that user.
- Login and refresh are **rate-limited** per IP.
- Optimistic concurrency on tools, so two officers acting at once can't overwrite each other (**409**).
- Every error is a standard **ProblemDetails** response with a correlation ID; unexpected errors
  never leak internals.
- `GET /api/accounts/me/data-export` gives users a copy of their personal data (right of access).
- Secrets (signing key, admin password) live in User Secrets, never in the repository.

## Built with

.NET 10 · ASP.NET Core Web API · Entity Framework Core 10 + SQLite + migrations · ASP.NET Core
Identity · JWT bearer · Rate limiting · Background services · Health checks · OpenAPI + Scalar ·
xUnit integration tests with `WebApplicationFactory` · GitHub Actions

## Project structure

```
src/Raqeeb.Api
  Controllers/      thin HTTP layer: routes, roles, status codes
  Services/         business rules (tools, keys, gateway, incidents, audit, accounts)
  Dtos/             request and response records with validation
  Models/           EF Core entities
  Domain/           roles, enums, audit action names
  Data/             DbContext, seeding, migrations
  Infrastructure/   error handling, correlation IDs, current user, hashing, DI setup
  BackgroundJobs/   incident deadline monitor
  Options/          strongly typed, validated settings
tests/Raqeeb.Api.Tests
  72 integration tests against the real HTTP pipeline and a real SQLite database
```

## Endpoints

| Method | Route | Who |
|---|---|---|
| POST | `/api/auth/login` · `/api/auth/refresh` | anyone (rate-limited) |
| POST | `/api/auth/logout` | signed in |
| POST | `/api/accounts` | admin |
| GET | `/api/accounts/me` · `/api/accounts/me/data-export` | signed in |
| GET / POST | `/api/departments` | signed in / admin |
| POST | `/api/tools` | lead, officer |
| GET | `/api/tools` (filters + paging) · `/api/tools/{id}` | signed in, scoped |
| POST | `/api/tools/{id}/assessment` · `/reviews` · `/reinstatement` | officer |
| POST / GET | `/api/tools/{id}/keys` | lead, admin / lead, admin, officer |
| DELETE | `/api/keys/{id}` | lead, admin |
| POST | `/api/tools/{id}/incidents` | employee, lead, officer, admin |
| GET | `/api/incidents` · POST `/api/incidents/{id}/resolution` | officer, admin, auditor / officer |
| GET | `/api/audit-logs` | auditor, admin |
| GET | `/api/dashboard` | admin, officer, auditor |
| POST | `/api/gateway/invoke` | `X-Api-Key` header |
| GET | `/health` | anyone |

## Run it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
cd src/Raqeeb.Api
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>"
dotnet user-secrets set "Seed:AdminEmail" "admin@raqeeb.demo"
dotnet user-secrets set "Seed:AdminPassword" "<a strong password>"
dotnet user-secrets set "Seed:DemoPassword" "Demo@Pass123"
dotnet run
```

The database is created and migrated on first run in Development, with five departments and demo
accounts: `lead.finance@`, `lead.hr@`, `risk.officer1@`, `risk.officer2@`, `employee.finance@` and
`auditor@raqeeb.demo`.

- API reference: http://localhost:5080/scalar
- A guided walkthrough of a tool's whole life: `src/Raqeeb.Api/Raqeeb.Api.http`

## Test it

```bash
dotnet test
```

The suite covers authentication and token rotation, lockout and rate limiting, every governance
rule above, department scoping, concurrent quota use, automatic suspension and reinstatement, SLA
deadlines, the audit trail's immutability and the dashboard.

## Author

**Hoor Yaser Alrasheed** · [GitHub](https://github.com/HoorAlrasheed) · [LinkedIn](https://www.linkedin.com/in/hoor-alrasheed-676b27331)
