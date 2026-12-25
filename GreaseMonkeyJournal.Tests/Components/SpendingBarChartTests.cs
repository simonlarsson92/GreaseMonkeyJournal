using System.Globalization;
using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;

namespace GreaseMonkeyJournal.Tests.Components;

public class SpendingBarChartTests : BunitContext
{
    private static string Format(decimal amount) =>
        "$" + amount.ToString("0.00", CultureInfo.InvariantCulture);

    [Fact]
    public void RendersOneBarPerChartBar_WithLabelAndFormattedAmount()
    {
        var bars = new List<ChartBar>
        {
            new("2025", new[] { new TypeCost("repair", "Repair", 100m) }, 100m),
            new("2026", new[] { new TypeCost("maintenance", "Maintenance", 50m) }, 50m)
        };

        var cut = Render<SpendingBarChart>(p => p
            .Add(c => c.Bars, bars)
            .Add(c => c.FormatAmount, Format));

        var rendered = cut.FindAll(".spending-chart-bar");
        Assert.Equal(2, rendered.Count);
        Assert.Contains("2025", rendered[0].TextContent);
        Assert.Contains("$100.00", rendered[0].TextContent);
        Assert.Contains("2026", rendered[1].TextContent);
        Assert.Contains("$50.00", rendered[1].TextContent);
    }

    [Fact]
    public void SegmentsUseBadgeColours_AndLegendListsTypesInListOrder()
    {
        var bars = new List<ChartBar>
        {
            new("Jan 2026", new[]
            {
                new TypeCost("repair", "Repair", 30m),
                new TypeCost("maintenance", "Maintenance", 70m)
            }, 100m)
        };

        var cut = Render<SpendingBarChart>(p => p
            .Add(c => c.Bars, bars)
            .Add(c => c.FormatAmount, Format));

        Assert.Equal("Repair: $30.00", cut.Find(".spending-chart-segment.bg-warning").GetAttribute("title"));
        Assert.Equal("Maintenance: $70.00", cut.Find(".spending-chart-segment.bg-success").GetAttribute("title"));
        var legend = cut.FindAll(".spending-chart-legend-item").Select(e => e.TextContent.Trim()).ToList();
        Assert.Equal(new[] { "Repair", "Maintenance" }, legend);
    }

    [Fact]
    public void ScalesHeightsToLargestTotal_AndHandlesAllZero()
    {
        var bars = new List<ChartBar>
        {
            new("A", new[] { new TypeCost("fuel", "Fuel", 50m) }, 50m),
            new("B", new[] { new TypeCost("fuel", "Fuel", 200m) }, 200m),
            new("C", Array.Empty<TypeCost>(), 0m)
        };

        var cut = Render<SpendingBarChart>(p => p
            .Add(c => c.Bars, bars)
            .Add(c => c.FormatAmount, Format));

        var heights = cut.FindAll(".spending-chart-stack").Select(e => e.GetAttribute("style")).ToList();
        Assert.Equal(new[] { "height: 25%", "height: 100%", "height: 0%" }, heights);

        var zero = Render<SpendingBarChart>(p => p
            .Add(c => c.Bars, new List<ChartBar> { new("Z", Array.Empty<TypeCost>(), 0m) })
            .Add(c => c.FormatAmount, Format));

        Assert.Equal("height: 0%", zero.Find(".spending-chart-stack").GetAttribute("style"));
        Assert.Contains("$0.00", zero.Find(".spending-chart-bar").TextContent);
    }
}
