using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace GreaseMonkeyJournal.Tests.Services;

public class LogAttachmentServiceTests : IDisposable
{
    private readonly string _contentRoot;
    private readonly string _uploadsDir;
    private readonly VehicleLogDbContext _context;
    private readonly LogAttachmentService _service;

    public LogAttachmentServiceTests()
    {
        _contentRoot = Path.Combine(Path.GetTempPath(), $"gmj-tests-{Guid.NewGuid():N}");
        _uploadsDir = Path.Combine(_contentRoot, "uploads");
        Directory.CreateDirectory(_uploadsDir);

        var options = new DbContextOptionsBuilder<VehicleLogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _context = new VehicleLogDbContext(options);

        _context.Vehicles.Add(new Vehicle { Id = 1, Make = "Toyota", Model = "Corolla", Year = 2020, Registration = "ABC123" });
        _context.LogEntries.AddRange(
            new LogEntry { Id = 1, VehicleId = 1, Description = "Oil Change", Type = "maintenance" },
            new LogEntry { Id = 2, VehicleId = 1, Description = "Brake Repair", Type = "repair" },
            new LogEntry { Id = 3, VehicleId = 1, Description = "Inspection", Type = "maintenance" });
        _context.SaveChanges();

        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.ContentRootPath).Returns(_contentRoot);

        _service = new LogAttachmentService(_context, env.Object, new Mock<ILogger<LogAttachmentService>>().Object);
    }

    public void Dispose()
    {
        _context.Dispose();
        if (Directory.Exists(_contentRoot))
            Directory.Delete(_contentRoot, recursive: true);
    }

    private string AddAttachment(int logEntryId, bool createFile = true)
    {
        var storedName = $"{Guid.NewGuid():N}.pdf";
        _context.LogAttachments.Add(new LogAttachment
        {
            LogEntryId = logEntryId,
            FileName = "invoice.pdf",
            StoredFileName = storedName,
            ContentType = "application/pdf",
            FileSizeBytes = 4,
            UploadedAt = DateTime.UtcNow
        });
        _context.SaveChanges();

        var path = Path.Combine(_uploadsDir, storedName);
        if (createFile)
            File.WriteAllText(path, "test");
        return path;
    }

    [Fact]
    public async Task DeleteByLogEntryIdAsync_DeletesFilesAndRows()
    {
        var file1 = AddAttachment(1);
        var file2 = AddAttachment(1);

        await _service.DeleteByLogEntryIdAsync(1);

        Assert.False(File.Exists(file1));
        Assert.False(File.Exists(file2));
        Assert.Empty(await _context.LogAttachments.Where(a => a.LogEntryId == 1).ToListAsync());
    }

    [Fact]
    public async Task DeleteByLogEntryIdAsync_MissingFile_DeletesOtherFileAndAllRows()
    {
        AddAttachment(1, createFile: false);
        var existing = AddAttachment(1);

        var exception = await Record.ExceptionAsync(() => _service.DeleteByLogEntryIdAsync(1));

        Assert.Null(exception);
        Assert.False(File.Exists(existing));
        Assert.Empty(await _context.LogAttachments.Where(a => a.LogEntryId == 1).ToListAsync());
    }

    [Fact]
    public async Task DeleteByLogEntryIdAsync_NoAttachments_LeavesOtherEntriesAlone()
    {
        var otherFile = AddAttachment(2);

        var exception = await Record.ExceptionAsync(() => _service.DeleteByLogEntryIdAsync(3));

        Assert.Null(exception);
        Assert.True(File.Exists(otherFile));
        Assert.Single(await _context.LogAttachments.Where(a => a.LogEntryId == 2).ToListAsync());
    }
}
