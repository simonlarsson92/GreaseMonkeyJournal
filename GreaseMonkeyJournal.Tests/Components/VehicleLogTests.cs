using Bunit;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Components.Pages;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace GreaseMonkeyJournal.Tests.Components;

public class VehicleLogTests : BunitContext
{
    private const int VehicleId = 1;

    private IRenderedComponent<VehicleLog> RenderWithAttachment(LogAttachment attachment)
    {
        var vehicle = new Vehicle { Id = VehicleId, Make = "Toyota", Model = "Corolla", Year = 2020 };
        var entry = new LogEntry
        {
            Id = 10,
            VehicleId = VehicleId,
            Vehicle = vehicle,
            Date = new DateTime(2025, 1, 1),
            Description = "Oil change",
            Type = LogEntryTypes.Maintenance,
            Attachments = new List<LogAttachment> { attachment }
        };

        var logEntryService = new Mock<ILogEntryService>();
        logEntryService.Setup(x => x.GetByVehicleIdAsync(VehicleId)).ReturnsAsync(new List<LogEntry> { entry });
        var vehicleService = new Mock<IVehicleService>();
        vehicleService.Setup(x => x.GetByIdAsync(VehicleId)).ReturnsAsync(vehicle);
        var userSettingsService = new Mock<IUserSettingsService>();
        userSettingsService.Setup(x => x.GetCurrencyCodeAsync()).ReturnsAsync("USD");

        Services.AddSingleton(logEntryService.Object);
        Services.AddSingleton(new Mock<ILogAttachmentService>().Object);
        Services.AddSingleton(vehicleService.Object);
        Services.AddSingleton(userSettingsService.Object);

        var cut = Render<VehicleLog>(parameters => parameters.Add(p => p.vehicleId, VehicleId));
        cut.FindAll("button").First(b => b.QuerySelector(".bi-paperclip") != null).Click();
        return cut;
    }

    [Fact]
    public void ImageAttachment_RendersLazyThumbnail()
    {
        var cut = RenderWithAttachment(new LogAttachment { Id = 5, FileName = "engine.jpg", ContentType = "image/jpeg", FileSizeBytes = 2048 });

        var img = cut.Find(".modal-body img");
        Assert.Equal("/api/attachments/5", img.GetAttribute("src"));
        Assert.Equal("engine.jpg", img.GetAttribute("alt"));
        Assert.Equal("lazy", img.GetAttribute("loading"));
        Assert.NotNull(img.Closest("a[href='/api/attachments/5'][target='_blank']"));
    }

    [Fact]
    public void PdfAttachment_RendersPdfIconAndNoImage()
    {
        var cut = RenderWithAttachment(new LogAttachment { Id = 6, FileName = "invoice.pdf", ContentType = "application/pdf", FileSizeBytes = 4096 });

        Assert.Single(cut.FindAll(".modal-body .bi-file-earmark-pdf"));
        Assert.Empty(cut.FindAll(".modal-body img"));
    }

    [Fact]
    public void ImageLoadError_FallsBackToImageIcon()
    {
        var cut = RenderWithAttachment(new LogAttachment { Id = 7, FileName = "missing.png", ContentType = "image/png", FileSizeBytes = 1024 });

        cut.Find(".modal-body img").TriggerEvent("onerror", new Microsoft.AspNetCore.Components.Web.ErrorEventArgs());

        Assert.Empty(cut.FindAll(".modal-body img"));
        Assert.Single(cut.FindAll(".modal-body .bi-file-image"));
    }
}
