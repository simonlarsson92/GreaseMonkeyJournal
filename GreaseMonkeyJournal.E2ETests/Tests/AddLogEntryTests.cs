using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace GreaseMonkeyJournal.E2ETests.Tests;

public class AddLogEntryTests(AppHostFixture app, BrowserFixture browser) : E2ETestBase(app, browser)
{
    [E2EFact]
    public Task Adding_a_log_entry_shows_it_in_the_vehicle_log() => RunAsync(async page =>
    {
        var vehicle = new Vehicle { Make = "Ford", Model = "Transit", Year = 2017, VehicleType = VehicleType.Truck, Registration = "FRD170" };
        await App.SeedAsync<IVehicleService>(service => service.AddAsync(vehicle));

        await page.GotoBlazorAsync($"/vehicle/{vehicle.Id}/logs");

        await page.GetByRole(AriaRole.Button, new() { Name = "Add Log Entry" }).ClickAsync();
        await Expect(page.Locator("#addLogEntryModal")).ToBeVisibleAsync();

        // The dialog preselects the page's vehicle
        await Expect(page.Locator("#vehicleSelect")).ToHaveValueAsync(vehicle.Id.ToString());
        await page.FillFieldAsync("#description", "Replaced brake pads");
        await page.FillFieldAsync("#type", "repair");
        await page.FillFieldAsync("#cost", "149.90");

        await page.SubmitAndWaitForAsync(
            "#addLogEntryModal button[type=submit]",
            page.Locator("table tbody tr").Filter(new() { HasText = "Replaced brake pads" }));
    });
}
