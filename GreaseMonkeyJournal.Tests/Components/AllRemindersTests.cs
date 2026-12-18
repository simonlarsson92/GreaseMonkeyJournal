using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class AllRemindersTests : BunitContext
{
    private IRenderedComponent<AllReminders> RenderWithVehicle(Vehicle vehicle)
    {
        var reminderService = new Mock<IReminderService>();
        reminderService.Setup(s => s.GetAllRemindersWithVehicleAsync()).ReturnsAsync(new List<Reminder>
        {
            new() { Id = 1, VehicleId = vehicle.Id, Vehicle = vehicle, Description = "Grease bearings", Type = "maintenance", DueDate = DateTime.Today.AddDays(30) }
        });

        Services.AddSingleton(reminderService.Object);
        Services.AddSingleton(new Mock<IVehicleService>().Object);
        var settings = new Mock<IUserSettingsService>();
        settings.Setup(s => s.GetDisplayFormatterAsync()).ReturnsAsync(new DisplayFormatter("en-US", "USD"));
        Services.AddSingleton(settings.Object);
        JSInterop.Mode = JSRuntimeMode.Loose;

        return Render<AllReminders>();
    }

    [Fact]
    public void SerialNumberVehicle_ShowsSerialInParentheses()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 1, Make = "Husqvarna", Model = "TS 138", VehicleType = VehicleType.Lawnmower, SerialNumber = "SN-12345" });

        var cell = cut.Find("tbody td").TextContent;
        Assert.Contains("(SN-12345)", cell);
        Assert.DoesNotContain("()", cut.Markup);
    }

    [Fact]
    public void RegistrationVehicle_ShowsRegistration()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 2, Make = "Toyota", Model = "Corolla", VehicleType = VehicleType.Car, Registration = "ABC123" });

        Assert.Contains("(ABC123)", cut.Find("tbody td").TextContent);
    }
}
