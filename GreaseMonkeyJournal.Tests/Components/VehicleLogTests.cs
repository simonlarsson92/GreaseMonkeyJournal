using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using Microsoft.AspNetCore.Components.Forms;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class VehicleLogTests : BunitContext
{
    private static readonly Vehicle Car = new() { Id = 1, Make = "Toyota", Model = "Corolla", Registration = "ABC123" };
    private static readonly Vehicle Tractor = new() { Id = 2, Make = "John", Model = "Deere", Registration = "TRK999" };

    private readonly Mock<ILogEntryService> _logEntryService = new();
    private readonly Mock<ILogAttachmentService> _attachmentService = new();
    private readonly Mock<IVehicleService> _vehicleService = new();

    public VehicleLogTests()
    {
        var userSettings = new Mock<IUserSettingsService>();
        userSettings.Setup(s => s.GetCurrencyCodeAsync()).ReturnsAsync("USD");
        userSettings.Setup(s => s.GetDisplayFormatterAsync()).ReturnsAsync(new DisplayFormatter("en-US", "USD"));
        _vehicleService.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<Vehicle> { Car, Tractor });

        Services.AddSingleton(_logEntryService.Object);
        Services.AddSingleton(_attachmentService.Object);
        Services.AddSingleton(_vehicleService.Object);
        Services.AddSingleton(userSettings.Object);
    }

    private static LogEntry Entry(int id, Vehicle vehicle, string type, DateTime? date, string description, string? notes = null) =>
        new()
        {
            Id = id,
            VehicleId = vehicle.Id,
            Vehicle = vehicle,
            Type = type,
            Date = date,
            Description = description,
            Notes = notes
        };

    private static List<LogEntry> SampleEntries() => new()
    {
        Entry(1, Car, "maintenance", new DateTime(2024, 1, 10), "Oil change", "Synthetic 5W-30"),
        Entry(2, Car, "repair", new DateTime(2024, 2, 15, 18, 30, 0), "Brake pads", "Front axle"),
        Entry(3, Tractor, "repair", new DateTime(2024, 3, 20), "Hydraulic hose", "Leaking OIL at the coupler"),
        Entry(4, Tractor, "maintenance", new DateTime(2024, 4, 5), "Grease fittings"),
        Entry(5, Car, "maintenance", null, "Tyre rotation", "no date recorded")
    };

    private IRenderedComponent<VehicleLog> RenderAll(List<LogEntry> entries)
    {
        _logEntryService.Setup(s => s.GetAllAsync()).ReturnsAsync(entries);
        return Render<VehicleLog>();
    }

    private static List<string> Descriptions(IRenderedComponent<VehicleLog> cut) =>
        cut.FindAll("tbody tr").Select(r => r.QuerySelectorAll("td")[2].TextContent.Trim()).ToList();

    [Fact]
    public void VehicleFilter_KeepsOnlySelectedVehicleRows()
    {
        var cut = RenderAll(SampleEntries());

        var options = cut.FindAll("#filter-vehicle option").Select(o => o.TextContent.Trim()).ToList();
        Assert.Equal(new[] { "All vehicles", "Toyota Corolla (ABC123)", "John Deere (TRK999)" }, options);

        cut.Find("#filter-vehicle").Change("2");

        Assert.Equal(new[] { "Grease fittings", "Hydraulic hose" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void VehicleFilter_IsAbsentInSingleVehicleView()
    {
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(1)).ReturnsAsync(SampleEntries().Where(e => e.VehicleId == 1).ToList());

        var cut = Render<VehicleLog>(p => p.Add(c => c.vehicleId, 1));

        Assert.Empty(cut.FindAll("#filter-vehicle"));
        Assert.NotEmpty(cut.FindAll("#filter-type"));
        Assert.NotEmpty(cut.FindAll("#filter-from"));
        Assert.NotEmpty(cut.FindAll("#filter-to"));
        Assert.NotEmpty(cut.FindAll("#filter-search"));
        _vehicleService.Verify(s => s.GetAllAsync(), Times.Never);
    }

    [Fact]
    public void NavigatingFromSingleToAllVehicles_LoadsVehicleSelectAndAllEntries()
    {
        var entries = SampleEntries();
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(1)).ReturnsAsync(entries.Where(e => e.VehicleId == 1).ToList());
        _logEntryService.Setup(s => s.GetAllAsync()).ReturnsAsync(entries);
        var cut = Render<VehicleLog>(p => p.Add(c => c.vehicleId, 1));
        Assert.Empty(cut.FindAll("#filter-vehicle"));

        cut.Render(p => p.Add(c => c.vehicleId, (int?)null));

        var options = cut.FindAll("#filter-vehicle option").Select(o => o.TextContent.Trim()).ToList();
        Assert.Equal(new[] { "All vehicles", "Toyota Corolla (ABC123)", "John Deere (TRK999)" }, options);
        Assert.Equal(5, Descriptions(cut).Count);
    }

    [Fact]
    public void NavigatingFromAllToSingleVehicle_DropsHiddenVehicleFilter()
    {
        var entries = SampleEntries();
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(1)).ReturnsAsync(entries.Where(e => e.VehicleId == 1).ToList());
        var cut = RenderAll(entries);
        cut.Find("#filter-vehicle").Change("2");

        cut.Render(p => p.Add(c => c.vehicleId, 1));

        Assert.Empty(cut.FindAll("#filter-vehicle"));
        Assert.Equal(new[] { "Brake pads", "Oil change", "Tyre rotation" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void TypeFilter_KeepsOnlyMatchingType()
    {
        var entries = SampleEntries();
        entries.Add(Entry(6, Car, "Repair", new DateTime(2024, 5, 1), "Exhaust weld"));
        var cut = RenderAll(entries);

        var options = cut.FindAll("#filter-type option").Select(o => o.TextContent.Trim()).ToList();
        Assert.Equal(new[] { "All types" }.Concat(LogEntryTypes.All.Select(t => t.Label)), options);

        cut.Find("#filter-type").Change("repair");

        Assert.Equal(new[] { "Brake pads", "Exhaust weld", "Hydraulic hose" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void DateFilter_FromOnly_IsInclusiveAndExcludesNullDates()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-from").Change("2024-03-20");

        Assert.Equal(new[] { "Grease fittings", "Hydraulic hose" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void DateFilter_ToOnly_IsInclusiveOfWholeDayAndExcludesNullDates()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-to").Change("2024-02-15");

        Assert.Equal(new[] { "Brake pads", "Oil change" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void DateFilter_BothBounds_KeepsEntriesWithinInclusiveRange()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-from").Change("2024-02-15");
        cut.Find("#filter-to").Change("2024-03-20");

        Assert.Equal(new[] { "Brake pads", "Hydraulic hose" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void DateFilter_NoBounds_KeepsNullDateEntries()
    {
        var cut = RenderAll(SampleEntries());

        Assert.Contains("Tyre rotation", Descriptions(cut));
    }

    [Fact]
    public void Search_MatchesDescription()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-search").Input("brake");

        Assert.Equal(new[] { "Brake pads" }, Descriptions(cut));
    }

    [Fact]
    public void Search_MatchesNotes()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-search").Input("axle");

        Assert.Equal(new[] { "Brake pads" }, Descriptions(cut));
    }

    [Fact]
    public void Search_IsCaseInsensitiveAndTrimmed()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-search").Input("  OIL ");

        Assert.Equal(new[] { "Hydraulic hose", "Oil change" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void Search_WhitespaceOnly_DoesNotFilter()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-search").Input("   ");

        Assert.Equal(5, Descriptions(cut).Count);
    }

    [Fact]
    public void Filters_CombineWithAnd()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-vehicle").Change("1");
        cut.Find("#filter-type").Change("repair");

        Assert.Equal(new[] { "Brake pads" }, Descriptions(cut));

        cut.Find("#filter-search").Input("hose");

        Assert.Empty(cut.FindAll("table"));
    }

    [Fact]
    public void ChangingFilter_ReturnsToPageOne_AndShowsFilteredCount()
    {
        var entries = Enumerable.Range(1, 30)
            .Select(i => Entry(i, Car, "maintenance", new DateTime(2024, 1, 1).AddDays(i), $"Service {i}"))
            .Concat(Enumerable.Range(31, 30)
                .Select(i => Entry(i, Tractor, "repair", new DateTime(2024, 1, 1).AddDays(i), $"Fix {i}")))
            .ToList();
        var cut = RenderAll(entries);

        Assert.Contains("Showing 1\u201325 of 60 entries", cut.Markup);
        cut.FindAll("button.page-link").Single(b => b.TextContent == "Next").Click();
        Assert.Contains("Showing 26\u201350 of 60 entries", cut.Markup);

        cut.Find("#filter-type").Change("repair");

        Assert.Contains("Showing 1\u201325 of 30 entries", cut.Markup);
        Assert.Contains("1 / 2", cut.Find("ul.pagination").TextContent);
    }

    [Fact]
    public void ClearFilters_RestoresAllRowsAndResetsControls()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-vehicle").Change("1");
        cut.Find("#filter-type").Change("repair");
        cut.Find("#filter-from").Change("2024-01-01");
        cut.Find("#filter-to").Change("2024-12-31");
        cut.Find("#filter-search").Input("brake");
        Assert.Single(Descriptions(cut));

        cut.FindAll("button").Single(b => b.TextContent.Contains("Clear filters")).Click();

        Assert.Equal(5, Descriptions(cut).Count);
        Assert.Equal("", cut.Find("#filter-vehicle").GetAttribute("value") ?? "");
        Assert.Equal("", cut.Find("#filter-type").GetAttribute("value") ?? "");
        Assert.Equal("", cut.Find("#filter-from").GetAttribute("value") ?? "");
        Assert.Equal("", cut.Find("#filter-to").GetAttribute("value") ?? "");
        Assert.Equal("", cut.Find("#filter-search").GetAttribute("value") ?? "");
    }

    [Fact]
    public async Task Filters_StayAppliedAfterAddingAnEntry()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var entries = SampleEntries();
        _logEntryService.Setup(s => s.AddAsync(It.IsAny<LogEntry>()))
            .Callback<LogEntry>(e => entries.Add(e))
            .Returns(Task.CompletedTask);
        var cut = RenderAll(entries);

        cut.Find("#filter-type").Change("repair");
        cut.FindAll("button").Single(b => b.TextContent.Contains("Add Log Entry")).Click();
        var dialog = cut.FindComponent<AddLogEntryDialog>();
        var newEntry = Entry(0, Car, "repair", new DateTime(2024, 6, 1), "Clutch");
        await cut.InvokeAsync(() => dialog.Instance.OnLogEntryAdded.InvokeAsync(
            new LogEntrySubmission(newEntry, Array.Empty<IBrowserFile>(), Array.Empty<int>())));

        Assert.Equal("repair", cut.Find("#filter-type").GetAttribute("value"));
        Assert.Equal(new[] { "Brake pads", "Clutch", "Hydraulic hose" }, Descriptions(cut).OrderBy(d => d));
    }

    [Fact]
    public void NoMatches_ShowsNoMatchMessageAndKeepsFilterBar()
    {
        var cut = RenderAll(SampleEntries());

        cut.Find("#filter-search").Input("nothing matches this");

        Assert.Contains("No entries match the current filters", cut.Markup);
        Assert.DoesNotContain("No log entries found", cut.Markup);
        Assert.Empty(cut.FindAll("table"));
        Assert.Empty(cut.FindAll("ul.pagination"));
        Assert.NotEmpty(cut.FindAll("#filter-search"));
    }

    [Fact]
    public void NoEntries_ShowsExistingEmptyMessageWithoutFilterBar()
    {
        var cut = RenderAll(new List<LogEntry>());

        Assert.Contains("No log entries found", cut.Markup);
        Assert.DoesNotContain("No entries match the current filters", cut.Markup);
        Assert.Empty(cut.FindAll("#filter-type"));
    }

    private IRenderedComponent<VehicleLog> RenderAttachmentsModal(LogAttachment attachment)
    {
        var entry = Entry(10, Car, "maintenance", new DateTime(2025, 1, 1), "Oil change");
        entry.Attachments = new List<LogAttachment> { attachment };
        var cut = RenderAll(new List<LogEntry> { entry });
        cut.FindAll("button").First(b => b.QuerySelector(".bi-paperclip") != null).Click();
        return cut;
    }

    [Fact]
    public void ImageAttachment_RendersLazyThumbnail()
    {
        var cut = RenderAttachmentsModal(new LogAttachment { Id = 5, FileName = "engine.jpg", ContentType = "image/jpeg", FileSizeBytes = 2048 });

        var img = cut.Find(".modal-body img");
        Assert.Equal("/api/attachments/5", img.GetAttribute("src"));
        Assert.Equal("engine.jpg", img.GetAttribute("alt"));
        Assert.Equal("lazy", img.GetAttribute("loading"));
        Assert.NotNull(img.Closest("a[href='/api/attachments/5'][target='_blank']"));
    }

    [Fact]
    public void PdfAttachment_RendersPdfIconAndNoImage()
    {
        var cut = RenderAttachmentsModal(new LogAttachment { Id = 6, FileName = "invoice.pdf", ContentType = "application/pdf", FileSizeBytes = 4096 });

        Assert.Single(cut.FindAll(".modal-body .bi-file-earmark-pdf"));
        Assert.Empty(cut.FindAll(".modal-body img"));
    }

    [Fact]
    public void ImageLoadError_FallsBackToImageIcon()
    {
        var cut = RenderAttachmentsModal(new LogAttachment { Id = 7, FileName = "missing.png", ContentType = "image/png", FileSizeBytes = 1024 });

        cut.Find(".modal-body img").TriggerEvent("onerror", new Microsoft.AspNetCore.Components.Web.ErrorEventArgs());

        Assert.Empty(cut.FindAll(".modal-body img"));
        Assert.Single(cut.FindAll(".modal-body .bi-file-image"));
    }

    private static List<LogEntry> DeleteEntries() => new()
    {
        new LogEntry { Id = 10, VehicleId = Car.Id, Date = new DateTime(2026, 3, 1), Description = "Oil change", Type = "maintenance" },
        new LogEntry
        {
            Id = 11, VehicleId = Car.Id, Date = new DateTime(2026, 2, 1), Description = "Brake repair", Type = "repair",
            Attachments = new List<LogAttachment>
            {
                new() { Id = 1, LogEntryId = 11, FileName = "a.pdf", StoredFileName = "a.pdf", ContentType = "application/pdf" },
                new() { Id = 2, LogEntryId = 11, FileName = "b.png", StoredFileName = "b.png", ContentType = "image/png" }
            }
        }
    };

    private IRenderedComponent<VehicleLog> RenderSingle(List<LogEntry> entries)
    {
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(Car.Id)).ReturnsAsync(entries);
        return Render<VehicleLog>(parameters => parameters.Add(p => p.vehicleId, Car.Id));
    }

    private static AngleSharp.Dom.IElement FindDeleteButton(IRenderedComponent<VehicleLog> cut, string description) =>
        cut.FindAll("tbody tr")
            .Single(row => row.TextContent.Contains(description))
            .QuerySelector("button.btn-outline-danger")!;

    [Fact]
    public void EachRow_HasDeleteButton()
    {
        var cut = RenderSingle(DeleteEntries());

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
        var cut = RenderSingle(DeleteEntries());

        FindDeleteButton(cut, "Oil change").Click();

        JSInterop.VerifyInvoke("confirm");
        _attachmentService.Verify(s => s.DeleteByLogEntryIdAsync(It.IsAny<int>()), Times.Never);
        _logEntryService.Verify(s => s.DeleteAsync(It.IsAny<int>()), Times.Never);
        _logEntryService.Verify(s => s.GetByVehicleIdAsync(Car.Id), Times.Once);
        Assert.Empty(cut.FindAll(".toast"));
    }

    [Fact]
    public void Delete_WhenConfirmed_DeletesAttachmentsAndEntryAndReloads()
    {
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(true);
        var cut = RenderSingle(DeleteEntries());

        FindDeleteButton(cut, "Oil change").Click();

        cut.WaitForAssertion(() =>
        {
            _attachmentService.Verify(s => s.DeleteByLogEntryIdAsync(10), Times.Once);
            _logEntryService.Verify(s => s.DeleteAsync(10), Times.Once);
            _logEntryService.Verify(s => s.GetByVehicleIdAsync(Car.Id), Times.Exactly(2));
            Assert.Contains("Log entry deleted successfully!", cut.Find(".toast-body").TextContent);
        });

        // Let the handler finish hiding the toast so it doesn't outlive the test context.
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".toast")), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Delete_ConfirmMessage_NamesEntryAndMentionsAttachmentsOnlyWhenPresent()
    {
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(false);
        var cut = RenderSingle(DeleteEntries());

        FindDeleteButton(cut, "Oil change").Click();
        FindDeleteButton(cut, "Brake repair").Click();

        var messages = JSInterop.Invocations["confirm"].Select(i => (string)i.Arguments[0]!).ToList();
        Assert.Equal(2, messages.Count);

        Assert.Contains("Oil change", messages[0]);
        Assert.Contains("from 3/1/2026?", messages[0]);
        Assert.DoesNotContain("attachment", messages[0]);

        Assert.Contains("Brake repair", messages[1]);
        Assert.Contains("2 attachment(s) will also be deleted", messages[1]);
    }
}
