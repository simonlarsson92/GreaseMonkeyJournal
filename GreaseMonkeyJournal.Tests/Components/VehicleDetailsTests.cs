using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class VehicleDetailsTests : BunitContext
{
    private const int VehicleId = 1;

    private void RegisterServices(List<LogEntry> entries, DisplayFormatter? formatter = null)
    {
        var vehicles = new Mock<IVehicleService>();
        vehicles.Setup(s => s.GetByIdAsync(VehicleId))
            .ReturnsAsync(new Vehicle { Id = VehicleId, Make = "Volvo", Model = "240", Year = 1990 });
        var logs = new Mock<ILogEntryService>();
        logs.Setup(s => s.GetByVehicleIdAsync(VehicleId)).ReturnsAsync(entries);
        var cards = new Mock<IVehicleInfoCardService>();
        cards.Setup(s => s.GetByVehicleIdAsync(VehicleId)).ReturnsAsync(new List<VehicleInfoCard>());
        var parts = new Mock<IVehiclePartService>();
        parts.Setup(s => s.GetByVehicleIdAsync(VehicleId)).ReturnsAsync(new List<VehiclePart>());
        var reminders = new Mock<IReminderService>();
        reminders.Setup(s => s.GetRemindersForVehicleAsync(VehicleId)).ReturnsAsync(new List<Reminder>());
        var settings = new Mock<IUserSettingsService>();
        settings.Setup(s => s.GetCurrencyCodeAsync()).ReturnsAsync("USD");
        settings.Setup(s => s.GetDisplayFormatterAsync()).ReturnsAsync(formatter ?? new DisplayFormatter("en-US", "USD"));

        Services.AddSingleton(vehicles.Object);
        Services.AddSingleton(logs.Object);
        Services.AddSingleton(cards.Object);
        Services.AddSingleton(parts.Object);
        Services.AddSingleton(reminders.Object);
        Services.AddSingleton(settings.Object);
        Services.AddSingleton(Mock.Of<ILogAttachmentService>());
    }

    private IRenderedComponent<VehicleDetails> RenderPage() =>
        Render<VehicleDetails>(p => p.Add(c => c.VehicleId, VehicleId));

    [Fact]
    public void DatedEntries_RenderYearChartByDefault_AndMonthShowsTwelveBars()
    {
        var thisYear = DateTime.Today.Year;
        RegisterServices(new List<LogEntry>
        {
            new() { Id = 1, VehicleId = VehicleId, Description = "Brakes", Date = new DateTime(thisYear - 1, 3, 1), Type = "repair", Cost = 200m },
            new() { Id = 2, VehicleId = VehicleId, Description = "Oil", Date = DateTime.Today, Type = "maintenance", Cost = 50m }
        });

        var cut = RenderPage();

        Assert.Contains("Spending", cut.Markup);
        var yearButton = cut.FindAll(".btn-group button").Single(b => b.TextContent == "Year");
        Assert.Contains("active", yearButton.ClassList);
        Assert.Equal("true", yearButton.GetAttribute("aria-pressed"));
        var bars = cut.FindAll(".spending-chart .spending-chart-bar");
        Assert.Equal(2, bars.Count);
        Assert.Contains((thisYear - 1).ToString(), bars[0].TextContent);
        Assert.Contains("$200.00", bars[0].TextContent);
        Assert.Contains(thisYear.ToString(), bars[1].TextContent);
        Assert.Contains("$50.00", bars[1].TextContent);
        Assert.NotNull(cut.Find(".spending-chart-segment.bg-warning"));
        Assert.NotNull(cut.Find(".spending-chart-segment.bg-success"));
        Assert.Contains("Cost by Year", cut.Markup);

        cut.FindAll(".btn-group button").Single(b => b.TextContent == "Month").Click();

        var monthBars = cut.FindAll(".spending-chart .spending-chart-bar");
        Assert.Equal(12, monthBars.Count);
        Assert.Contains(DateTime.Today.ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture), monthBars[11].TextContent);
        Assert.Contains("active", cut.FindAll(".btn-group button").Single(b => b.TextContent == "Month").ClassList);

        cut.FindAll(".btn-group button").Single(b => b.TextContent == "Year").Click();

        Assert.Equal(2, cut.FindAll(".spending-chart .spending-chart-bar").Count);
    }

    [Fact]
    public void OnlyUndatedEntries_YearViewShowsNoDatedEntriesMessage()
    {
        RegisterServices(new List<LogEntry>
        {
            new() { Id = 1, VehicleId = VehicleId, Description = "Wipers", Date = null, Type = "other", Cost = 10m }
        });

        var cut = RenderPage();

        Assert.Empty(cut.FindAll(".spending-chart"));
        Assert.Contains("No dated entries", cut.Markup);
    }

    [Fact]
    public void IsoFormat_ShowsEntryDatesAsIso()
    {
        RegisterServices(new List<LogEntry>
        {
            new() { Id = 1, VehicleId = VehicleId, Description = "Oil", Date = new DateTime(2024, 3, 5), Type = "maintenance", Cost = 50m }
        }, new DisplayFormatter("ISO", "USD"));

        var cut = RenderPage();

        Assert.Contains("2024-03-05", cut.Markup);
        Assert.DoesNotContain("3/5/2024", cut.Markup);
    }

    [Fact]
    public void NoLogEntries_RendersNoCostSummaryOrChart()
    {
        RegisterServices(new List<LogEntry>());

        var cut = RenderPage();

        Assert.Empty(cut.FindAll(".spending-chart"));
        Assert.DoesNotContain("Cost Summary", cut.Markup);
    }
}
