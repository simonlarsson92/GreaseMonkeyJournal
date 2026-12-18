# AGENTS.md

Guidance for coding agents working in this repository. `WARP.md` has the longer
architecture overview; read it for the area you touch.

## Project

Grease Monkey Journal: a self-hosted maintenance journal for vehicles and
machinery (cars, tractors, implements, lawnmowers, trailers, ATVs). Blazor
Server on .NET 10, MariaDB via EF Core (Pomelo), deployed with Docker.

- `GreaseMonkeyJournal.Api/` — the app. Pages in `Components/Pages`, services
  (interface + implementation) in `Components/Services`, models in
  `Components/Models`, EF migrations in `Migrations/`, CSS in `wwwroot/css/site.css`.
- `GreaseMonkeyJournal.Tests/` — xUnit tests: services (EF in-memory) and
  components (bUnit). New behaviour gets tests here.
- `GreaseMonkeyJournal.E2ETests/` — Playwright (Chromium) end-to-end tests that
  drive the real app in a browser. Opt-in; see "E2E tests" below.

Conventions: pages call services through interfaces registered in
`Extensions/ServiceCollectionExtensions.cs`; no DbContext in pages. All pages
require login by default (`@attribute [Authorize]` in `Components/_Imports.razor`
plus an authorization fallback policy); a new anonymous page or endpoint needs an
explicit `[AllowAnonymous]` / `.AllowAnonymous()`. Schema
changes need an EF migration (`cd GreaseMonkeyJournal.Api && dotnet ef migrations add <Name>`);
migrations run automatically on startup.
Display dates, numbers and currency go through `DisplayFormatter` (obtained via
`IUserSettingsService.GetDisplayFormatterAsync()`), not inline `ToString`.

- Theming: light theme values live in `:root` of `wwwroot/css/site.css`, dark
  values in `[data-bs-theme="dark"]`; light-only rule overrides are prefixed with
  `[data-bs-theme="light"]`. New colour pairs must meet WCAG AA (4.5:1 for text);
  `LightThemeContrastTests` checks this.

## Set up a fresh checkout

Requires the .NET 10 SDK. No env files are needed to build or test.

```bash
dotnet restore GreaseMonkeyJournal.sln
```

## Validation

Same as CI (`.github/workflows/build-and-test.yml`) and `factory/checks.sh`:

```bash
dotnet restore GreaseMonkeyJournal.sln
dotnet build GreaseMonkeyJournal.sln --no-restore --configuration Release
dotnet test GreaseMonkeyJournal.sln --no-build --configuration Release --verbosity minimal
```

Tests need no database.

### E2E tests

The Playwright tests in `GreaseMonkeyJournal.E2ETests/` are skipped unless
`RUN_E2E_TESTS=1` is set, so the commands above report them as skipped. They
host the app on Kestrel with an EF in-memory database: no MariaDB or connection
string is needed. Install Chromium once after a Release build (needs PowerShell
`pwsh`; `--with-deps` installs the system libraries and needs root), then run them:

```bash
pwsh GreaseMonkeyJournal.E2ETests/bin/Release/net10.0/playwright.ps1 install --with-deps chromium
RUN_E2E_TESTS=1 dotnet test GreaseMonkeyJournal.E2ETests --configuration Release
```

A failing test writes a Playwright trace zip and a screenshot to
`GreaseMonkeyJournal.E2ETests/bin/Release/net10.0/playwright-artifacts/`
(open a trace at https://trace.playwright.dev). CI runs them in the `e2e` job.

## Dev server on a given port

The app needs MariaDB. Start this project's MariaDB container from the **main
checkout** (it publishes 3306; if another container already holds 3306, stop
and tell the user rather than stopping theirs):

```bash
cd <main checkout> && docker compose up -d mariadb
```

Then run the app from the worktree on your port, with **its own database per
job** so a branch's migrations never touch the user's data:

```bash
set -a; . <main checkout>/.env; set +a
ConnectionStrings__MariaDbConnection="server=localhost;port=3306;database=gmj_<job-id>;user=root;password=$MYSQL_ROOT_PASSWORD;" \
ASPNETCORE_ENVIRONMENT=Development \
dotnet run --project GreaseMonkeyJournal.Api --no-launch-profile --urls http://localhost:<port>
```

Migrations create the database on first start. The app is ready when
`http://localhost:<port>/` responds. A fresh per-job database has no account, so
every page redirects to `/account/setup`: create a throwaway account there
(for example `agent@example.com` / `Test123!`) before checking pages.

**Stop command** (stop only the server on your port; never kill by name):

```bash
# Linux / WSL (where the factory normally runs)
kill $(lsof -tiTCP:<port> -sTCP:LISTEN)

# Windows Git Bash
pid=$(netstat -ano | grep LISTENING | grep -E "[:.]<port>[[:space:]]" | awk '{print $NF}' | head -1)
[ -n "$pid" ] && taskkill //PID "$pid" //T //F
```

If the `agent-browser` CLI is not installed, skip the visual check, review from
the code, and say so in your file.

## Software factory

`/factory run` builds every open GitHub issue labeled `factory` through
intake → spec → build → gate → review → approve, one PR per issue. State is in
`factory/jobs/` (gitignored); `factory/bin/job` is its only writer. Checks:
`factory/checks.sh`. Dashboard: `cd factory && python3 -m http.server`, then
open http://localhost:8000/dashboard.html.

Each job works in its own git worktree, a full checkout of the repo at
`.worktrees/<job-id>` (gitignored). A tool run from the repo root that doesn't
read `.gitignore` sees those copies too; exclude `.worktrees/` in its config.
