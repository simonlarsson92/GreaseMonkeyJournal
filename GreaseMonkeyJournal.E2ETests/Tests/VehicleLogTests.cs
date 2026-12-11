using Microsoft.Playwright;
using NUnit.Framework;

namespace GreaseMonkeyJournal.E2ETests.Tests;

[TestFixture]
[Parallelizable(ParallelScope.Self)]
public class VehicleLogTests : PlaywrightTestBase
{
    [Test]
    public async Task VehicleLogAllVehicles_LoadsSuccessfully()
    {
        await Page.GotoAsync($"{BaseUrl}/vehicle/logs");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        // Page should load without error
        await Expect(Page.Locator(".alert-danger")).Not.ToBeVisibleAsync();
    }

    [Test]
    public async Task VehicleLogAllVehicles_ShowsLogTableOrEmptyState()
    {
        await Page.GotoAsync($"{BaseUrl}/vehicle/logs");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var hasTable = await Page.Locator("table.table").IsVisibleAsync();
        var hasEmptyState = await Page.Locator(".alert-info").IsVisibleAsync();
        Assert.That(hasTable || hasEmptyState, Is.True, "Log page should show a table or empty state");
    }

    [Test]
    public async Task VehicleLogAllVehicles_HasAddLogEntryButton()
    {
        await Page.GotoAsync($"{BaseUrl}/vehicle/logs");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(Page.Locator("button:has-text('Add Log Entry')")).ToBeVisibleAsync();
    }

    [Test]
    public async Task VehicleLogAllVehicles_ExportCsvButton_NotVisibleOnAllVehiclesView()
    {
        await Page.GotoAsync($"{BaseUrl}/vehicle/logs");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        // Export CSV is only shown in single-vehicle mode
        await Expect(Page.Locator("button:has-text('Export CSV')")).Not.ToBeVisibleAsync();
    }

    [Test]
    public async Task VehicleLogAllVehicles_Screenshot()
    {
        await Page.GotoAsync($"{BaseUrl}/vehicle/logs");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Page.ScreenshotAsync(new() { Path = "screenshots/vehicle-log.png", FullPage = true });
    }
}
