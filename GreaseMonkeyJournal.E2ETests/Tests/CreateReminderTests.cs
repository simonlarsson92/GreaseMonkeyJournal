using Microsoft.Playwright;
using NUnit.Framework;

namespace GreaseMonkeyJournal.E2ETests.Tests;

[TestFixture]
[Parallelizable(ParallelScope.Self)]
public class CreateReminderTests : PlaywrightTestBase
{
    [Test]
    public async Task CreateReminderPage_LoadsSuccessfully()
    {
        await Page.GotoAsync($"{BaseUrl}/create-reminder");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(Page).ToHaveTitleAsync(new Regex("Create Reminder", RegexOptions.IgnoreCase));
    }

    [Test]
    public async Task CreateReminderPage_ShowsFormOrNoVehiclesMessage()
    {
        await Page.GotoAsync($"{BaseUrl}/create-reminder");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var hasForm = await Page.Locator("form").IsVisibleAsync();
        var hasNoVehiclesAlert = await Page.Locator(".alert-info:has-text('create a vehicle')").IsVisibleAsync();
        Assert.That(hasForm || hasNoVehiclesAlert, Is.True, "Create reminder page should show form or no-vehicles message");
    }

    [Test]
    public async Task CreateReminderPage_FormHasRequiredFields()
    {
        await Page.GotoAsync($"{BaseUrl}/create-reminder");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var hasForm = await Page.Locator("form").IsVisibleAsync();
        if (!hasForm) Assert.Ignore("No vehicles exist — skipping form field validation");

        await Expect(Page.Locator("select#vehicleId")).ToBeVisibleAsync();
        await Expect(Page.Locator("input#description")).ToBeVisibleAsync();
        await Expect(Page.Locator("select#type")).ToBeVisibleAsync();
        await Expect(Page.Locator("input#dueDate")).ToBeVisibleAsync();
    }

    [Test]
    public async Task CreateReminderPage_RecurringCheckbox_IsPresent()
    {
        await Page.GotoAsync($"{BaseUrl}/create-reminder");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var hasForm = await Page.Locator("form").IsVisibleAsync();
        if (!hasForm) Assert.Ignore("No vehicles exist — skipping recurring checkbox check");

        await Expect(Page.Locator("input#isRecurring")).ToBeVisibleAsync();
    }

    [Test]
    public async Task CreateReminderPage_RecurringIntervalFields_HiddenByDefault()
    {
        await Page.GotoAsync($"{BaseUrl}/create-reminder");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var hasForm = await Page.Locator("form").IsVisibleAsync();
        if (!hasForm) Assert.Ignore("No vehicles exist — skipping interval fields check");

        // Interval fields are hidden until recurring is checked
        await Expect(Page.Locator("input#intervalDays")).Not.ToBeVisibleAsync();
    }

    [Test]
    public async Task CreateReminderPage_RecurringIntervalFields_ShownWhenChecked()
    {
        await Page.GotoAsync($"{BaseUrl}/create-reminder");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var hasForm = await Page.Locator("form").IsVisibleAsync();
        if (!hasForm) Assert.Ignore("No vehicles exist — skipping interval fields visibility test");

        await Page.Locator("input#isRecurring").CheckAsync();
        await Expect(Page.Locator("input#intervalDays")).ToBeVisibleAsync();
    }

    [Test]
    public async Task CreateReminderPage_Screenshot()
    {
        await Page.GotoAsync($"{BaseUrl}/create-reminder");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Page.ScreenshotAsync(new() { Path = "screenshots/create-reminder.png", FullPage = true });
    }
}
