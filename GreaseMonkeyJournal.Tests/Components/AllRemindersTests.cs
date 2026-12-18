using Bunit;
using Bunit.TestDoubles;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class AllRemindersTests : BunitContext
{
    private readonly Mock<IReminderService> _reminderService = new();
    private List<Reminder> _reminders = new();

    public AllRemindersTests()
    {
        _reminderService
            .Setup(s => s.GetAllRemindersWithVehicleAsync())
            .ReturnsAsync(() => _reminders.ToList());
        Services.AddSingleton(_reminderService.Object);
        Services.AddSingleton(new Mock<IVehicleService>().Object);
        var settings = new Mock<IUserSettingsService>();
        settings.Setup(s => s.GetDisplayFormatterAsync()).ReturnsAsync(new DisplayFormatter("en-US", "USD"));
        Services.AddSingleton(settings.Object);
    }

    private static Reminder Make(int id, string description, int daysFromToday, bool completed = false) => new()
    {
        Id = id,
        VehicleId = 1,
        Vehicle = new Vehicle { Id = 1, Make = "Volvo", Model = "BM", Registration = "ABC123" },
        Description = description,
        DueDate = DateTime.Today.AddDays(daysFromToday),
        IsCompleted = completed,
        Type = "maintenance"
    };

    private void SeedStandard()
    {
        _reminders = new List<Reminder>
        {
            Make(1, "Yesterday task", -1),
            Make(2, "Soon task", 3),
            Make(3, "Later task", 20),
            Make(4, "Done task", -7, completed: true)
        };
    }

    private IRenderedComponent<AllReminders> RenderAt(string url)
    {
        Services.GetRequiredService<BunitNavigationManager>().NavigateTo(url);
        return Render<AllReminders>();
    }

    private static List<string> RowDescriptions(IRenderedComponent<AllReminders> cut) =>
        cut.FindAll("tbody tr").Select(tr => tr.QuerySelectorAll("td")[3].TextContent.Trim()).ToList();

    private static string ActiveTabText(IRenderedComponent<AllReminders> cut) =>
        cut.Find("a.nav-link.active").TextContent;

    [Fact]
    public void Default_ShowsPendingRows_AndPendingTabActive()
    {
        SeedStandard();

        var cut = RenderAt("/reminders");

        Assert.Equal(new[] { "Yesterday task", "Soon task", "Later task" }, RowDescriptions(cut));
        var active = cut.Find("a.nav-link.active");
        Assert.Contains("Pending", active.TextContent);
        Assert.Equal("page", active.GetAttribute("aria-current"));
        Assert.Single(cut.FindAll("a.nav-link[aria-current]"));
    }

    [Theory]
    [InlineData("overdue", "Overdue", new[] { "Yesterday task" })]
    [InlineData("due-soon", "Due soon", new[] { "Soon task" })]
    [InlineData("pending", "Pending", new[] { "Yesterday task", "Soon task", "Later task" })]
    [InlineData("completed", "Completed", new[] { "Done task" })]
    [InlineData("all", "All", new[] { "Done task", "Yesterday task", "Soon task", "Later task" })]
    [InlineData("bogus", "Pending", new[] { "Yesterday task", "Soon task", "Later task" })]
    [InlineData("DUE-SOON", "Due soon", new[] { "Soon task" })]
    public void StatusQuery_ShowsMatchingRows(string status, string activeLabel, string[] expected)
    {
        SeedStandard();

        var cut = RenderAt($"/reminders?status={status}");

        Assert.Equal(expected, RowDescriptions(cut));
        Assert.Contains(activeLabel, ActiveTabText(cut));
    }

    [Fact]
    public void Tabs_InOrder_WithLinksAndCounts()
    {
        SeedStandard();

        var cut = RenderAt("/reminders");

        var tabs = cut.FindAll("a.nav-link");
        Assert.Equal(5, tabs.Count);
        var expected = new[]
        {
            ("Overdue", "overdue", "1"),
            ("Due soon", "due-soon", "1"),
            ("Pending", "pending", "3"),
            ("Completed", "completed", "1"),
            ("All", "all", "4")
        };
        for (var i = 0; i < expected.Length; i++)
        {
            var (label, value, count) = expected[i];
            Assert.StartsWith(label, tabs[i].TextContent.Trim());
            Assert.Equal($"/reminders?status={value}", tabs[i].GetAttribute("href"));
            Assert.Equal(count, tabs[i].QuerySelector(".badge")!.TextContent.Trim());
        }
    }

    [Fact]
    public void RowHighlighting_IsKeptInEveryView()
    {
        SeedStandard();

        var cut = RenderAt("/reminders?status=all");

        var rows = cut.FindAll("tbody tr");
        Assert.Contains("table-danger", rows[1].ClassName);
        Assert.Contains("table-warning", rows[2].ClassName);
        Assert.DoesNotContain("table-", rows[0].ClassName ?? "");
        Assert.DoesNotContain("table-", rows[3].ClassName ?? "");

        var overdue = RenderAt("/reminders?status=overdue");
        Assert.Contains("table-danger", overdue.Find("tbody tr").ClassName);

        var dueSoon = RenderAt("/reminders?status=due-soon");
        Assert.Contains("table-warning", dueSoon.Find("tbody tr").ClassName);
    }

    [Fact]
    public void NoMatches_ShowsFilterSpecificMessage()
    {
        _reminders = new List<Reminder> { Make(1, "Later task", 20) };

        var cut = RenderAt("/reminders?status=overdue");

        Assert.Empty(cut.FindAll("table"));
        Assert.Contains("No overdue reminders.", cut.Find(".alert.alert-info").TextContent);
        Assert.DoesNotContain("No reminders found", cut.Markup);
        Assert.Equal(5, cut.FindAll("a.nav-link").Count);
    }

    [Theory]
    [InlineData("due-soon", "No reminders due in the next 7 days.")]
    [InlineData("completed", "No completed reminders.")]
    public void NoMatches_OtherFilters_ShowTheirMessage(string status, string message)
    {
        _reminders = new List<Reminder> { Make(1, "Later task", 20) };

        var cut = RenderAt($"/reminders?status={status}");

        Assert.Contains(message, cut.Find(".alert.alert-info").TextContent);
    }

    [Fact]
    public void NoPending_ShowsPendingMessage()
    {
        _reminders = new List<Reminder> { Make(1, "Done task", -7, completed: true) };

        var cut = RenderAt("/reminders");

        Assert.Contains("No pending reminders.", cut.Find(".alert.alert-info").TextContent);
    }

    [Fact]
    public void NoReminders_ShowsOriginalMessage_AndNoTabs()
    {
        _reminders = new List<Reminder>();

        var cut = RenderAt("/reminders?status=overdue");

        Assert.Contains("No reminders found. Create some vehicles and add reminders to see them here.", cut.Find(".alert.alert-info").TextContent);
        Assert.Empty(cut.FindAll("a.nav-link"));
    }

    [Fact]
    public void Pagination_ReflectsFilteredList()
    {
        _reminders = Enumerable.Range(1, 30).Select(i => Make(i, $"Pending {i}", 10 + i))
            .Concat(Enumerable.Range(31, 5).Select(i => Make(i, $"Done {i}", -i, completed: true)))
            .ToList();

        var cut = RenderAt("/reminders");

        Assert.Equal(25, cut.FindAll("tbody tr").Count);
        Assert.Contains("Showing 1\u201325 of 30 entries", cut.Markup);
        Assert.Contains("1 / 2", cut.Markup);
    }

    [Fact]
    public void ChangingFilter_ResetsToFirstPage()
    {
        _reminders = Enumerable.Range(1, 60).Select(i => Make(i, $"Pending {i}", 10 + i))
            .Concat(Enumerable.Range(61, 30).Select(i => Make(i, $"Done {i}", -i, completed: true)))
            .ToList();

        var cut = RenderAt("/reminders");
        cut.FindAll("button.page-link").Single(b => b.TextContent == "Next").Click();
        Assert.Contains("2 / 3", cut.Markup);

        Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/reminders?status=all");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("All", ActiveTabText(cut));
            Assert.Contains("1 / 4", cut.Markup);
            Assert.Contains("Showing 1\u201325 of 90 entries", cut.Markup);
        });
    }

    [Fact]
    public void CompletingUnderFilter_KeepsFilterSelected_AndUpdatesCounts()
    {
        _reminders = new List<Reminder>
        {
            Make(1, "Old task", -3),
            Make(2, "Yesterday task", -1),
            Make(3, "Later task", 20)
        };
        _reminderService
            .Setup(s => s.CompleteReminderAsync(2, It.Is<ReminderCompletion>(c => !c.ScheduleNext)))
            .Callback(() => _reminders.Single(r => r.Id == 2).IsCompleted = true)
            .Returns(Task.CompletedTask);

        var cut = RenderAt("/reminders?status=overdue");
        Assert.Equal(new[] { "Old task", "Yesterday task" }, RowDescriptions(cut));

        cut.FindAll("tbody tr")[1].QuerySelector("button.btn-success")!.Click();
        cut.Find("#completeReminder").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(new[] { "Old task" }, RowDescriptions(cut));
            Assert.Contains("Overdue", ActiveTabText(cut));
            var tabs = cut.FindAll("a.nav-link");
            Assert.Equal("1", tabs[0].QuerySelector(".badge")!.TextContent.Trim());
            Assert.Equal("1", tabs[3].QuerySelector(".badge")!.TextContent.Trim());
        });
        _reminderService.Verify(s => s.CompleteReminderAsync(2, It.Is<ReminderCompletion>(c => !c.ScheduleNext)), Times.Once);
    }

    private IRenderedComponent<AllReminders> RenderWithVehicle(Vehicle vehicle)
    {
        _reminders = new List<Reminder>
        {
            new() { Id = 1, VehicleId = vehicle.Id, Vehicle = vehicle, Description = "Grease bearings", Type = "maintenance", DueDate = DateTime.Today.AddDays(30) }
        };
        JSInterop.Mode = JSRuntimeMode.Loose;

        return Render<AllReminders>();
    }

    [Fact]
    public void SerialNumberVehicle_ShowsSerialInParentheses()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 1, Make = "Husqvarna", Model = "TS 138", VehicleType = VehicleType.Lawnmower, SerialNumber = "SN-12345" });

        var cell = cut.Find("tbody td").TextContent;
        Assert.Contains("(SN-12345)", cell);
        Assert.DoesNotContain("()", cut.Markup);
    }

    [Fact]
    public void RegistrationVehicle_ShowsRegistration()
    {
        var cut = RenderWithVehicle(new Vehicle { Id = 2, Make = "Toyota", Model = "Corolla", VehicleType = VehicleType.Car, Registration = "ABC123" });

        Assert.Contains("(ABC123)", cut.Find("tbody td").TextContent);
    }
}
