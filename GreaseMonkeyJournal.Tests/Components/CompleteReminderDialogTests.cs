using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class CompleteReminderDialogTests : BunitContext
{
    private readonly Mock<IReminderService> _reminderService = new();

    public CompleteReminderDialogTests()
    {
        Services.AddSingleton(_reminderService.Object);
    }

    private IRenderedComponent<CompleteReminderDialog> RenderDialog(
        Reminder reminder,
        SpeedometerType speedometerType = SpeedometerType.Hours,
        Action? onCompleted = null,
        Action? onCancel = null) =>
        Render<CompleteReminderDialog>(p => p
            .Add(x => x.Reminder, reminder)
            .Add(x => x.SpeedometerType, speedometerType)
            .Add(x => x.OnCompleted, onCompleted ?? (() => { }))
            .Add(x => x.OnCancel, onCancel ?? (() => { })));

    private static Reminder RecurringReminder() => new()
    {
        Id = 7,
        VehicleId = 1,
        Description = "Annual service",
        Type = "maintenance",
        DueDate = DateTime.Today,
        IsRecurring = true,
        RecurrenceIntervalDays = 365,
        RecurrenceIntervalSpeedometerUnits = 250m
    };

    private static Reminder OneOffReminder() => new()
    {
        Id = 8,
        VehicleId = 1,
        Description = "Replace wiper blades",
        Type = "repair",
        DueDate = DateTime.Today
    };

    [Fact]
    public void RecurringReminder_ShowsDefaults()
    {
        var cut = RenderDialog(RecurringReminder());

        Assert.Contains("Complete reminder", cut.Find(".modal-title").TextContent);
        Assert.Contains("Annual service", cut.Markup);
        Assert.Equal("Completed: Annual service", cut.Find("#logDescription").GetAttribute("value"));
        Assert.Equal(DateTime.Today.ToString("yyyy-MM-dd"), cut.Find("#logDate").GetAttribute("value"));
        Assert.Equal("0", cut.Find("#cost").GetAttribute("value"));
        Assert.True(cut.Find("#scheduleNext").HasAttribute("checked"));
        Assert.Equal(DateTime.Today.AddDays(365).ToString("yyyy-MM-dd"), cut.Find("#nextDueDate").GetAttribute("value"));
    }

    [Fact]
    public void RecurringReminder_EnteringReadingComputesNextDueReading()
    {
        var cut = RenderDialog(RecurringReminder());

        cut.Find("#reading").Change("1000");

        Assert.Equal("1250", cut.Find("#nextDueReading").GetAttribute("value"));
    }

    [Fact]
    public void NonRecurringReminder_BoxUnchecked_CheckingShowsTodayPlus30()
    {
        var cut = RenderDialog(OneOffReminder());

        Assert.False(cut.Find("#scheduleNext").HasAttribute("checked"));
        Assert.Empty(cut.FindAll("#nextDueDate"));

        cut.Find("#scheduleNext").Change(true);

        Assert.Equal(DateTime.Today.AddDays(30).ToString("yyyy-MM-dd"), cut.Find("#nextDueDate").GetAttribute("value"));
    }

    [Fact]
    public void Cancel_InvokesOnCancel_WithoutCallingService()
    {
        var cancelled = 0;
        var cut = RenderDialog(OneOffReminder(), onCancel: () => cancelled++);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Cancel").Click();
        cut.Find(".btn-close").Click();

        Assert.Equal(2, cancelled);
        _reminderService.Verify(s => s.CompleteReminderAsync(It.IsAny<int>(), It.IsAny<ReminderCompletion>()), Times.Never);
    }

    [Fact]
    public void Complete_CallsServiceWithEnteredValues_AndInvokesOnCompleted()
    {
        ReminderCompletion? sent = null;
        _reminderService
            .Setup(s => s.CompleteReminderAsync(7, It.IsAny<ReminderCompletion>()))
            .Callback<int, ReminderCompletion>((_, c) => sent = c)
            .Returns(Task.CompletedTask);
        var completed = false;
        var cut = RenderDialog(RecurringReminder(), onCompleted: () => completed = true);

        cut.Find("#logDescription").Change("Serviced engine");
        cut.Find("#cost").Change("120.50");
        cut.Find("#reading").Change("1000");
        cut.Find("#notes").Change("New oil filter");
        cut.Find("#completeReminder").Click();

        Assert.True(completed);
        Assert.NotNull(sent);
        Assert.Equal("Serviced engine", sent.LogDescription);
        Assert.Equal(DateTime.Today, sent.LogDate);
        Assert.Equal(120.50m, sent.Cost);
        Assert.Equal(1000m, sent.SpeedometerReading);
        Assert.Equal("New oil filter", sent.Notes);
        Assert.True(sent.ScheduleNext);
        Assert.Equal(DateTime.Today.AddDays(365), sent.NextDueDate);
        Assert.Equal(1250m, sent.NextDueSpeedometerReading);
    }

    [Fact]
    public void Complete_WithoutScheduleNext_SendsNoNextValues()
    {
        ReminderCompletion? sent = null;
        _reminderService
            .Setup(s => s.CompleteReminderAsync(8, It.IsAny<ReminderCompletion>()))
            .Callback<int, ReminderCompletion>((_, c) => sent = c)
            .Returns(Task.CompletedTask);
        var cut = RenderDialog(OneOffReminder());

        cut.Find("#completeReminder").Click();

        Assert.NotNull(sent);
        Assert.False(sent.ScheduleNext);
        Assert.Null(sent.NextDueDate);
        Assert.Null(sent.NextDueSpeedometerReading);
    }

    [Fact]
    public void ServiceArgumentException_ShowsMessageInModal_AndDoesNotInvokeOnCompleted()
    {
        _reminderService
            .Setup(s => s.CompleteReminderAsync(It.IsAny<int>(), It.IsAny<ReminderCompletion>()))
            .ThrowsAsync(new ArgumentException("Cost cannot be negative.", "completion"));
        var completed = false;
        var cut = RenderDialog(OneOffReminder(), onCompleted: () => completed = true);

        cut.Find("#cost").Change("-5");
        cut.Find("#completeReminder").Click();

        Assert.False(completed);
        var alert = cut.Find(".modal .alert-danger");
        Assert.Contains("Cost cannot be negative.", alert.TextContent);
        Assert.DoesNotContain("Parameter", alert.TextContent);
        Assert.False(cut.Find("#completeReminder").HasAttribute("disabled"));
    }
}
