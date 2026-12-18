using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class ReminderRecurrenceDisplayTests
{
    private static Reminder Recurring(int? days, decimal? units) => new()
    {
        IsRecurring = true,
        RecurrenceIntervalDays = days,
        RecurrenceIntervalSpeedometerUnits = units
    };

    [Fact]
    public void NonRecurring_ReturnsNull()
    {
        var reminder = new Reminder { IsRecurring = false, RecurrenceIntervalDays = 365 };

        Assert.Null(reminder.GetRecurrenceDisplay(SpeedometerType.KM));
    }

    [Fact]
    public void DaysOnly_ReturnsDays()
    {
        Assert.Equal("every 365 days", Recurring(365, null).GetRecurrenceDisplay(SpeedometerType.Hours));
    }

    [Theory]
    [InlineData(SpeedometerType.KM, "every 10000 km")]
    [InlineData(SpeedometerType.Hours, "every 250 h")]
    public void ReadingOnly_ReturnsReadingWithUnit(SpeedometerType type, string expected)
    {
        var units = type == SpeedometerType.KM ? 10000m : 250m;

        Assert.Equal(expected, Recurring(null, units).GetRecurrenceDisplay(type));
    }

    [Fact]
    public void DaysAndReading_JoinsBoth()
    {
        Assert.Equal("every 365 days / 250 h", Recurring(365, 250m).GetRecurrenceDisplay(SpeedometerType.Hours));
    }

    [Fact]
    public void Reading_PrintsWithoutTrailingZeros()
    {
        // Values read back from decimal(65,30) columns carry a large scale
        Assert.Equal("every 250 h", Recurring(null, 250.000000000000000000m).GetRecurrenceDisplay(SpeedometerType.Hours));
    }

    [Fact]
    public void SpeedometerTypeNone_OmitsReading()
    {
        Assert.Equal("every 365 days", Recurring(365, 250m).GetRecurrenceDisplay(SpeedometerType.None));
    }

    [Fact]
    public void SpeedometerTypeNone_ReadingOnly_ReturnsNull()
    {
        Assert.Null(Recurring(null, 250m).GetRecurrenceDisplay(SpeedometerType.None));
    }
}
