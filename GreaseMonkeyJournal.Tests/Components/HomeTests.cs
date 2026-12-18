using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using GreaseMonkeyJournal.Api.Components.Services;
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

        Services.AddSingleton(vehicleService.Object);
        Services.AddSingleton(logs.Object);
        Services.AddSingleton(reminders.Object);
        Services.AddSingleton(settings.Object);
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
}
