using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class HomeTests : BunitContext
{
    private IRenderedComponent<Home> RenderWithVehicle(Vehicle vehicle)
    {
        var vehicleService = new Mock<IVehicleService>();
        vehicleService.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<Vehicle> { vehicle });
        var logEntryService = new Mock<ILogEntryService>();
        logEntryService.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<LogEntry>());
        var reminderService = new Mock<IReminderService>();
        reminderService.Setup(s => s.GetAllRemindersWithVehicleAsync()).ReturnsAsync(new List<Reminder>());

        Services.AddSingleton(vehicleService.Object);
        Services.AddSingleton(logEntryService.Object);
        Services.AddSingleton(reminderService.Object);

        return Render<Home>();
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
