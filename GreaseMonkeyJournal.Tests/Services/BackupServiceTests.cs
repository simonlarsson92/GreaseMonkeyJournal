using System.IO.Compression;
using System.Text.Json;
using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace GreaseMonkeyJournal.Tests.Services;

public class BackupServiceTests : IDisposable
{
    private readonly string _contentRoot;
    private readonly string _uploadsDir;

    public BackupServiceTests()
    {
        _contentRoot = Path.Combine(Path.GetTempPath(), "gmj-backup-tests-" + Guid.NewGuid().ToString("N"));
        _uploadsDir = Path.Combine(_contentRoot, "uploads");
        Directory.CreateDirectory(_uploadsDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_contentRoot))
            Directory.Delete(_contentRoot, recursive: true);
    }

    private static VehicleLogDbContext GetDbContext()
    {
        var options = new DbContextOptionsBuilder<VehicleLogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new VehicleLogDbContext(options);

        context.Vehicles.AddRange(
            new Vehicle { Id = 7, Make = "Volvo", Model = "V70", Year = 2005, Registration = "ABC123", SpeedometerType = SpeedometerType.KM, VehicleType = VehicleType.Car },
            new Vehicle { Id = 9, Make = "Kuhn", Model = "GF 8712", Year = 2021, VehicleType = VehicleType.TractorImplement, SerialNumber = "SN-1" });
        context.LogEntries.AddRange(
            new LogEntry { Id = 11, VehicleId = 7, Date = new DateTime(2026, 5, 1), Description = "Oil change", Cost = 49.5m, Type = "maintenance", SpeedometerReading = 123456m },
            new LogEntry { Id = 12, VehicleId = 9, Description = "Tine", Cost = 10m, Type = "repair" });
        context.Reminders.Add(new Reminder { Id = 21, VehicleId = 7, Description = "Inspection", DueDate = new DateTime(2027, 1, 1), Type = "inspection" });
        context.NotificationSettings.Add(new NotificationSettings { Id = 31, UserEmail = "me@example.com" });
        context.VehicleInfoCards.Add(new VehicleInfoCard { Id = 41, VehicleId = 9, Title = "Rake", Details = "Article #12345" });
        context.SaveChanges();

        return context;
    }

    private BackupService CreateService(VehicleLogDbContext context)
    {
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.ContentRootPath).Returns(_contentRoot);
        return new BackupService(context, env.Object, new Mock<ILogger<BackupService>>().Object);
    }

    private static void AddAttachment(VehicleLogDbContext context, int id, string storedFileName)
    {
        context.LogAttachments.Add(new LogAttachment
        {
            Id = id, LogEntryId = 11, FileName = "receipt.pdf", StoredFileName = storedFileName,
            ContentType = "application/pdf", FileSizeBytes = 3, UploadedAt = new DateTime(2026, 5, 2, 0, 0, 0, DateTimeKind.Utc)
        });
        context.SaveChanges();
    }

    private async Task<ZipArchive> ExportAsync(VehicleLogDbContext context)
    {
        var output = new MemoryStream();
        await CreateService(context).WriteBackupAsync(output, CancellationToken.None);
        output.Position = 0;
        return new ZipArchive(output, ZipArchiveMode.Read);
    }

    private static JsonElement ReadJson(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName);
        Assert.NotNull(entry);
        using var stream = entry.Open();
        return JsonDocument.Parse(stream).RootElement.Clone();
    }

    private static byte[] ReadBytes(ZipArchive archive, string entryName)
    {
        using var stream = archive.GetEntry(entryName)!.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    [Fact]
    public async Task WriteBackupAsync_ExportsEveryTableFlatWithIdsAndForeignKeys()
    {
        using var context = GetDbContext();
        AddAttachment(context, 51, "a.pdf");
        File.WriteAllBytes(Path.Combine(_uploadsDir, "a.pdf"), [1, 2, 3]);

        using var archive = await ExportAsync(context);

        var vehicles = ReadJson(archive, "data/vehicles.json");
        Assert.Equal(2, vehicles.GetArrayLength());
        var volvo = vehicles.EnumerateArray().Single(v => v.GetProperty("Id").GetInt32() == 7);
        Assert.Equal("ABC123", volvo.GetProperty("Registration").GetString());
        Assert.Equal((int)SpeedometerType.KM, volvo.GetProperty("SpeedometerType").GetInt32());
        Assert.False(volvo.TryGetProperty("Reminders", out _));
        Assert.False(volvo.TryGetProperty("InfoCards", out _));

        var logEntries = ReadJson(archive, "data/logEntries.json");
        Assert.Equal(2, logEntries.GetArrayLength());
        var oil = logEntries.EnumerateArray().Single(e => e.GetProperty("Id").GetInt32() == 11);
        Assert.Equal(7, oil.GetProperty("VehicleId").GetInt32());
        Assert.Equal(49.5m, oil.GetProperty("Cost").GetDecimal());
        Assert.False(oil.TryGetProperty("Vehicle", out _));
        Assert.False(oil.TryGetProperty("Attachments", out _));

        var reminder = ReadJson(archive, "data/reminders.json").EnumerateArray().Single();
        Assert.Equal(21, reminder.GetProperty("Id").GetInt32());
        Assert.Equal(7, reminder.GetProperty("VehicleId").GetInt32());

        var settings = ReadJson(archive, "data/notificationSettings.json").EnumerateArray().Single();
        Assert.Equal(31, settings.GetProperty("Id").GetInt32());
        Assert.Equal("me@example.com", settings.GetProperty("UserEmail").GetString());

        var card = ReadJson(archive, "data/vehicleInfoCards.json").EnumerateArray().Single();
        Assert.Equal(41, card.GetProperty("Id").GetInt32());
        Assert.Equal(9, card.GetProperty("VehicleId").GetInt32());

        var attachment = ReadJson(archive, "data/logAttachments.json").EnumerateArray().Single();
        Assert.Equal(51, attachment.GetProperty("Id").GetInt32());
        Assert.Equal(11, attachment.GetProperty("LogEntryId").GetInt32());
        Assert.Equal("a.pdf", attachment.GetProperty("StoredFileName").GetString());
        Assert.False(attachment.TryGetProperty("LogEntry", out _));

        var manifest = ReadJson(archive, "manifest.json");
        Assert.Equal("greasemonkey-backup", manifest.GetProperty("format").GetString());
        Assert.Equal(1, manifest.GetProperty("formatVersion").GetInt32());
        Assert.False(string.IsNullOrEmpty(manifest.GetProperty("appVersion").GetString()));
        var schemaVersion = manifest.GetProperty("schemaVersion").GetString()!;
        Assert.Matches(@"^\d{14}_\w+$", schemaVersion);
        Assert.True(string.CompareOrdinal(schemaVersion, "20261116194310_AddLogAttachments") >= 0);
        Assert.EndsWith("Z", manifest.GetProperty("exportedAtUtc").GetString());
        var tables = manifest.GetProperty("tables");
        Assert.Equal(2, tables.GetProperty("vehicles").GetInt32());
        Assert.Equal(2, tables.GetProperty("logEntries").GetInt32());
        Assert.Equal(1, tables.GetProperty("reminders").GetInt32());
        Assert.Equal(1, tables.GetProperty("notificationSettings").GetInt32());
        Assert.Equal(1, tables.GetProperty("vehicleInfoCards").GetInt32());
        Assert.Equal(1, tables.GetProperty("logAttachments").GetInt32());
        Assert.Equal(1, manifest.GetProperty("attachmentFilesIncluded").GetInt32());
        Assert.Equal(0, manifest.GetProperty("missingAttachments").GetArrayLength());
    }

    [Fact]
    public async Task WriteBackupAsync_IncludesAttachmentFilesWithIdenticalBytes()
    {
        using var context = GetDbContext();
        var first = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x00, 0xFF };
        var second = Enumerable.Range(0, 200_000).Select(i => (byte)(i * 31)).ToArray();
        AddAttachment(context, 51, "first.pdf");
        AddAttachment(context, 52, "second.png");
        File.WriteAllBytes(Path.Combine(_uploadsDir, "first.pdf"), first);
        File.WriteAllBytes(Path.Combine(_uploadsDir, "second.png"), second);

        using var archive = await ExportAsync(context);

        Assert.Equal(first, ReadBytes(archive, "uploads/first.pdf"));
        Assert.Equal(second, ReadBytes(archive, "uploads/second.png"));
        Assert.Equal(2, ReadJson(archive, "manifest.json").GetProperty("attachmentFilesIncluded").GetInt32());
    }

    [Fact]
    public async Task WriteBackupAsync_MissingFile_IsListedAndOtherFilesAreIncluded()
    {
        using var context = GetDbContext();
        AddAttachment(context, 51, "present.pdf");
        AddAttachment(context, 52, "gone.pdf");
        File.WriteAllBytes(Path.Combine(_uploadsDir, "present.pdf"), [9, 8, 7]);

        using var archive = await ExportAsync(context);

        Assert.NotNull(archive.GetEntry("uploads/present.pdf"));
        Assert.Null(archive.GetEntry("uploads/gone.pdf"));
        var manifest = ReadJson(archive, "manifest.json");
        Assert.Equal(1, manifest.GetProperty("attachmentFilesIncluded").GetInt32());
        var missing = manifest.GetProperty("missingAttachments").EnumerateArray().Single();
        Assert.Equal(52, missing.GetProperty("id").GetInt32());
        Assert.Equal("gone.pdf", missing.GetProperty("storedFileName").GetString());
        Assert.Equal("not found", missing.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task WriteBackupAsync_UploadsFolderAbsent_CompletesAndListsMissing()
    {
        Directory.Delete(_uploadsDir);
        using var context = GetDbContext();
        AddAttachment(context, 51, "a.pdf");

        using var archive = await ExportAsync(context);

        var missing = ReadJson(archive, "manifest.json").GetProperty("missingAttachments").EnumerateArray().Single();
        Assert.Equal("not found", missing.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task WriteBackupAsync_PathTraversalName_IsNotIncludedAndListedAsInvalid()
    {
        using var context = GetDbContext();
        File.WriteAllText(Path.Combine(_contentRoot, "secret.txt"), "top secret");
        AddAttachment(context, 51, "../secret.txt");
        AddAttachment(context, 52, "..\\secret.txt");
        AddAttachment(context, 53, "");

        using var archive = await ExportAsync(context);

        Assert.DoesNotContain(archive.Entries, e => e.FullName.StartsWith("uploads/", StringComparison.Ordinal));
        Assert.DoesNotContain(archive.Entries, e => e.FullName.Contains("secret", StringComparison.Ordinal));
        var manifest = ReadJson(archive, "manifest.json");
        Assert.Equal(0, manifest.GetProperty("attachmentFilesIncluded").GetInt32());
        var missing = manifest.GetProperty("missingAttachments").EnumerateArray().ToList();
        Assert.Equal(new[] { 51, 52, 53 }, missing.Select(m => m.GetProperty("id").GetInt32()));
        Assert.All(missing, m => Assert.Equal("invalid name", m.GetProperty("reason").GetString()));
    }

    [Fact]
    public async Task WriteBackupAsync_NeverWritesSynchronouslyToTheOutput()
    {
        using var context = GetDbContext();
        AddAttachment(context, 51, "a.pdf");
        File.WriteAllBytes(Path.Combine(_uploadsDir, "a.pdf"), [1, 2, 3]);
        var output = new AsyncOnlyStream();

        await CreateService(context).WriteBackupAsync(output, CancellationToken.None);

        output.Inner.Position = 0;
        using var archive = new ZipArchive(output.Inner, ZipArchiveMode.Read);
        Assert.Equal(new byte[] { 1, 2, 3 }, ReadBytes(archive, "uploads/a.pdf"));
        Assert.Equal(1, ReadJson(archive, "manifest.json").GetProperty("tables").GetProperty("logAttachments").GetInt32());
    }

    [Fact]
    public async Task WriteBackupAsync_DoesNotChangeTheDatabase()
    {
        using var context = GetDbContext();
        AddAttachment(context, 51, "a.pdf");
        AddAttachment(context, 52, "gone.pdf");
        File.WriteAllBytes(Path.Combine(_uploadsDir, "a.pdf"), [1]);

        int[] Counts() =>
        [
            context.Vehicles.Count(), context.LogEntries.Count(), context.Reminders.Count(),
            context.NotificationSettings.Count(), context.VehicleInfoCards.Count(), context.LogAttachments.Count()
        ];
        var before = Counts();

        using var archive = await ExportAsync(context);

        Assert.Equal(before, Counts());
        Assert.Equal(new[] { "a.pdf" }, Directory.GetFiles(_uploadsDir).Select(Path.GetFileName));
    }

    /// <summary>
    /// Non-seekable output that throws on synchronous writes and flushes, like Kestrel's response body
    /// with AllowSynchronousIO = false.
    /// </summary>
    private sealed class AsyncOnlyStream : Stream
    {
        public MemoryStream Inner { get; } = new();

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new InvalidOperationException("Synchronous operations are disallowed.");
        public override void Write(ReadOnlySpan<byte> buffer) =>
            throw new InvalidOperationException("Synchronous operations are disallowed.");
        public override void Flush() =>
            throw new InvalidOperationException("Synchronous operations are disallowed.");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Inner.Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
