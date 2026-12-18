using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class ReminderNextDueDefaultsTests
{
    private static readonly DateTime Today = new(2026, 6, 1);

    private static Reminder Recurring(int? days, decimal? units) => new()
    {
        IsRecurring = true,
        RecurrenceIntervalDays = days,
        RecurrenceIntervalSpeedometerUnits = units
    };

    [Fact]
    public void DayInterval_AddsIntervalToLogDate()
    {
        var logDate = Today.AddDays(-3);

        Assert.Equal(logDate.AddDays(365), Recurring(365, null).GetDefaultNextDueDate(logDate, Today));
    }

    [Fact]
    public void ReadingOnly_DueDateIsTodayPlus30()
    {
        Assert.Equal(Today.AddDays(30), Recurring(null, 250m).GetDefaultNextDueDate(Today.AddDays(-3), Today));
    }

    [Fact]
    public void NonRecurring_DueDateIsTodayPlus30_AndNoReading()
    {
        var reminder = new Reminder { IsRecurring = false, RecurrenceIntervalDays = 365, RecurrenceIntervalSpeedometerUnits = 250m };

        Assert.Equal(Today.AddDays(30), reminder.GetDefaultNextDueDate(Today.AddDays(-3), Today));
        Assert.Null(reminder.GetDefaultNextDueSpeedometerReading(1000m, SpeedometerType.Hours));
    }

    [Fact]
    public void ReadingInterval_AddsIntervalToReading()
    {
        Assert.Equal(1250m, Recurring(null, 250m).GetDefaultNextDueSpeedometerReading(1000m, SpeedometerType.Hours));
    }

    [Fact]
    public void DaysAndReading_ComputesBoth()
    {
        var reminder = Recurring(365, 250m);

        Assert.Equal(Today.AddDays(365), reminder.GetDefaultNextDueDate(Today, Today));
        Assert.Equal(1250m, reminder.GetDefaultNextDueSpeedometerReading(1000m, SpeedometerType.Hours));
    }

    [Fact]
    public void MissingReading_ReturnsNull()
    {
        Assert.Null(Recurring(365, 250m).GetDefaultNextDueSpeedometerReading(null, SpeedometerType.KM));
    }

    [Fact]
    public void DayIntervalOnly_ReturnsNullReading()
    {
        Assert.Null(Recurring(365, null).GetDefaultNextDueSpeedometerReading(1000m, SpeedometerType.KM));
    }

    [Fact]
    public void SpeedometerTypeNone_ReturnsNullReading()
    {
        Assert.Null(Recurring(365, 250m).GetDefaultNextDueSpeedometerReading(1000m, SpeedometerType.None));
    }
}
