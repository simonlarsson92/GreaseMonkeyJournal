using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class ReminderStatusFilterTests
{
    private static readonly DateTime Today = new(2026, 6, 15);

    private static Reminder Due(int daysFromToday, bool completed = false) => new()
    {
        DueDate = Today.AddDays(daysFromToday),
        IsCompleted = completed
    };

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(7, false)]
    [InlineData(8, false)]
    public void IsOverdue_BoundaryDays(int days, bool expected)
    {
        Assert.Equal(expected, ReminderStatusFilter.IsOverdue(Due(days), Today));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void IsDueSoon_BoundaryDays(int days, bool expected)
    {
        Assert.Equal(expected, ReminderStatusFilter.IsDueSoon(Due(days), Today));
    }

    [Fact]
    public void IsOverdue_DueEarlierToday_WithTimeOfDay_IsNotOverdue()
    {
        var reminder = new Reminder { DueDate = Today.AddHours(9) };

        Assert.False(ReminderStatusFilter.IsOverdue(reminder, Today));
        Assert.True(ReminderStatusFilter.IsDueSoon(reminder, Today));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(8)]
    public void CompletedReminder_MatchesNoDateBasedFilter(int days)
    {
        var reminder = Due(days, completed: true);

        Assert.False(ReminderStatusFilter.IsOverdue(reminder, Today));
        Assert.False(ReminderStatusFilter.IsDueSoon(reminder, Today));
        Assert.False(ReminderStatusFilter.Matches(reminder, ReminderStatus.Overdue, Today));
        Assert.False(ReminderStatusFilter.Matches(reminder, ReminderStatus.DueSoon, Today));
        Assert.False(ReminderStatusFilter.Matches(reminder, ReminderStatus.Pending, Today));
        Assert.True(ReminderStatusFilter.Matches(reminder, ReminderStatus.Completed, Today));
        Assert.True(ReminderStatusFilter.Matches(reminder, ReminderStatus.All, Today));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(20)]
    public void PendingReminder_MatchesPendingAndAll_NotCompleted(int days)
    {
        var reminder = Due(days);

        Assert.True(ReminderStatusFilter.Matches(reminder, ReminderStatus.Pending, Today));
        Assert.True(ReminderStatusFilter.Matches(reminder, ReminderStatus.All, Today));
        Assert.False(ReminderStatusFilter.Matches(reminder, ReminderStatus.Completed, Today));
    }

    [Fact]
    public void Matches_OverdueAndDueSoon_FollowHelperRules()
    {
        Assert.True(ReminderStatusFilter.Matches(Due(-1), ReminderStatus.Overdue, Today));
        Assert.False(ReminderStatusFilter.Matches(Due(-1), ReminderStatus.DueSoon, Today));
        Assert.True(ReminderStatusFilter.Matches(Due(3), ReminderStatus.DueSoon, Today));
        Assert.False(ReminderStatusFilter.Matches(Due(3), ReminderStatus.Overdue, Today));
        Assert.False(ReminderStatusFilter.Matches(Due(20), ReminderStatus.DueSoon, Today));
    }

    [Theory]
    [InlineData("pending", ReminderStatus.Pending)]
    [InlineData("overdue", ReminderStatus.Overdue)]
    [InlineData("due-soon", ReminderStatus.DueSoon)]
    [InlineData("completed", ReminderStatus.Completed)]
    [InlineData("all", ReminderStatus.All)]
    [InlineData("OverDue", ReminderStatus.Overdue)]
    [InlineData("DUE-SOON", ReminderStatus.DueSoon)]
    [InlineData("Completed", ReminderStatus.Completed)]
    [InlineData(null, ReminderStatus.Pending)]
    [InlineData("", ReminderStatus.Pending)]
    [InlineData("bogus", ReminderStatus.Pending)]
    [InlineData("duesoon", ReminderStatus.Pending)]
    public void Parse_MapsQueryValues(string? value, ReminderStatus expected)
    {
        Assert.Equal(expected, ReminderStatusFilter.Parse(value));
    }

    [Theory]
    [InlineData(ReminderStatus.Pending, "pending")]
    [InlineData(ReminderStatus.Overdue, "overdue")]
    [InlineData(ReminderStatus.DueSoon, "due-soon")]
    [InlineData(ReminderStatus.Completed, "completed")]
    [InlineData(ReminderStatus.All, "all")]
    public void ToQueryValue_RoundTripsWithParse(ReminderStatus status, string expected)
    {
        Assert.Equal(expected, ReminderStatusFilter.ToQueryValue(status));
        Assert.Equal(status, ReminderStatusFilter.Parse(expected));
    }
}
