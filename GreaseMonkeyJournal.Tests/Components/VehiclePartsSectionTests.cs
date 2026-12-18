using System.Globalization;
using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class VehiclePartsSectionTests : BunitContext
{
    private readonly Mock<IVehiclePartService> _partService = new();

    public VehiclePartsSectionTests()
    {
        Services.AddSingleton(_partService.Object);
    }

    private static string FakeCurrency(decimal amount) =>
        "kr " + amount.ToString("0.00", CultureInfo.InvariantCulture);

    private IRenderedComponent<VehiclePartsSection> RenderSection(List<string>? messages = null) =>
        Render<VehiclePartsSection>(p => p
            .Add(c => c.VehicleId, 7)
            .Add(c => c.FormatCurrency, FakeCurrency)
            .Add(c => c.OnChanged, (string message) => messages?.Add(message)));

    [Fact]
    public void ShowsEmptyState_WhenVehicleHasNoParts()
    {
        _partService.Setup(s => s.GetByVehicleIdAsync(7)).ReturnsAsync(new List<VehiclePart>());

        var cut = RenderSection();

        Assert.Contains("Parts & consumables (0)", cut.Find(".card-title").TextContent);
        Assert.Contains("No parts added yet", cut.Find(".alert-info").TextContent);
        Assert.Empty(cut.FindAll("tbody tr"));
    }

    [Fact]
    public void RendersRowPerPart_WithFormattedValues()
    {
        _partService.Setup(s => s.GetByVehicleIdAsync(7)).ReturnsAsync(new List<VehiclePart>
        {
            new() { Id = 1, VehicleId = 7, Name = "Engine oil", PartNumber = "5W30-5L", Supplier = "Biltema", LastPrice = 299m, QuantityPerService = 4.500m, Unit = "L" },
            new() { Id = 2, VehicleId = 7, Name = "Oil filter", PartNumber = "OF-1", Supplier = "Mekonomen", LastPrice = 89.5m, QuantityPerService = 1m, Unit = "pcs" }
        });

        var cut = RenderSection();

        Assert.Contains("Parts & consumables (2)", cut.Find(".card-title").TextContent);
        Assert.Empty(cut.FindAll(".alert-info"));
        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);

        var first = rows[0].QuerySelectorAll("td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Equal("Engine oil", first[0]);
        Assert.Equal("5W30-5L", first[1]);
        Assert.Equal("Biltema", first[2]);
        Assert.Equal("kr 299.00", first[3]);
        Assert.Equal("4.5 L", first[4]);

        var second = rows[1].QuerySelectorAll("td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Equal("Oil filter", second[0]);
        Assert.Equal("kr 89.50", second[3]);
        Assert.Equal("1 pcs", second[4]);
    }

    [Fact]
    public void SubmittingAddForm_CallsAddAsyncWithVehicleIdAndFields()
    {
        _partService.Setup(s => s.GetByVehicleIdAsync(7)).ReturnsAsync(new List<VehiclePart>());
        VehiclePart? added = null;
        _partService.Setup(s => s.AddAsync(It.IsAny<VehiclePart>()))
            .Callback<VehiclePart>(p => added = p)
            .Returns(Task.CompletedTask);
        var messages = new List<string>();

        var cut = RenderSection(messages);
        cut.Find("#partName").Change("Engine oil");
        cut.Find("#partNumber").Change("5W30-5L");
        cut.Find("#partSupplier").Change("Biltema");
        cut.Find("#partLastPrice").Change("299");
        cut.Find("#partQuantity").Change("4.5");
        cut.Find("#partUnit").Change("L");
        cut.Find("#partNotes").Change("Fully synthetic");
        cut.Find("form").Submit();

        _partService.Verify(s => s.AddAsync(It.IsAny<VehiclePart>()), Times.Once);
        Assert.NotNull(added);
        Assert.Equal(7, added.VehicleId);
        Assert.Equal("Engine oil", added.Name);
        Assert.Equal("5W30-5L", added.PartNumber);
        Assert.Equal("Biltema", added.Supplier);
        Assert.Equal(299m, added.LastPrice);
        Assert.Equal(4.5m, added.QuantityPerService);
        Assert.Equal("L", added.Unit);
        Assert.Equal("Fully synthetic", added.Notes);
        Assert.Equal(new[] { "Part added successfully!" }, messages);
        _partService.Verify(s => s.GetByVehicleIdAsync(7), Times.Exactly(2));
    }

    [Fact]
    public void SubmittingAddForm_WithNegativePrice_DoesNotCallAddAsync()
    {
        _partService.Setup(s => s.GetByVehicleIdAsync(7)).ReturnsAsync(new List<VehiclePart>());

        var cut = RenderSection();
        cut.Find("#partName").Change("Engine oil");
        cut.Find("#partLastPrice").Change("-5");
        cut.Find("form").Submit();

        _partService.Verify(s => s.AddAsync(It.IsAny<VehiclePart>()), Times.Never);
        Assert.Contains("Last price cannot be negative.", cut.Find(".validation-message").TextContent);
    }

    [Fact]
    public void ConfirmedDelete_CallsDeleteAsyncWithPartId()
    {
        _partService.Setup(s => s.GetByVehicleIdAsync(7)).ReturnsAsync(new List<VehiclePart>
        {
            new() { Id = 42, VehicleId = 7, Name = "Engine oil" }
        });
        _partService.Setup(s => s.DeleteAsync(42)).Returns(Task.CompletedTask);
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(true);
        var messages = new List<string>();

        var cut = RenderSection(messages);
        cut.Find("button[title='Delete']").Click();

        _partService.Verify(s => s.DeleteAsync(42), Times.Once);
        Assert.Equal(new[] { "Part deleted." }, messages);
    }

    [Fact]
    public void DeclinedDelete_DoesNotCallDeleteAsync()
    {
        _partService.Setup(s => s.GetByVehicleIdAsync(7)).ReturnsAsync(new List<VehiclePart>
        {
            new() { Id = 42, VehicleId = 7, Name = "Engine oil" }
        });
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(false);

        var cut = RenderSection();
        cut.Find("button[title='Delete']").Click();

        _partService.Verify(s => s.DeleteAsync(It.IsAny<int>()), Times.Never);
    }
}
