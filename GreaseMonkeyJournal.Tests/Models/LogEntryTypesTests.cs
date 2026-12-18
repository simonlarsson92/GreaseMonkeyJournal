using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class LogEntryTypesTests
{
    [Fact]
    public void All_ContainsSixTypesInOrder()
    {
        Assert.Equal(
            new[] { "repair", "maintenance", "inspection", "fuel", "tyres-parts", "other" },
            LogEntryTypes.All.Select(t => t.Value));
        Assert.Equal(
            new[] { "Repair", "Maintenance", "Inspection", "Fuel", "Tyres/Parts", "Other" },
            LogEntryTypes.All.Select(t => t.Label));
    }

    [Theory]
    [InlineData("tyres-parts", "Tyres/Parts")]
    [InlineData("Maintenance", "Maintenance")]
    [InlineData("FUEL", "Fuel")]
    [InlineData(" repair ", "Repair")]
    [InlineData("oil", "oil")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void GetLabel_ReturnsLabel_CaseInsensitively_AndPassesUnknownThrough(string? type, string expected)
    {
        Assert.Equal(expected, LogEntryTypes.GetLabel(type));
    }

    [Fact]
    public void GetBadgeClass_ReturnsDistinctClassPerType_AndNeutralForUnknown()
    {
        var classes = LogEntryTypes.All.Select(t => LogEntryTypes.GetBadgeClass(t.Value)).ToList();

        Assert.Equal(6, classes.Distinct().Count());
        Assert.Equal("bg-warning", LogEntryTypes.GetBadgeClass("repair"));
        Assert.Equal("bg-success", LogEntryTypes.GetBadgeClass("Maintenance"));
        Assert.Equal(LogEntryTypes.UnknownBadgeClass, LogEntryTypes.GetBadgeClass("oil"));
        Assert.Equal(LogEntryTypes.UnknownBadgeClass, LogEntryTypes.GetBadgeClass(null));
        Assert.DoesNotContain(LogEntryTypes.UnknownBadgeClass, classes);
    }

    [Theory]
    [InlineData("Repair", "repair")]
    [InlineData("TYRES-PARTS", "tyres-parts")]
    [InlineData("oil", "other")]
    [InlineData("", "other")]
    [InlineData(null, "other")]
    public void Normalize_ReturnsCanonicalValue_OrOther(string? type, string expected)
    {
        Assert.Equal(expected, LogEntryTypes.Normalize(type));
    }

    [Fact]
    public void GetCostByType_ListsTypesInUseInOrder_AndCountsUnknownUnderOther()
    {
        var entries = new List<LogEntry>
        {
            new() { Type = "fuel", Cost = 50m },
            new() { Type = "Repair", Cost = 200m },
            new() { Type = "maintenance", Cost = 100m },
            new() { Type = "oil", Cost = 30m },
            new() { Type = "fuel", Cost = 25m }
        };

        var costs = LogEntryTypes.GetCostByType(entries);

        Assert.Equal(new[] { "repair", "maintenance", "fuel", "other" }, costs.Select(c => c.Type));
        Assert.Equal(new[] { "Repair", "Maintenance", "Fuel", "Other" }, costs.Select(c => c.Label));
        Assert.Equal(200m, costs.Single(c => c.Type == "repair").Amount);
        Assert.Equal(75m, costs.Single(c => c.Type == "fuel").Amount);
        Assert.Equal(30m, costs.Single(c => c.Type == "other").Amount);
        Assert.Equal(entries.Sum(e => e.Cost), costs.Sum(c => c.Amount));
    }

    [Fact]
    public void GetCostByType_ReturnsEmpty_ForNoEntries()
    {
        Assert.Empty(LogEntryTypes.GetCostByType(new List<LogEntry>()));
    }

    [Fact]
    public void GetCostByYear_OrdersNewestFirst_FillsMissingTypesWithZero_AndTotalsRows()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = new DateTime(2024, 3, 1), Type = "maintenance", Cost = 100m },
            new() { Date = new DateTime(2024, 8, 1), Type = "fuel", Cost = 40m },
            new() { Date = new DateTime(2025, 2, 1), Type = "inspection", Cost = 60m },
            new() { Date = new DateTime(2025, 5, 1), Type = "Maintenance", Cost = 80m },
            new() { Date = new DateTime(2025, 6, 1), Type = "oil", Cost = 20m },
            new() { Date = null, Type = "repair", Cost = 999m }
        };

        var rows = LogEntryTypes.GetCostByYear(entries);

        Assert.Equal(new[] { 2025, 2024 }, rows.Select(r => r.Year));
        foreach (var row in rows)
        {
            Assert.Equal(
                new[] { "maintenance", "inspection", "fuel", "other" },
                row.Costs.Select(c => c.Type));
            Assert.Equal(row.Total, row.Costs.Sum(c => c.Amount));
        }

        var row2025 = rows[0];
        Assert.Equal(160m, row2025.Total);
        Assert.Equal(80m, row2025.Costs.Single(c => c.Type == "maintenance").Amount);
        Assert.Equal(0m, row2025.Costs.Single(c => c.Type == "fuel").Amount);
        Assert.Equal(20m, row2025.Costs.Single(c => c.Type == "other").Amount);

        var row2024 = rows[1];
        Assert.Equal(140m, row2024.Total);
        Assert.Equal(0m, row2024.Costs.Single(c => c.Type == "inspection").Amount);
        Assert.Equal(0m, row2024.Costs.Single(c => c.Type == "other").Amount);
    }
}
