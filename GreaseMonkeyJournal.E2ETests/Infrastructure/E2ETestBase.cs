using System.Runtime.CompilerServices;
using Microsoft.Playwright;

namespace GreaseMonkeyJournal.E2ETests.Infrastructure;

/// <summary>
/// Base class for E2E tests. Each test class gets its own app host (clean database)
/// and browser; each test gets a fresh browser context and page with tracing on.
/// </summary>
public abstract class E2ETestBase(AppHostFixture app, BrowserFixture browser)
    : IClassFixture<AppHostFixture>, IClassFixture<BrowserFixture>
{
    /// <summary>Where a failing test's trace zip and screenshot are written.</summary>
    public static string ArtifactsDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "playwright-artifacts");

    protected AppHostFixture App { get; } = app;

    /// <summary>
    /// Runs a test body against a new page. On failure, saves
    /// <c>&lt;Class&gt;.&lt;Test&gt;.zip</c> (trace) and <c>.png</c> (screenshot) to <see cref="ArtifactsDirectory"/>.
    /// </summary>
    protected async Task RunAsync(Func<IPage, Task> test, [CallerMemberName] string testName = "")
    {
        await using var context = await browser.Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = App.BaseUrl });
        await context.Tracing.StartAsync(new TracingStartOptions { Title = testName, Screenshots = true, Snapshots = true });
        var page = await context.NewPageAsync();

        try
        {
            await page.SignInAsync(AppHostFixture.UserEmail, AppHostFixture.UserPassword);
            await test(page);
            await context.Tracing.StopAsync();
        }
        catch
        {
            Directory.CreateDirectory(ArtifactsDirectory);
            var artifactPath = Path.Combine(ArtifactsDirectory, $"{GetType().Name}.{testName}");
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = artifactPath + ".png", FullPage = true });
            await context.Tracing.StopAsync(new TracingStopOptions { Path = artifactPath + ".zip" });
            throw;
        }
    }
}
