using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class CreateReminderTests : BunitContext
{
    private readonly Mock<IReminderService> _mockReminderService = new();

    public CreateReminderTests()
    {
        Services.AddSingleton(_mockReminderService.Object);
    }

    private IRenderedComponent<CreateReminder> RenderWithVehicle(Vehicle vehicle)
    {
        var vehicleService = new Mock<IVehicleService>();
        vehicleService.Setup(s => s.GetActiveAsync()).ReturnsAsync(new List<Vehicle> { vehicle });

        Services.AddSingleton(vehicleService.Object);

        return Render<CreateReminder>();
    }

    private IRenderedComponent<CreateReminder> RenderAndFill(string description)
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 1, Make = "Toyota", Model = "Corolla", Year = 2020, Registration = "ABC123" });
        cut.Find("#vehicleId").Change("1");
        cut.Find("#description").Change(description);
        cut.Find("#type").Change(LogEntryTypes.All[0].Value);
        return cut;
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

    [Fact]
    public void Submit_WhenSaveSucceeds_NavigatesToReminders()
    {
        _mockReminderService.Setup(x => x.AddReminderAsync(It.IsAny<Reminder>())).Returns(Task.CompletedTask);
        var cut = RenderAndFill("Change oil");

        cut.Find("form").Submit();

        var navigation = Services.GetRequiredService<NavigationManager>();
        Assert.EndsWith("/reminders", navigation.Uri);
        _mockReminderService.Verify(x => x.AddReminderAsync(It.Is<Reminder>(r => r.VehicleId == 1 && r.Description == "Change oil")), Times.Once);
    }

    [Fact]
    public void Submit_WhenSaveFails_StaysOnPageAndKeepsInput()
    {
        _mockReminderService.Setup(x => x.AddReminderAsync(It.IsAny<Reminder>())).ThrowsAsync(new InvalidOperationException("db down"));
        var cut = RenderAndFill("Change oil");
        var navigation = Services.GetRequiredService<NavigationManager>();
        var startUri = navigation.Uri;

        cut.Find("form").Submit();

        Assert.Equal(startUri, navigation.Uri);
        Assert.Contains("db down", cut.Find(".alert-danger").TextContent);
        Assert.Equal("Change oil", cut.Find("#description").GetAttribute("value"));
        Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Submit_WhileSaving_DisablesButtonUntilSaveCompletes()
    {
        var tcs = new TaskCompletionSource();
        _mockReminderService.Setup(x => x.AddReminderAsync(It.IsAny<Reminder>())).Returns(tcs.Task);
        var cut = RenderAndFill("Change oil");

        cut.Find("form").Submit();

        Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled"));
        Assert.NotNull(cut.Find("button[type=submit] .spinner-border"));

        await cut.InvokeAsync(() => tcs.SetResult());

        cut.WaitForAssertion(() => Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled")));
    }
}
