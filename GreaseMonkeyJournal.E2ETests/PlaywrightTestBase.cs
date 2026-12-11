using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace GreaseMonkeyJournal.E2ETests;

/// <summary>
/// Base class for all Playwright E2E tests.
///
/// Setup:
///   1. Build the solution: dotnet build
///   2. Install browsers: pwsh GreaseMonkeyJournal.E2ETests/bin/Debug/net10.0/playwright.ps1 install
///   3. Start the app: dotnet run --project GreaseMonkeyJournal.Api
///   4. Run tests: dotnet test GreaseMonkeyJournal.E2ETests
///
/// Override the base URL via environment variable:
///   TEST_BASE_URL=http://localhost:5000 dotnet test
///
/// For CI/CD, add a step to start the app before running tests, then set TEST_BASE_URL.
/// </summary>
public abstract class PlaywrightTestBase : PageTest
{
    protected static string BaseUrl =>
        Environment.GetEnvironmentVariable("TEST_BASE_URL") ?? "http://localhost:5000";

    public override BrowserNewContextOptions ContextOptions() => new()
    {
        ViewportSize = new() { Width = 1280, Height = 800 },
        IgnoreHTTPSErrors = true
    };
}
