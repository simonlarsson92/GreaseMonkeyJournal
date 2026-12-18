using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class HomeTests : BunitContext
{
    private void RegisterServices(List<Vehicle> vehicles, List<LogEntry> entries)
    {
        var vehicleService = new Mock<IVehicleService>();
        vehicleService.Setup(s => s.GetAllAsync()).ReturnsAsync(vehicles);
        var logs = new Mock<ILogEntryService>();
        logs.Setup(s => s.GetAllAsync()).ReturnsAsync(entries);
        var reminders = new Mock<IReminderService>();
        reminders.Setup(s => s.GetAllRemindersWithVehicleAsync()).ReturnsAsync(new List<Reminder>());
        var settings = new Mock<IUserSettingsService>();
        settings.Setup(s => s.GetCurrencyCodeAsync()).ReturnsAsync("USD");
        settings.Setup(s => s.GetDisplayFormatterAsync()).ReturnsAsync(new DisplayFormatter("en-US", "USD"));

        Services.AddSingleton(vehicleService.Object);
        Services.AddSingleton(logs.Object);
        Services.AddSingleton(reminders.Object);
        Services.AddSingleton(settings.Object);
    }

    private IRenderedComponent<Home> RenderWithVehicle(Vehicle vehicle)
    {
        RegisterServices(new List<Vehicle> { vehicle }, new List<LogEntry>());
        return Render<Home>();
    }

    private static List<Vehicle> TwoVehicles() => new()
    {
        new() { Id = 1, Make = "Volvo", Model = "240", Year = 1990 },
        new() { Id = 2, Make = "John Deere", Model = "6120M", Year = 2018 }
    };

    [Fact]
    public void WithSpendInLastTwelveMonths_ShowsSpendingCardWithFleetTotalAndChart()
    {
        RegisterServices(TwoVehicles(), new List<LogEntry>
        {
            new() { Id = 1, VehicleId = 1, Description = "Oil", Date = DateTime.Today, Type = "maintenance", Cost = 100m },
            new() { Id = 2, VehicleId = 2, Description = "Hydraulics", Date = DateTime.Today.AddMonths(-2), Type = "repair", Cost = 250.5m },
            new() { Id = 3, VehicleId = 1, Description = "Old", Date = DateTime.Today.AddYears(-3), Type = "repair", Cost = 999m }
        });

        var cut = Render<Home>();

        Assert.Contains("Spending", cut.Markup);
        Assert.Contains("Last 12 months", cut.Markup);
        Assert.Contains("$350.50", cut.Markup);
        Assert.Equal(12, cut.FindAll(".spending-chart .spending-chart-bar").Count);
        Assert.DoesNotContain("No costs recorded in the last 12 months", cut.Markup);
    }

    [Fact]
    public void WithoutSpendInWindow_ShowsNoCostsMessageAndNoChart()
    {
        RegisterServices(TwoVehicles(), new List<LogEntry>
        {
            new() { Id = 1, VehicleId = 1, Description = "Old", Date = DateTime.Today.AddYears(-2), Type = "repair", Cost = 80m }
        });

        var cut = Render<Home>();

        Assert.Contains("No costs recorded in the last 12 months", cut.Markup);
        Assert.Empty(cut.FindAll(".spending-chart"));
    }

    [Fact]
    public void WithoutVehicles_ShowsWelcomeBannerAndNoSpendingCard()
    {
        RegisterServices(new List<Vehicle>(), new List<LogEntry>());

        var cut = Render<Home>();

        Assert.Contains("Welcome to Grease Monkey Journal", cut.Markup);
        Assert.DoesNotContain("Last 12 months", cut.Markup);
        Assert.Empty(cut.FindAll(".spending-chart"));
    }

    [Fact]
    public void SerialNumberVehicle_ShowsSerialNumberLine()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 1, Year = 2019, Make = "Husqvarna", Model = "TS 138", VehicleType = VehicleType.Lawnmower, SerialNumber = "SN-12345" });

        var line = cut.Find(".list-group-item-action small.text-muted").TextContent;
        Assert.Equal("S/N SN-12345", line);
        Assert.Contains("SN-12345", cut.Markup);
        Assert.DoesNotContain("()", cut.Markup);
    }

    [Fact]
    public void RegistrationVehicle_ShowsRegistrationLine()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 2, Year = 2020, Make = "Toyota", Model = "Corolla", VehicleType = VehicleType.Car, Registration = "ABC123" });

        Assert.Equal("ABC123", cut.Find(".list-group-item-action small.text-muted").TextContent);
    }
}
