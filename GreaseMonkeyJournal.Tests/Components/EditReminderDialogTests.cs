using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;

namespace GreaseMonkeyJournal.Tests.Components;

public class EditReminderDialogTests : BunitContext
{
    public EditReminderDialogTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static Reminder CreateReminder() => new()
    {
        Id = 7,
        VehicleId = 3,
        IsCompleted = true,
        Description = "Oil Change",
        Type = "maintenance",
        DueDate = new DateTime(2026, 3, 15),
        DueSpeedometerReading = 20000m
    };

    [Fact]
    public void Render_PrefillsFieldsFromReminder()
    {
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, CreateReminder())
            .Add(d => d.SpeedometerType, SpeedometerType.KM));

        Assert.Equal("Edit Reminder", cut.Find(".modal-title").TextContent);
        Assert.Equal("Oil Change", cut.Find("#editDescription").GetAttribute("value"));
        Assert.Equal("maintenance", cut.Find("#editType").GetAttribute("value"));
        Assert.Equal("2026-03-15", cut.Find("#editDueDate").GetAttribute("value"));
        Assert.Equal(20000m, decimal.Parse(cut.Find("#editDueReading").GetAttribute("value")!, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Render_TypeOptionsMatchAddForm()
    {
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, CreateReminder())
            .Add(d => d.SpeedometerType, SpeedometerType.KM));

        var values = cut.FindAll("#editType option").Select(o => o.GetAttribute("value")).ToList();
        Assert.Equal(new[] { "" }.Concat(LogEntryTypes.All.Select(t => t.Value)), values);
    }

    [Fact]
    public void Render_KmVehicle_ShowsDueKilometersField()
    {
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, CreateReminder())
            .Add(d => d.SpeedometerType, SpeedometerType.KM));

        Assert.NotNull(cut.Find("#editDueReading"));
        Assert.Equal("Due Kilometers", cut.Find("label[for=editDueReading]").TextContent);
    }

    [Fact]
    public void Render_NoSpeedometer_HidesDueReadingField()
    {
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, CreateReminder())
            .Add(d => d.SpeedometerType, SpeedometerType.None));

        Assert.Empty(cut.FindAll("#editDueReading"));
    }

    [Fact]
    public void Submit_WithChanges_InvokesOnReminderSavedWithNewValues()
    {
        var saved = new List<Reminder>();
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, CreateReminder())
            .Add(d => d.SpeedometerType, SpeedometerType.KM)
            .Add(d => d.OnReminderSaved, r => saved.Add(r)));

        cut.Find("#editDescription").Change("Oil and filter");
        cut.Find("#editType").Change("repair");
        cut.Find("#editDueDate").Change("2026-04-01");
        cut.Find("#editDueReading").Change("");
        cut.Find("form").Submit();

        var result = Assert.Single(saved);
        Assert.Equal("Oil and filter", result.Description);
        Assert.Equal("repair", result.Type);
        Assert.Equal(new DateTime(2026, 4, 1), result.DueDate);
        Assert.Null(result.DueSpeedometerReading);
        Assert.Equal(7, result.Id);
        Assert.Equal(3, result.VehicleId);
        Assert.True(result.IsCompleted);
    }

    [Fact]
    public void Cancel_InvokesOnClosedOnly_AndLeavesReminderUnchanged()
    {
        var reminder = CreateReminder();
        var savedCount = 0;
        var closedCount = 0;
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, reminder)
            .Add(d => d.SpeedometerType, SpeedometerType.KM)
            .Add(d => d.OnReminderSaved, _ => savedCount++)
            .Add(d => d.OnClosed, () => closedCount++));

        cut.Find("#editDescription").Change("Changed");
        cut.Find("#editDueReading").Change("1");
        cut.Find("button.btn-secondary").Click();

        Assert.Equal(1, closedCount);
        Assert.Equal(0, savedCount);
        Assert.Equal("Oil Change", reminder.Description);
        Assert.Equal("maintenance", reminder.Type);
        Assert.Equal(new DateTime(2026, 3, 15), reminder.DueDate);
        Assert.Equal(20000m, reminder.DueSpeedometerReading);
    }

    [Fact]
    public async Task ShowModal_AfterDiscardedEdit_ResetsFieldsFromReminder()
    {
        var reminder = CreateReminder();
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, reminder)
            .Add(d => d.SpeedometerType, SpeedometerType.KM));

        // Edit, then dismiss without Cancel (Escape or backdrop click), then reopen the same reminder
        cut.Find("#editDescription").Change("Discarded edit");
        cut.Find("#editDueReading").Change("1");
        await cut.InvokeAsync(() => cut.Instance.ShowModal());

        Assert.Equal("Oil Change", cut.Find("#editDescription").GetAttribute("value"));
        Assert.Equal(20000m, decimal.Parse(cut.Find("#editDueReading").GetAttribute("value")!, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Submit_WithBlankDescription_DoesNotInvokeOnReminderSaved()
    {
        var savedCount = 0;
        var closedCount = 0;
        var cut = Render<EditReminderDialog>(p => p
            .Add(d => d.Reminder, CreateReminder())
            .Add(d => d.SpeedometerType, SpeedometerType.KM)
            .Add(d => d.OnReminderSaved, _ => savedCount++)
            .Add(d => d.OnClosed, () => closedCount++));

        cut.Find("#editDescription").Change("");
        cut.Find("form").Submit();

        Assert.Equal(0, savedCount);
        Assert.Equal(0, closedCount);
    }
}
