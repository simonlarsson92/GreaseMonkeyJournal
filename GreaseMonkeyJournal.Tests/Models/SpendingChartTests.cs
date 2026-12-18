using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class SpendingChartTests
{
    private static readonly DateTime Today = new(2026, 6, 15);

    [Fact]
    public void GetYearBars_GroupsByYear_OldestFirst_AndSkipsYearsWithoutEntries()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = new DateTime(2025, 3, 1), Type = "repair", Cost = 100m },
            new() { Date = new DateTime(2022, 7, 1), Type = "maintenance", Cost = 40m },
            new() { Date = new DateTime(2025, 11, 1), Type = "maintenance", Cost = 60m }
        };

        var bars = SpendingChart.GetYearBars(entries);

        Assert.Equal(new[] { "2022", "2025" }, bars.Select(b => b.Label));
        Assert.Equal(new[] { 40m, 160m }, bars.Select(b => b.Total));
    }

    [Fact]
    public void GetYearBars_SkipsUndatedEntries()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = null, Type = "repair", Cost = 500m },
            new() { Date = new DateTime(2024, 1, 1), Type = "repair", Cost = 10m }
        };

        var bar = Assert.Single(SpendingChart.GetYearBars(entries));
        Assert.Equal("2024", bar.Label);
        Assert.Equal(10m, bar.Total);
    }

    [Fact]
    public void GetYearBars_ReturnsEmpty_WhenNoEntryIsDated()
    {
        var entries = new List<LogEntry> { new() { Date = null, Type = "repair", Cost = 5m } };

        Assert.Empty(SpendingChart.GetYearBars(entries));
    }

    [Fact]
    public void GetMonthBars_ReturnsTwelveZeroFilledBars_EndingAtTodaysMonth()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = new DateTime(2026, 6, 1), Type = "fuel", Cost = 30m },
            new() { Date = new DateTime(2025, 7, 31), Type = "fuel", Cost = 20m }
        };

        var bars = SpendingChart.GetMonthBars(entries, Today);

        Assert.Equal(12, bars.Count);
        Assert.Equal(
            new[]
            {
                "Jul 2025", "Aug 2025", "Sep 2025", "Oct 2025", "Nov 2025", "Dec 2025",
                "Jan 2026", "Feb 2026", "Mar 2026", "Apr 2026", "May 2026", "Jun 2026"
            },
            bars.Select(b => b.Label));
        Assert.Equal(20m, bars[0].Total);
        Assert.Equal(30m, bars[11].Total);
        Assert.All(bars.Skip(1).Take(10), b =>
        {
            Assert.Equal(0m, b.Total);
            Assert.Empty(b.Segments);
        });
    }

    [Fact]
    public void GetMonthBars_ReturnsTwelveZeroBars_ForNoEntries()
    {
        var bars = SpendingChart.GetMonthBars(new List<LogEntry>(), Today);

        Assert.Equal(12, bars.Count);
        Assert.All(bars, b => Assert.Equal(0m, b.Total));
    }

    [Fact]
    public void GetMonthBars_SkipsUndatedEntries()
    {
        var entries = new List<LogEntry> { new() { Date = null, Type = "repair", Cost = 99m } };

        Assert.All(SpendingChart.GetMonthBars(entries, Today), b => Assert.Equal(0m, b.Total));
    }

    [Fact]
    public void GetMonthBars_ExcludesEntriesOlderThanTwelveMonths_AndAfterTodaysMonth()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = new DateTime(2025, 6, 30), Type = "repair", Cost = 1000m },
            new() { Date = new DateTime(2026, 7, 1), Type = "repair", Cost = 2000m },
            new() { Date = new DateTime(2026, 6, 30), Type = "repair", Cost = 5m }
        };

        var bars = SpendingChart.GetMonthBars(entries, Today);

        Assert.Equal(5m, bars.Sum(b => b.Total));
        Assert.Equal(5m, bars[11].Total);
    }

    [Fact]
    public void Segments_SplitCostByType_CountUnknownAsOther_AndSumToTotal()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = new DateTime(2026, 5, 2), Type = "Maintenance", Cost = 80m },
            new() { Date = new DateTime(2026, 5, 9), Type = "repair", Cost = 120m },
            new() { Date = new DateTime(2026, 5, 20), Type = "maintenance", Cost = 20m },
            new() { Date = new DateTime(2026, 5, 21), Type = "oil", Cost = 15m }
        };

        var monthBar = SpendingChart.GetMonthBars(entries, Today)[10];
        var yearBar = Assert.Single(SpendingChart.GetYearBars(entries));

        foreach (var bar in new[] { monthBar, yearBar })
        {
            Assert.Equal(new[] { "repair", "maintenance", "other" }, bar.Segments.Select(s => s.Type));
            Assert.Equal(120m, bar.Segments.Single(s => s.Type == "repair").Amount);
            Assert.Equal(100m, bar.Segments.Single(s => s.Type == "maintenance").Amount);
            Assert.Equal(15m, bar.Segments.Single(s => s.Type == "other").Amount);
            Assert.Equal(235m, bar.Total);
            Assert.Equal(bar.Total, bar.Segments.Sum(s => s.Amount));
        }
        Assert.Equal("May 2026", monthBar.Label);
    }
}
