# WARP.md

This file provides guidance to WARP (warp.dev) when working with code in this repository.

## Project Overview

**Grease Monkey Journal** is a vehicle maintenance logging web application built with:
- **.NET 9 Blazor Server** - Interactive web UI
- **MariaDB 11.0** - Database (via Entity Framework Core)
- **Docker & Docker Compose** - Containerized development and deployment

The application tracks vehicle maintenance records, service history, fuel consumption, and maintenance reminders.

## Common Development Commands

### Building and Running

```powershell
# Start development environment (builds and runs all services)
.\docker-dev.ps1

# Or manually with Docker Compose
docker-compose up -d --build
```

### Testing

```bash
# Run all tests
dotnet test GreaseMonkeyJournal.sln --verbosity normal

# Run tests for specific project
dotnet test GreaseMonkeyJournal.Tests/GreaseMonkeyJournal.Tests.csproj

# Run tests with coverage
dotnet test GreaseMonkeyJournal.sln --collect:"XPlat Code Coverage"
```

### Building without Docker

```bash
# Restore dependencies
dotnet restore GreaseMonkeyJournal.sln

# Build solution
dotnet build GreaseMonkeyJournal.sln

# Run API project locally
cd GreaseMonkeyJournal.Api
dotnet run
```

### Database Management

```bash
# Add new EF Core migration
cd GreaseMonkeyJournal.Api
dotnet ef migrations add MigrationName

# Remove last migration
dotnet ef migrations remove

# Update database manually (migrations run automatically on app startup)
dotnet ef database update

# View database logs
docker-compose logs mariadb

# Access MariaDB console
docker exec -it greasemonkey-mariadb mariadb -u appuser -p greasemonkey_journal
```

### Docker Operations

```powershell
# View all logs
docker-compose logs -f

# View app logs only
docker-compose logs -f greasemonkeyjournal.api

# Stop all services
docker-compose down

# Reset environment (removes volumes and containers)
.\reset-docker.ps1

# View environment configuration
docker-compose config

# View running containers
docker-compose ps
```

## Architecture

### Project Structure

```
GreaseMonkeyJournal/
├── GreaseMonkeyJournal.Api/          # Main Blazor Server application
│   ├── Components/
│   │   ├── DbContext/                # EF Core DbContext
│   │   ├── Models/                   # Data models (Vehicle, LogEntry, Reminder)
│   │   ├── Services/                 # Business logic services
│   │   ├── Pages/                    # Blazor pages/components
│   │   └── Layout/                   # Layout components
│   ├── Extensions/                   # Service registration extensions
│   ├── Migrations/                   # EF Core migrations
│   └── wwwroot/                      # Static files
└── GreaseMonkeyJournal.Tests/        # xUnit tests (services + components)
```

### Service Layer Architecture

The application follows a **service layer pattern** with interface-based dependency injection:

**Component → Interface → Service → DbContext → Database**

#### Core Services

1. **IVehicleService** / **VehicleService**
   - Manages CRUD operations for vehicles
   - Methods: `GetAllAsync()`, `GetActiveAsync()`, `GetByIdAsync()`, `AddAsync()`, `UpdateAsync()`, `SetArchivedAsync()`, `DeleteAsync()`
   - `GetAllAsync()` includes archived vehicles; `GetActiveAsync()` returns only non-archived ones

2. **ILogEntryService** / **LogEntryService**
   - Handles maintenance log entries
   - Methods include vehicle-specific queries: `GetByVehicleIdAsync()`
   - Log entries can be deleted from the VehicleLog page (Delete button with a browser confirm per row)

3. **IReminderService** / **ReminderService**
   - Manages maintenance reminders
   - Has dependency on `ILogEntryService` for completing reminders
   - Special method: `CompleteReminderAsync(reminderId, ReminderCompletion)` takes a request object (log description, date, cost, reading, notes, and whether to schedule the next reminder with its due date and reading). In one transaction it marks the reminder complete, creates the log entry with the reminder's type, and optionally adds the next reminder, copying its recurrence settings
   - Reminders can be recurring (`IsRecurring`, `RecurrenceIntervalDays`, `RecurrenceIntervalSpeedometerUnits`); `AddReminderAsync` requires at least one positive interval for recurring reminders and clears the intervals otherwise. Notifications still use `DueDate` only
   - `UpdateReminderAsync()` edits description, type, due date and due reading only (never vehicle, completed status or Id)

4. **IBackupService** / **BackupService**
   - Read-only export of every table (as JSON) plus attachment files into one streamed zip with a `manifest.json`
   - Exposed as `GET /api/backup` in `Program.cs` (the Settings → Backup "Download backup" link)

5. **ILogAttachmentService** / **LogAttachmentService**
   - Stores log entry attachment files under `uploads/` in the content root
   - `DeleteByLogEntryIdAsync()` removes an entry's attachment files and rows; call it before deleting the log entry

6. **ILogExportService** / **LogExportService**
   - Builds CSV exports of maintenance log entries (UTF-8 with BOM, RFC 4180 quoting, formula-injection guard)
   - Served by the `GET /api/logs/export?vehicleId={id}` endpoint in `Program.cs`; omit `vehicleId` to export all vehicles
   - Used by the "Export CSV" button on the Log Entries page

7. **IUserSettingsService** / **UserSettingsService**
   - Per-browser display preferences stored in localStorage: currency (`currencyCode`) and date/number format (`dateFormat`)
   - Falls back to defaults (`USD`, `en-US`) when JS interop isn't available (prerender)
   - `GetDisplayFormatterAsync()` returns a `DisplayFormatter`, the single place for display formatting of dates, numbers and currency (`ShortDate`, `CompactDate`, `DateAndTime`, `Number`, `Currency`); `Currency` delegates to `Models/CurrencyFormat`, which holds the only currency-to-culture map

#### Dependency Injection

All services are registered using extension methods in `Extensions/ServiceCollectionExtensions.cs`:

```csharp
builder.Services.AddApplicationServices();
```

Services use **Scoped** lifetime (one instance per HTTP request) to align with EF Core DbContext lifecycle.

### Database Architecture

**Entity Framework Core** with code-first migrations manages the database schema.

#### Core Models

- **Vehicle** - Vehicle information (make, model, year, VIN, odometer). Its `IsArchived` flag hides a sold or retired vehicle from everyday views (dashboard, vehicle dropdowns, all-reminders page, reminder emails) while keeping its logs and reminders
- **LogEntry** - Maintenance records of any type from `LogEntryTypes` (linked to Vehicle via foreign key)
- **Reminder** - Upcoming reminders of any type from `LogEntryTypes` (linked to Vehicle)
- **VehiclePart** - Parts and consumables per vehicle: part number, supplier, last price, quantity per service with a unit (linked to Vehicle, cascade delete)
- **LogEntryTypes** - The single list of log entry and reminder types (Repair, Maintenance, Inspection, Fuel, Tyres/Parts, Other) with labels, badge classes and the per-type cost breakdown
- **SpendingChart** - Pure helper that groups dated log entry costs into chart bars (`ChartBar`): one per year, or the last 12 months, each split by type
- **CurrencyFormat** - Formats amounts in the user's currency (currency code mapped to a culture, en-US fallback)

#### DbContext

`VehicleLogDbContext` is the single DbContext with three DbSets. Relationships are configured in `OnModelCreating()`.

#### Migrations

- Migrations are in `GreaseMonkeyJournal.Api/Migrations/`
- **Migrations run automatically on application startup** via `Program.cs` with retry logic
- Initial schema created by `20250610125352_InitialCreate.cs`

### Environment Configuration

**All sensitive configuration uses environment variables** (never hardcoded):

1. Copy `.env.example` to `.env`
2. Set secure passwords in `.env` file
3. Docker Compose loads variables automatically

Key variables:
- `MYSQL_ROOT_PASSWORD`, `MYSQL_PASSWORD` - Database credentials
- `MYSQL_DATABASE`, `MYSQL_USER` - Database configuration
- `DB_SERVER`, `DB_PORT` - Connection settings
- `ASPNETCORE_ENVIRONMENT` - Environment (Development/Production)

## Blazor Component Conventions

Following patterns from `.github/copilot.md`:

### Component Structure

- Use `@inject` for dependency injection of services
- Separate complex logic into `.razor.cs` code-behind files
- Service injection example:
  ```razor
  @inject IVehicleService VehicleService
  @inject ILogEntryService LogEntryService
  ```

### Key Components

- **Vehicles.razor** - Vehicle list/management
- **Home.razor** - Dashboard: summary cards (including an Overdue card linking to `/reminders?status=overdue`), a Spending card (last 12 months fleet total and bar chart), vehicles, recent maintenance, reminders
- **VehicleDetails.razor** - Vehicle hub: status, upcoming reminders, recent logs, cost summary with a Year/Month spending chart, info cards, parts & consumables
- **VehicleLog.razor** - Lists log entries for one vehicle or all vehicles, with sorting, paging and filtering (vehicle, type, date range, text search)
- **VehicleReminders.razor** - Manage reminders for a vehicle
- **AllReminders.razor** (`/reminders`) - Reminders across all vehicles, with a status filter in the URL: `?status=overdue`, `due-soon`, `pending` (default), `completed` or `all`. Overdue/due-soon rules live in `Models/ReminderStatusFilter.cs`, shared with the dashboard
- **CreateVehicle.razor**, **EditVehicle.razor** - Vehicle CRUD
- **AddLogEntryDialog.razor** - Add new maintenance entries
- **EditReminderDialog.razor** - Modal for editing a reminder, used by AllReminders.razor and VehicleReminders.razor
- **CompleteReminderDialog.razor** - "Complete reminder" modal used by AllReminders and VehicleReminders; records the log entry's date, cost, reading and notes and suggests the next due date/reading from the reminder's recurrence intervals
- **SpendingBarChart.razor** - Plain HTML/CSS stacked bar chart of `ChartBar`s, coloured by type badge class (no JS)
- **VehiclePartsSection.razor** - Parts & consumables table and add/edit form, rendered on VehicleDetails

## Testing Approach

Uses **xUnit** with **Moq** for mocking and **Microsoft.EntityFrameworkCore.InMemory** for database tests. Component tests use **bUnit**.

### Test Organization

- **Service Tests** - Unit tests for business logic with mocked dependencies
  - `VehicleServiceTests.cs`, `LogEntryServiceTests.cs`, `ReminderServiceTests.cs`, `VehiclePartServiceTests.cs`
- **Model Tests** - Plain xUnit tests for model helpers
  - `Models/ReminderStatusFilterTests.cs`
- **Component Tests** - Blazor component tests using bUnit, with services mocked via Moq
  - `AllRemindersTests.cs`, `CreateReminderTests.cs`, `CreateVehicleTests.cs`, `HomeTests.cs`, `NavMenuTests.cs`, `VehicleLogTests.cs`, `CompleteReminderDialogTests.cs`, `EditReminderDialogTests.cs`, `SpendingBarChartTests.cs`, `VehicleDetailsTests.cs`, `VehiclePartsSectionTests.cs`
- **Integration Tests** - Dependency injection and service registration
  - `DependencyInjectionIntegrationTests.cs`

### Testing Pattern

Services are tested in isolation using mocked dependencies:

```csharp
var mockLogEntryService = new Mock<ILogEntryService>();
mockLogEntryService.Setup(x => x.AddAsync(It.IsAny<LogEntry>())).Returns(Task.CompletedTask);
var service = new ReminderService(context, mockLogEntryService.Object);
```

### End-to-End Tests (Playwright)

`GreaseMonkeyJournal.E2ETests/` drives the real Blazor Server app in headless Chromium
with **Microsoft.Playwright**. The tests are opt-in: each uses `[E2EFact]`, which skips
the test unless `RUN_E2E_TESTS=1` is set, and the fixtures start nothing when it is not.
So `dotnet test GreaseMonkeyJournal.sln` reports them as skipped and needs no browser.

```bash
dotnet build GreaseMonkeyJournal.sln --configuration Release
pwsh GreaseMonkeyJournal.E2ETests/bin/Release/net10.0/playwright.ps1 install --with-deps chromium  # once
RUN_E2E_TESTS=1 dotnet test GreaseMonkeyJournal.E2ETests --configuration Release
```

CI runs them in the `e2e` job of `.github/workflows/build-and-test.yml`.

**Fixtures** (`Infrastructure/`), shared per test class through `E2ETestBase`:

- `AppHostFixture` starts the real app (`Program`) with `WebApplicationFactory<Program>`
  on Kestrel at a free loopback port (`BaseUrl`). It swaps the MariaDB `VehicleLogDbContext`
  for an EF in-memory database named uniquely per fixture, so every test class starts with
  clean data, and removes `ReminderNotificationBackgroundService`. On a non-relational
  provider `Program.cs` calls `EnsureCreatedAsync()` instead of migrating. Seed data through
  the app's services: `await App.SeedAsync<IVehicleService>(s => s.AddAsync(vehicle))`.
- `BrowserFixture` launches one Playwright instance and one headless Chromium per class.
- `E2ETestBase.RunAsync` gives each test a fresh browser context and page with tracing on.

**Helpers** (`BlazorPageExtensions`):

- `GotoBlazorAsync(path)` navigates and waits until the Blazor circuit is interactive
  (the first render batch arrives over the `_blazor` WebSocket). Clicks before that are lost.
- `FillFieldAsync(selector, value)` sets an input or select so `@bind` (onchange) sees it.
- `SubmitAndWaitForAsync(submitSelector, locator)` / `SubmitAndWaitForTextAsync(submitSelector, text)`
  click a submit button and wait for the expected element or text.

**Failures** write `<Class>.<Test>.zip` (Playwright trace) and `<Class>.<Test>.png` to
`GreaseMonkeyJournal.E2ETests/bin/Release/net10.0/playwright-artifacts/`; CI uploads that
folder as the `playwright-artifacts` artifact. Open a trace at https://trace.playwright.dev.

Example of a new test:

```csharp
public class EditVehicleTests(AppHostFixture app, BrowserFixture browser) : E2ETestBase(app, browser)
{
    [E2EFact]
    public Task Editing_a_vehicle_updates_the_list() => RunAsync(async page =>
    {
        var vehicle = new Vehicle { Make = "Volvo", Model = "240", Year = 1988, Registration = "ABC123" };
        await App.SeedAsync<IVehicleService>(s => s.AddAsync(vehicle));

        await page.GotoBlazorAsync($"/edit-vehicle/{vehicle.Id}");
        await page.FillFieldAsync("#model", "245");
        await page.SubmitAndWaitForTextAsync("form button[type=submit]", "Vehicle updated successfully!");
    });
}
```

## Coding Standards

Based on `.github/copilot.md`:

- **Naming**: PascalCase for classes/methods, `_camelCase` for private fields
- **Async/Await**: Use for all I/O operations
- **Dependency Injection**: Constructor injection, null parameter validation
- **XML Documentation**: Required on all public interfaces and methods
- **Error Handling**: Null checks with `ArgumentNullException`, meaningful exceptions

### SOLID Principles

- **Single Responsibility**: Each service handles one domain area
- **Dependency Inversion**: Components depend on interfaces, not concrete implementations
- **Interface Segregation**: Focused, specific interfaces for each service

## Important Implementation Notes

### Database Connection Retry Logic

The application includes retry logic in `Program.cs` (10 retries with 5-second delays) to handle database startup delays in Docker environments.

### Health Checks

- Endpoint: `/health`
- Checks: Database connectivity via EF Core health check
- Added via `builder.Services.AddHealthChecks().AddDbContextCheck<VehicleLogDbContext>()`

### Service Relationship

`ReminderService` depends on `ILogEntryService` - when completing a reminder, it creates a corresponding log entry and, for recurring reminders, the next reminder with the same recurrence. This dependency is injected through the constructor.

### Security

- No hardcoded credentials (all via environment variables)
- `.env` files excluded from Git
- Database user has minimal required privileges
- Docker network isolation between services
- **Authentication**: single-user login with ASP.NET Core Identity (`IdentityDbContext<IdentityUser>` in `VehicleLogDbContext`, `AspNet*` tables) and the Identity application cookie (`LoginPath` = `/account/login`). While no user exists, `/account/setup` creates the one account (`IAccountSetupService`); afterwards it redirects to login and no further accounts can be created
- **Authorization**: a fallback policy requires an authenticated user for every endpoint without explicit metadata, and `Components/_Imports.razor` applies `[Authorize]` to all pages. `Routes.razor` uses `AuthorizeRouteView` with `RedirectToLogin`
- **Anonymous endpoints**: only `/health`, static assets (`MapStaticAssets().AllowAnonymous()`), `/account/login`, `/account/setup` and `/Error` (`[AllowAnonymous]`). `/api/attachments/{id}`, `/api/backup` and `/api/logs/export` require login. New anonymous endpoints must opt in explicitly with `AllowAnonymous`
- **Account pages**: login and setup carry `[ExcludeFromInteractiveRouting]`, so `App.razor` renders them as static SSR (needed to set the auth cookie); every other page stays `InteractiveServer`. Logout is `POST /account/logout` with an antiforgery token
- **Data protection keys**: persisted to `DataProtection:KeysPath` when set (`/app/keys` on the `dataprotection_keys` volume in Docker), so logins survive restarts

## Development Workflow

1. **Setup**: Copy `.env.example` to `.env` and set passwords
2. **Start Services**: Run `.\docker-dev.ps1` (Windows) or `./docker-dev.sh` (Linux/macOS)
3. **Access App**: Navigate to http://localhost:8080
4. **Database Migrations**: Run automatically on startup (or manually via `dotnet ef`)
5. **Testing**: Run `dotnet test GreaseMonkeyJournal.sln` before commits
6. **Reset Environment**: Use `.\reset-docker.ps1` if database state becomes corrupted

## Common Issues

### "Access denied" database errors
Run `.\reset-docker.ps1` to reset the Docker environment and recreate the database with proper credentials.

### Service won't start
Check logs: `docker-compose logs -f greasemonkeyjournal.api`

### Database connection timeouts
Increase `DB_CONNECTION_TIMEOUT` in `.env` file or check if MariaDB container is healthy: `docker-compose ps`
