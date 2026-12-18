using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class CreateVehicleTests : BunitContext
{
    private readonly Mock<IVehicleService> _mockVehicleService = new();

    public CreateVehicleTests()
    {
        Services.AddSingleton(_mockVehicleService.Object);
    }

    private IRenderedComponent<CreateVehicle> RenderAndFill()
    {
        var cut = Render<CreateVehicle>();
        cut.Find("#make").Change("Volvo");
        cut.Find("#model").Change("240");
        cut.Find("#year").Change("1990");
        cut.Find("#registration").Change("ABC123");
        return cut;
    }

    [Fact]
    public async Task Submit_WhileSaving_DisablesButtonUntilSaveCompletes()
    {
        var tcs = new TaskCompletionSource();
        _mockVehicleService.Setup(x => x.AddAsync(It.IsAny<Vehicle>())).Returns(tcs.Task);
        var cut = RenderAndFill();

        cut.Find("form").Submit();

        Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled"));

        await cut.InvokeAsync(() => tcs.SetResult());

        cut.WaitForAssertion(() => Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled")));
    }

    [Fact]
    public void Submit_WhenSaveFails_ShowsErrorAndKeepsInput()
    {
        _mockVehicleService.Setup(x => x.AddAsync(It.IsAny<Vehicle>())).ThrowsAsync(new InvalidOperationException("db down"));
        var cut = RenderAndFill();

        cut.Find("form").Submit();

        Assert.Contains("db down", cut.Find(".alert-danger").TextContent);
        Assert.Equal("Volvo", cut.Find("#make").GetAttribute("value"));
        Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
    }
}
