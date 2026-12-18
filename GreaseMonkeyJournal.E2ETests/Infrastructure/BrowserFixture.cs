using Microsoft.Playwright;

namespace GreaseMonkeyJournal.E2ETests.Infrastructure;

/// <summary>
/// One Playwright instance and one headless Chromium browser per fixture lifetime.
/// Does nothing unless E2E tests are enabled.
/// </summary>
public sealed class BrowserFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public IBrowser Browser => _browser
        ?? throw new InvalidOperationException("The browser is not running. Set RUN_E2E_TESTS=1.");

    public async Task InitializeAsync()
    {
        if (!E2EFactAttribute.IsEnabled)
            return;

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (_browser is not null)
            await _browser.DisposeAsync();
        _playwright?.Dispose();
    }
}
