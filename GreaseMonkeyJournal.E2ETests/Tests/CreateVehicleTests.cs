using GreaseMonkeyJournal.E2ETests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace GreaseMonkeyJournal.E2ETests.Tests;

public class CreateVehicleTests(AppHostFixture app, BrowserFixture browser) : E2ETestBase(app, browser)
{
    [E2EFact]
    public Task Creating_a_vehicle_shows_it_in_the_vehicle_list() => RunAsync(async page =>
    {
        await page.GotoBlazorAsync("/create-vehicle");

        await page.FillFieldAsync("#make", "Saab");
        await page.FillFieldAsync("#model", "900 Turbo");
        await page.FillFieldAsync("#year", "1991");
        await page.FillFieldAsync("#vehicleType", "Car");
        await page.FillFieldAsync("#registration", "SAA900");
        await page.FillFieldAsync("#speedometerType", "KM");

        await page.SubmitAndWaitForTextAsync("main form button[type=submit]", "Vehicle created successfully!");

        await page.GotoBlazorAsync("/vehicles");

        var row = page.Locator("table tbody tr").Filter(new() { HasText = "SAA900" });
        await Expect(row.Locator("td").Nth(0)).ToHaveTextAsync("Saab");
        await Expect(row.Locator("td").Nth(1)).ToHaveTextAsync("900 Turbo");
    });
}
