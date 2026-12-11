using Microsoft.Playwright;
using NUnit.Framework;

namespace GreaseMonkeyJournal.E2ETests.Tests;

[TestFixture]
[Parallelizable(ParallelScope.Self)]
public class HomePageTests : PlaywrightTestBase
{
    [Test]
    public async Task HomePage_LoadsSuccessfully()
    {
        await Page.GotoAsync(BaseUrl);
        await Expect(Page).ToHaveTitleAsync(new Regex("Grease Monkey", RegexOptions.IgnoreCase));
    }

    [Test]
    public async Task HomePage_ShowsNavigationSidebar()
    {
        await Page.GotoAsync(BaseUrl);
        await Expect(Page.Locator("nav.navbar")).ToBeVisibleAsync();
    }

    [Test]
    public async Task HomePage_ShowsVehiclesSectionOrEmptyState()
    {
        await Page.GotoAsync(BaseUrl);
        // Either vehicles are listed or an empty state message is shown
        var hasVehicles = await Page.Locator(".vehicle-card, .card").CountAsync() > 0;
        var hasEmptyState = await Page.Locator(".alert-info").IsVisibleAsync();
        Assert.That(hasVehicles || hasEmptyState, Is.True, "Home page should show vehicles or an empty state message");
    }

    [Test]
    public async Task HomePage_Screenshot_LightMode()
    {
        await Page.GotoAsync(BaseUrl);
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Page.ScreenshotAsync(new() { Path = "screenshots/home-light.png", FullPage = true });
    }

    [Test]
    public async Task HomePage_Screenshot_DarkMode()
    {
        await Page.GotoAsync(BaseUrl);
        // Toggle dark mode via localStorage
        await Page.EvaluateAsync("localStorage.setItem('darkMode', 'true')");
        await Page.ReloadAsync();
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Page.ScreenshotAsync(new() { Path = "screenshots/home-dark.png", FullPage = true });
    }
}
