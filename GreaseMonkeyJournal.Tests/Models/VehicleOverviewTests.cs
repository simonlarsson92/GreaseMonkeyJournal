using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class VehicleOverviewTests
{
    private static readonly DateTime Today = new(2026, 6, 15);

    [Fact]
    public void GetLatestReading_ReturnsHighestReading_RegardlessOfDateOrder()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = Today.AddDays(-30), SpeedometerReading = 1000 },
            new() { Date = Today.AddDays(-20), SpeedometerReading = null },
            new() { Date = Today.AddDays(-40), SpeedometerReading = 1500 }
        };

        Assert.Equal(1500m, VehicleOverview.GetLatestReading(entries));
    }

    [Fact]
    public void GetLatestReading_ReturnsNull_WhenAllReadingsAreNull()
    {
        var entries = new List<LogEntry>
        {
            new() { Date = Today, SpeedometerReading = null },
            new() { Date = Today.AddDays(-1), SpeedometerReading = null }
        };

        Assert.Null(VehicleOverview.GetLatestReading(entries));
    }

    [Fact]
    public void GetLatestReading_ReturnsNull_ForEmptyList()
    {
        Assert.Null(VehicleOverview.GetLatestReading(new List<LogEntry>()));
    }

    [Fact]
    public void GetLastService_ReturnsLatestMaintenance_IgnoringRepairsAndUndated()
    {
        var older = new LogEntry { Id = 1, Type = "maintenance", Date = Today.AddDays(-60) };
        var latest = new LogEntry { Id = 2, Type = "Maintenance", Date = Today.AddDays(-10) };
        var entries = new List<LogEntry>
        {
            older,
            latest,
            new() { Id = 3, Type = "repair", Date = Today },
            new() { Id = 4, Type = "maintenance", Date = null }
        };

        Assert.Same(latest, VehicleOverview.GetLastService(entries));
    }

    [Fact]
    public void GetLastService_MatchesLowercaseMaintenance()
    {
        var entry = new LogEntry { Id = 1, Type = "maintenance", Date = Today };
        var entries = new List<LogEntry>
        {
            new() { Id = 2, Type = "Maintenance", Date = Today.AddDays(-5) },
            entry
        };

        Assert.Same(entry, VehicleOverview.GetLastService(entries));
    }

    [Fact]
    public void GetLastService_ReturnsNull_WhenNoMaintenanceEntries()
    {
        var entries = new List<LogEntry>
        {
            new() { Type = "repair", Date = Today },
            new() { Type = "maintenance", Date = null }
        };

        Assert.Null(VehicleOverview.GetLastService(entries));
        Assert.Null(VehicleOverview.GetLastService(new List<LogEntry>()));
    }

    [Fact]
    public void GetUpcomingReminders_ExcludesCompleted_OrdersByDueDate_TakesThree()
    {
        var reminders = new List<Reminder>
        {
            new() { Id = 1, DueDate = Today.AddDays(20) },
            new() { Id = 2, DueDate = Today.AddDays(-5), IsCompleted = true },
            new() { Id = 3, DueDate = Today.AddDays(5) },
            new() { Id = 4, DueDate = Today.AddDays(-2) },
            new() { Id = 5, DueDate = Today.AddDays(40) },
            new() { Id = 6, DueDate = Today.AddDays(10) }
        };

        var result = VehicleOverview.GetUpcomingReminders(reminders);

        Assert.Equal(new[] { 4, 3, 6 }, result.Select(r => r.Id));
    }

    [Fact]
    public void GetUpcomingReminders_ReturnsEmpty_WhenAllCompleted()
    {
        var reminders = new List<Reminder>
        {
            new() { Id = 1, DueDate = Today, IsCompleted = true }
        };

        Assert.Empty(VehicleOverview.GetUpcomingReminders(reminders));
    }

    [Fact]
    public void GetRecentEntries_TakesFive_NewestFirst_UndatedLast()
    {
        var entries = new List<LogEntry>
        {
            new() { Id = 1, Date = Today.AddDays(-50) },
            new() { Id = 2, Date = null },
            new() { Id = 3, Date = Today.AddDays(-1) },
            new() { Id = 4, Date = Today.AddDays(-30) },
            new() { Id = 5, Date = Today.AddDays(-10) },
            new() { Id = 6, Date = Today.AddDays(-70) },
            new() { Id = 7, Date = Today.AddDays(-60) }
        };

        var result = VehicleOverview.GetRecentEntries(entries);

        Assert.Equal(new[] { 3, 5, 4, 1, 7 }, result.Select(e => e.Id));
    }

    [Fact]
    public void GetRecentEntries_PutsUndatedEntriesLast()
    {
        var entries = new List<LogEntry>
        {
            new() { Id = 1, Date = null },
            new() { Id = 2, Date = Today.AddDays(-100) },
            new() { Id = 3, Date = Today }
        };

        var result = VehicleOverview.GetRecentEntries(entries);

        Assert.Equal(new[] { 3, 2, 1 }, result.Select(e => e.Id));
    }

    [Fact]
    public void IsOverdue_TrueForUncompletedReminderDueYesterday()
    {
        Assert.True(VehicleOverview.IsOverdue(new Reminder { DueDate = Today.AddDays(-1) }, Today));
    }

    [Fact]
    public void IsOverdue_FalseForToday_Tomorrow_AndCompleted()
    {
        Assert.False(VehicleOverview.IsOverdue(new Reminder { DueDate = Today }, Today));
        Assert.False(VehicleOverview.IsOverdue(new Reminder { DueDate = Today.AddDays(1) }, Today));
        Assert.False(VehicleOverview.IsOverdue(new Reminder { DueDate = Today.AddDays(-1), IsCompleted = true }, Today));
    }

    [Fact]
    public void ResolvePreselectedVehicle_ReturnsMatchingVehicle()
    {
        var vehicles = new List<Vehicle> { new() { Id = 1 }, new() { Id = 2 } };

        var result = VehicleOverview.ResolvePreselectedVehicle("2", vehicles);

        Assert.Same(vehicles[1], result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("999")]
    public void ResolvePreselectedVehicle_ReturnsNull_ForInvalidOrUnknownIds(string? query)
    {
        var vehicles = new List<Vehicle> { new() { Id = 1 }, new() { Id = 2 } };

        Assert.Null(VehicleOverview.ResolvePreselectedVehicle(query, vehicles));
    }
}
