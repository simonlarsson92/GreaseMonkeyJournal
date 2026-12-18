using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class VehicleLogTests : BunitContext
{
    private const int VehicleId = 1;

    private readonly Mock<ILogEntryService> _logEntryService = new();
    private readonly Mock<ILogAttachmentService> _attachmentService = new();

    public VehicleLogTests()
    {
        var userSettings = new Mock<IUserSettingsService>();
        userSettings.Setup(s => s.GetCurrencyCodeAsync()).ReturnsAsync("USD");

        Services.AddSingleton(_logEntryService.Object);
        Services.AddSingleton(_attachmentService.Object);
        Services.AddSingleton(new Mock<IVehicleService>().Object);
        Services.AddSingleton(userSettings.Object);
    }

    private static List<LogEntry> CreateEntries() => new()
    {
        new LogEntry { Id = 10, VehicleId = VehicleId, Date = new DateTime(2026, 3, 1), Description = "Oil change", Type = "maintenance" },
        new LogEntry
        {
            Id = 11, VehicleId = VehicleId, Date = new DateTime(2026, 2, 1), Description = "Brake repair", Type = "repair",
            Attachments = new List<LogAttachment>
            {
                new() { Id = 1, LogEntryId = 11, FileName = "a.pdf", StoredFileName = "a.pdf", ContentType = "application/pdf" },
                new() { Id = 2, LogEntryId = 11, FileName = "b.png", StoredFileName = "b.png", ContentType = "image/png" }
            }
        }
    };

    private IRenderedComponent<VehicleLog> RenderPage(List<LogEntry> entries)
    {
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(VehicleId)).ReturnsAsync(entries);
        return Render<VehicleLog>(parameters => parameters.Add(p => p.vehicleId, VehicleId));
    }

    private static AngleSharp.Dom.IElement FindDeleteButton(IRenderedComponent<VehicleLog> cut, string description) =>
        cut.FindAll("tbody tr")
            .Single(row => row.TextContent.Contains(description))
            .QuerySelector("button.btn-outline-danger")!;

    [Fact]
    public void EachRow_HasDeleteButton()
    {
        var cut = RenderPage(CreateEntries());

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);
        foreach (var row in rows)
        {
            var button = row.QuerySelector("button.btn-outline-danger");
            Assert.NotNull(button);
            Assert.Contains("Delete", button!.TextContent);
            Assert.NotNull(button.QuerySelector("i.bi-trash"));
        }
    }

    [Fact]
    public void Delete_WhenConfirmCancelled_DoesNotDelete()
    {
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(false);
        var cut = RenderPage(CreateEntries());

        FindDeleteButton(cut, "Oil change").Click();

        JSInterop.VerifyInvoke("confirm");
        _attachmentService.Verify(s => s.DeleteByLogEntryIdAsync(It.IsAny<int>()), Times.Never);
        _logEntryService.Verify(s => s.DeleteAsync(It.IsAny<int>()), Times.Never);
        _logEntryService.Verify(s => s.GetByVehicleIdAsync(VehicleId), Times.Once);
        Assert.Empty(cut.FindAll(".toast"));
    }

    [Fact]
    public void Delete_WhenConfirmed_DeletesAttachmentsAndEntryAndReloads()
    {
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(true);
        var cut = RenderPage(CreateEntries());

        FindDeleteButton(cut, "Oil change").Click();

        cut.WaitForAssertion(() =>
        {
            _attachmentService.Verify(s => s.DeleteByLogEntryIdAsync(10), Times.Once);
            _logEntryService.Verify(s => s.DeleteAsync(10), Times.Once);
            _logEntryService.Verify(s => s.GetByVehicleIdAsync(VehicleId), Times.Exactly(2));
            Assert.Contains("Log entry deleted successfully!", cut.Find(".toast-body").TextContent);
        });

        // Let the handler finish hiding the toast so it doesn't outlive the test context.
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".toast")), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Delete_ConfirmMessage_NamesEntryAndMentionsAttachmentsOnlyWhenPresent()
    {
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(false);
        var cut = RenderPage(CreateEntries());

        FindDeleteButton(cut, "Oil change").Click();
        FindDeleteButton(cut, "Brake repair").Click();

        var messages = JSInterop.Invocations["confirm"].Select(i => (string)i.Arguments[0]!).ToList();
        Assert.Equal(2, messages.Count);

        Assert.Contains("Oil change", messages[0]);
        Assert.Contains(new DateTime(2026, 3, 1).ToShortDateString(), messages[0]);
        Assert.DoesNotContain("attachment", messages[0]);

        Assert.Contains("Brake repair", messages[1]);
        Assert.Contains("2 attachment(s) will also be deleted", messages[1]);
    }
}
