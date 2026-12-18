using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class CreateReminderTests : BunitContext
{
    private IRenderedComponent<CreateReminder> RenderWithVehicle(Vehicle vehicle)
    {
        var vehicleService = new Mock<IVehicleService>();
        vehicleService.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<Vehicle> { vehicle });

        Services.AddSingleton(vehicleService.Object);
        Services.AddSingleton(new Mock<IReminderService>().Object);

        return Render<CreateReminder>();
    }

    [Fact]
    public void SerialNumberVehicle_ShowsSerialInOption()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 1, Year = 2019, Make = "Husqvarna", Model = "TS 138", VehicleType = VehicleType.Lawnmower, SerialNumber = "SN-12345" });

        var option = cut.Find("#vehicleId option[value='1']").TextContent;
        Assert.Contains("(SN-12345)", option);
        Assert.DoesNotContain("()", cut.Markup);
    }

    [Fact]
    public void RegistrationVehicle_ShowsRegistrationInOption()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 2, Year = 2020, Make = "Toyota", Model = "Corolla", VehicleType = VehicleType.Car, Registration = "ABC123" });

        Assert.Contains("(ABC123)", cut.Find("#vehicleId option[value='2']").TextContent);
    }
}
