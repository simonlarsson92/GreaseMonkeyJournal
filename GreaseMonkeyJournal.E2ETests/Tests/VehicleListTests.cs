using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.E2ETests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace GreaseMonkeyJournal.E2ETests.Tests;

public class VehicleListTests(AppHostFixture app, BrowserFixture browser) : E2ETestBase(app, browser)
{
    [E2EFact]
    public Task Vehicles_page_lists_seeded_vehicles() => RunAsync(async page =>
    {
        var vehicles = new[]
        {
            new Vehicle { Make = "Volvo", Model = "240", Year = 1988, Registration = "ABC123", SpeedometerType = SpeedometerType.KM },
            new Vehicle { Make = "Valtra", Model = "N174", Year = 2019, VehicleType = VehicleType.Tractor, Registration = "TRA456", SpeedometerType = SpeedometerType.Hours }
        };
        await App.SeedAsync<IVehicleService>(async service =>
        {
            foreach (var vehicle in vehicles)
                await service.AddAsync(vehicle);
        });

        await page.GotoBlazorAsync("/vehicles");

        foreach (var vehicle in vehicles)
        {
            var row = page.Locator("table tbody tr").Filter(new() { HasText = vehicle.Registration });
            await Expect(row.Locator("td").Nth(0)).ToHaveTextAsync(vehicle.Make);
            await Expect(row.Locator("td").Nth(1)).ToHaveTextAsync(vehicle.Model);
        }
    });
}
