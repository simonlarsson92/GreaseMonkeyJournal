namespace GreaseMonkeyJournal.Api.Components.Services;

/// <summary>
/// Exports the whole journal (every table plus attachment files) as a single zip archive.
/// </summary>
public interface IBackupService
{
    /// <summary>
    /// Writes the backup zip to <paramref name="output"/>: <c>manifest.json</c>, one
    /// <c>data/*.json</c> file per table and <c>uploads/&lt;StoredFileName&gt;</c> per attachment file.
    /// Read-only: never writes to the database or the uploads folder.
    /// </summary>
    /// <param name="output">The stream the archive is written to; left open.</param>
    /// <param name="ct">Cancels the export, for example when the client disconnects.</param>
    Task WriteBackupAsync(Stream output, CancellationToken ct);
}
