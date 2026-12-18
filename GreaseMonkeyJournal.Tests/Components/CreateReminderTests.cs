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
        var mockVehicleService = new Mock<IVehicleService>();
        mockVehicleService.Setup(x => x.GetAllAsync()).ReturnsAsync(new List<Vehicle>
        {
            new() { Id = 1, Make = "Toyota", Model = "Corolla", Year = 2020, Registration = "ABC123" }
        });
        Services.AddSingleton(mockVehicleService.Object);
        Services.AddSingleton(_mockReminderService.Object);
    }

    private IRenderedComponent<CreateReminder> RenderAndFill(string description)
    {
        var cut = Render<CreateReminder>();
        cut.Find("#vehicleId").Change("1");
        cut.Find("#description").Change(description);
        cut.Find("#type").Change(LogEntryTypes.All[0].Value);
        return cut;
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
