using AngleSharp.Dom;
using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class HomeTests : BunitContext
{
    private List<Reminder> _reminders = new();

    public HomeTests()
    {
        var vehicleService = new Mock<IVehicleService>();
        vehicleService.Setup(s => s.GetAllAsync())
            .ReturnsAsync(new List<Vehicle> { new() { Id = 1, Make = "Volvo", Model = "BM", Year = 1975 } });
        var logEntryService = new Mock<ILogEntryService>();
        logEntryService.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<LogEntry>());
        var reminderService = new Mock<IReminderService>();
        reminderService.Setup(s => s.GetAllRemindersWithVehicleAsync()).ReturnsAsync(() => _reminders.ToList());

        Services.AddSingleton(vehicleService.Object);
        Services.AddSingleton(logEntryService.Object);
        Services.AddSingleton(reminderService.Object);
    }

    private static Reminder Make(int daysFromToday, bool completed = false) => new()
    {
        VehicleId = 1,
        Description = $"Task {daysFromToday}",
        DueDate = DateTime.Today.AddDays(daysFromToday),
        IsCompleted = completed,
        Type = "maintenance"
    };

    private static IElement SummaryCard(IRenderedComponent<Home> cut, string label) =>
        cut.FindAll(".row.mb-4 > div > .card")
            .Single(c => c.QuerySelector("p.text-muted")!.TextContent.Trim() == label);

    [Fact]
    public void OverdueCard_ShowsCount_WithDangerStyling_AndLink()
    {
        _reminders = new List<Reminder> { Make(-5), Make(-1), Make(0), Make(10), Make(-3, completed: true) };

        var cut = Render<Home>();

        var card = SummaryCard(cut, "Overdue");
        Assert.Equal("2", card.QuerySelector("h3")!.TextContent.Trim());
        Assert.Contains("border-danger", card.ClassList);
        Assert.Contains("text-danger", card.QuerySelector("h3")!.ClassList);
        Assert.Contains("text-danger", card.QuerySelector("i.bi")!.ClassList);
        Assert.Contains("btn-outline-danger", card.QuerySelector("a")!.ClassList);
        Assert.Equal("/reminders?status=overdue", card.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal(4, cut.FindAll(".row.mb-4 > .col-md-3").Count);
    }

    [Fact]
    public void OverdueCard_AtZero_HasNeutralStyling()
    {
        _reminders = new List<Reminder> { Make(0), Make(10), Make(-3, completed: true) };

        var cut = Render<Home>();

        var card = SummaryCard(cut, "Overdue");
        Assert.Equal("0", card.QuerySelector("h3")!.TextContent.Trim());
        Assert.DoesNotContain("border-danger", card.ClassList);
        Assert.DoesNotContain("text-danger", card.QuerySelector("h3")!.ClassList);
        Assert.DoesNotContain("text-danger", card.QuerySelector("i.bi")!.ClassList);
        Assert.Contains("text-muted", card.QuerySelector("i.bi")!.ClassList);
        Assert.DoesNotContain("btn-outline-danger", card.QuerySelector("a")!.ClassList);
        Assert.Contains("btn-outline-secondary", card.QuerySelector("a")!.ClassList);
    }

    [Fact]
    public void ActiveRemindersCard_CountsAllNonCompleted_AndLinksToReminders()
    {
        _reminders = new List<Reminder> { Make(-5), Make(-1), Make(0), Make(10), Make(-3, completed: true) };

        var cut = Render<Home>();

        var card = SummaryCard(cut, "Active Reminders");
        Assert.Equal("4", card.QuerySelector("h3")!.TextContent.Trim());
        Assert.Equal("/reminders", card.QuerySelector("a")!.GetAttribute("href"));
    }
}
