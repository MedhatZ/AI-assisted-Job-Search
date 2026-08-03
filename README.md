# AI-assisted Job Search (JobAgent)

Personal .NET job discovery and application workflow: find jobs, match them to your profile, dry-run applications, then submit only when you approve.

**Repository:** [MedhatZ/AI-assisted-Job-Search](https://github.com/MedhatZ/AI-assisted-Job-Search)

## What it does

| Step | Behavior |
|------|----------|
| Discover | Daily (or manual) search via **Jobicy** + **Arbeitsagentur** |
| Match | Deterministic + optional AI hybrid scoring → Apply / Review / Skip |
| Dry-run | Playwright fills forms and uploads CV, **stops before Submit** |
| You decide | Review screenshot → open company site or click **Submit Application** manually |

Personal Mode is the default UI: Home, Profile, CV, Search, Jobs, Review, Applications. Enterprise surfaces (mailbox ops, analytics, full queue) stay in the codebase but are hidden unless you set `VITE_PERSONAL_MODE=false`.

> **Arbeitsagentur note:** Many listings open a detail page, not Greenhouse/Lever. Full form automation works best on supported ATS boards. Expect **NeedsReview** / manual apply for a large share of German agency jobs.

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org/)
- [PostgreSQL 14+](https://www.postgresql.org/download/) **or** Docker Compose
- (Optional) OpenAI API key for AI analysis
- (Optional) `dotnet tool install --global dotnet-ef`

## Quick start

```bash
cp .env.example .env

# Postgres
docker compose up -d postgres
# or use a local PostgreSQL instance

dotnet ef database update --project src/JobAgent.Infrastructure --startup-project src/JobAgent.Api
dotnet run --project src/JobAgent.Api --launch-profile http

cd frontend/job-agent-web
npm install
npm run dev
```

| Service | URL |
|---------|-----|
| API / Swagger | http://localhost:5186/swagger |
| Web UI | http://localhost:5173 |

Default bootstrap login (Development): see `Bootstrap` in `appsettings.json`. Change the password after first login.

## Personal Mode — daily dry-run

Configured in `appsettings.json` under `PersonalMode` + related sections:

```json
"PersonalMode": {
  "Enabled": true,
  "DailyRunEnabled": true,
  "DailyRunCron": "0 7 * * *",
  "TopJobsCount": 10,
  "DryRunBudgetPerDay": 5,
  "MinFinalScore": 55
}
```

Safe automation defaults for personal use:

- `JobDiscovery.Enabled=true` — daily discovery (Jobicy + Arbeitsagentur)
- `ApplicationAutomation.Enabled=true`, `DryRunByDefault=true`
- `AutoSubmitEnabled=false` — no unattended submit
- `ExternalSubmissionEnabled` — only enable when you intentionally want real submits
- `Phase5.DailyAgentEnabled=false` — enterprise daily agent stays off

APIs:

| Method | Path | Purpose |
|--------|------|---------|
| GET | `/api/agent/personal/today` | Readiness, top jobs, dry-run status |
| POST | `/api/agent/personal/run` | Discover → top N → prepare + dry-run |

Checklist before relying on automation: [docs/PERSONAL_READINESS.md](docs/PERSONAL_READINESS.md).

## Configuration

Copy `.env.example` → `.env`. Important variables:

```bash
ConnectionStrings__DefaultConnection=Host=localhost;Port=5432;Database=jobagent;Username=postgres;Password=postgres

JobSources__Jobicy__Enabled=true
JobSources__Arbeitsagentur__Enabled=true
JobSources__Remotive__Enabled=false

AI__Enabled=false
AI__ApiKey=

ApplicationAutomation__Enabled=true
ApplicationAutomation__DryRunByDefault=true
ApplicationAutomation__AutoSubmitEnabled=false
ApplicationAutomation__ExternalSubmissionEnabled=false

Security__JwtSigningKey=<long-random-secret>   # required outside Development
```

Production, OAuth mailbox, TLS, and backup: see [docs/](docs/).

## Solution layout

```
src/
  JobAgent.Api              # HTTP + Hangfire scheduling
  JobAgent.Application      # matching, discovery, personal daily run
  JobAgent.Domain
  JobAgent.Infrastructure   # EF Core, Playwright, job sources
frontend/job-agent-web      # React (Vite) UI
tests/JobAgent.Tests
docs/                       # deployment & readiness
```

## Tests

```bash
dotnet test JobAgent.sln
```

Playwright fixture tests use **local HTML** under `tests/JobAgent.Tests/Fixtures/Ats` — they do not submit real external applications.

Install Chromium once for automation / tests:

```bash
dotnet build
pwsh tests/JobAgent.Tests/bin/Debug/net9.0/playwright.ps1 install chromium
```

## Docker

```bash
docker compose up --build
```

Production-oriented compose and Caddy TLS notes live under `docs/` and `docker-compose.production.yml`.

## Feature history (phases)

| Phase | Highlights |
|-------|------------|
| 1 | Profile, skills, CV, mock jobs, deterministic matching |
| 2 | Remotive, Hangfire discovery, optional OpenAI hybrid scoring |
| 3 | Playwright ATS automation, review queue, dry-run + manual submit |
| 4 | CV parsing, tailored docs, Ashby, application queue, analytics |
| 5 | Search profiles, target companies, daily agent, matching optimization |
| 6 | JWT/roles, mailbox mock, rematch/retention, operations |
| 7 | OAuth mailbox, submission kill switch, CI/CD, backups |

## License / use

Built for personal job search. Treat API keys, JWT secrets, and mailbox OAuth credentials as secrets — never commit `.env` or production `appsettings`.
