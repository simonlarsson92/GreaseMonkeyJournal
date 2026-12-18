using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using GreaseMonkeyJournal.Api.Components.DbContext;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GreaseMonkeyJournal.Api.Components.Services;

public class BackupService : IBackupService
{
    public const string Format = "greasemonkey-backup";
    public const int FormatVersion = 1;

    private static readonly JsonSerializerOptions DataJsonOptions = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly VehicleLogDbContext _context;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<BackupService> _logger;

    public BackupService(VehicleLogDbContext context, IWebHostEnvironment env, ILogger<BackupService> logger)
    {
        _context = context;
        _env = env;
        _logger = logger;
    }

    public async Task WriteBackupAsync(Stream output, CancellationToken ct)
    {
        var asyncOutput = new AsyncWriteStream(output);
        await using (var archive = await ZipArchive.CreateAsync(asyncOutput, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, ct))
        {
            await WriteEntriesAsync(archive, ct);
        }
        await asyncOutput.FlushAsync(ct);
    }

    private async Task WriteEntriesAsync(ZipArchive archive, CancellationToken ct)
    {
        // Keys match the data file names (data/<key>.json)
        var tables = new Dictionary<string, int>
        {
            ["vehicles"] = await WriteTableAsync(archive, "vehicles", _context.Vehicles, ct),
            ["logEntries"] = await WriteTableAsync(archive, "logEntries", _context.LogEntries, ct),
            ["reminders"] = await WriteTableAsync(archive, "reminders", _context.Reminders, ct),
            ["notificationSettings"] = await WriteTableAsync(archive, "notificationSettings", _context.NotificationSettings, ct),
            ["vehicleInfoCards"] = await WriteTableAsync(archive, "vehicleInfoCards", _context.VehicleInfoCards, ct),
            ["logAttachments"] = await WriteTableAsync(archive, "logAttachments", _context.LogAttachments, ct)
        };

        var (filesIncluded, missing) = await WriteAttachmentFilesAsync(archive, ct);

        var manifest = new BackupManifest(
            Format,
            FormatVersion,
            GetAppVersion(),
            GetSchemaVersion(),
            DateTime.UtcNow,
            tables,
            filesIncluded,
            missing);

        var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
        await using (var manifestStream = await manifestEntry.OpenAsync(ct))
        {
            await JsonSerializer.SerializeAsync(manifestStream, manifest, ManifestJsonOptions, ct);
        }

        _logger.LogInformation("Exported backup with {AttachmentFiles} attachment files and {MissingAttachments} missing attachments",
            filesIncluded, missing.Count);
    }

    /// <summary>
    /// Writes one table as a JSON array of flat objects: every scalar column of the EF model, no navigations.
    /// Returns the number of rows written.
    /// </summary>
    private async Task<int> WriteTableAsync<T>(ZipArchive archive, string name, IQueryable<T> query, CancellationToken ct)
        where T : class
    {
        var properties = _context.Model.FindEntityType(typeof(T))!
            .GetProperties()
            .Where(p => p.PropertyInfo != null)
            .ToList();

        var entry = archive.CreateEntry($"data/{name}.json", CompressionLevel.Optimal);
        await using var entryStream = await entry.OpenAsync(ct);
        await using var writer = new Utf8JsonWriter(entryStream, new JsonWriterOptions { Indented = true });

        var count = 0;
        writer.WriteStartArray();
        await foreach (var row in query.AsNoTracking().AsAsyncEnumerable().WithCancellation(ct))
        {
            writer.WriteStartObject();
            foreach (var property in properties)
            {
                writer.WritePropertyName(property.Name);
                JsonSerializer.Serialize(writer, property.PropertyInfo!.GetValue(row), property.ClrType, DataJsonOptions);
            }
            writer.WriteEndObject();
            count++;

            if (writer.BytesPending > 32 * 1024)
                await writer.FlushAsync(ct);
        }
        writer.WriteEndArray();
        await writer.FlushAsync(ct);

        return count;
    }

    /// <summary>
    /// Copies each attachment's file from the uploads folder into uploads/&lt;StoredFileName&gt;.
    /// Only names from LogAttachments rows are opened, and only plain file names inside the uploads folder.
    /// </summary>
    private async Task<(int FilesIncluded, List<MissingAttachment> Missing)> WriteAttachmentFilesAsync(ZipArchive archive, CancellationToken ct)
    {
        var uploadsDir = Path.Combine(_env.ContentRootPath, "uploads");
        var attachments = await _context.LogAttachments
            .AsNoTracking()
            .OrderBy(a => a.Id)
            .Select(a => new { a.Id, a.StoredFileName })
            .ToListAsync(ct);

        var filesIncluded = 0;
        var missing = new List<MissingAttachment>();
        foreach (var attachment in attachments)
        {
            var name = attachment.StoredFileName;
            if (!IsSafeFileName(name))
            {
                _logger.LogWarning("Skipping attachment {AttachmentId} in backup: invalid stored file name", attachment.Id);
                missing.Add(new MissingAttachment(attachment.Id, name, "invalid name"));
                continue;
            }

            var filePath = Path.Combine(uploadsDir, name);
            if (!File.Exists(filePath))
            {
                _logger.LogWarning("Attachment {AttachmentId} file {StoredFileName} not found; skipping it in backup", attachment.Id, name);
                missing.Add(new MissingAttachment(attachment.Id, name, "not found"));
                continue;
            }

            var entry = archive.CreateEntry($"uploads/{name}", CompressionLevel.Optimal);
            await using (var entryStream = await entry.OpenAsync(ct))
            await using (var source = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
            {
                await source.CopyToAsync(entryStream, ct);
            }
            filesIncluded++;
        }

        return (filesIncluded, missing);
    }

    private static bool IsSafeFileName(string? name) =>
        !string.IsNullOrEmpty(name)
        && !name.Contains("..")
        && name.IndexOfAny(['/', '\\', Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) < 0
        && name == Path.GetFileName(name);

    private static string? GetAppVersion()
    {
        var assembly = typeof(BackupService).Assembly;
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString();
    }

    /// <summary>
    /// The id of the newest migration compiled into the app; startup applies all migrations, so it is the
    /// schema the data was exported from. Reflection works under any provider, including InMemory.
    /// </summary>
    private static string? GetSchemaVersion() =>
        typeof(VehicleLogDbContext).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<DbContextAttribute>()?.ContextType == typeof(VehicleLogDbContext))
            .Select(t => t.GetCustomAttribute<MigrationAttribute>()?.Id)
            .Where(id => id != null)
            .OrderBy(id => id, StringComparer.Ordinal)
            .LastOrDefault();

    private sealed record BackupManifest(
        string Format,
        int FormatVersion,
        string? AppVersion,
        string? SchemaVersion,
        DateTime ExportedAtUtc,
        Dictionary<string, int> Tables,
        int AttachmentFilesIncluded,
        List<MissingAttachment> MissingAttachments);

    private sealed record MissingAttachment(int Id, string StoredFileName, string Reason);

    /// <summary>
    /// Write-only wrapper that never writes to the inner stream synchronously. Kestrel disallows synchronous IO,
    /// but ZipArchive still writes small headers (data descriptors, central directory) with synchronous Write calls.
    /// Those are buffered and sent ahead of the next asynchronous write or flush; file data passes straight through.
    /// </summary>
    private sealed class AsyncWriteStream(Stream inner) : Stream
    {
        private readonly MemoryStream _pending = new();

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => _pending.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => _pending.Write(buffer);

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await WritePendingAsync(cancellationToken);
            await inner.WriteAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        // Nothing is sent synchronously; pending bytes go out on the next WriteAsync or FlushAsync
        public override void Flush() { }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            await WritePendingAsync(cancellationToken);
            await inner.FlushAsync(cancellationToken);
        }

        private async Task WritePendingAsync(CancellationToken cancellationToken)
        {
            if (_pending.Length == 0) return;
            await inner.WriteAsync(_pending.GetBuffer().AsMemory(0, (int)_pending.Length), cancellationToken);
            _pending.SetLength(0);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
