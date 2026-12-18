using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Api.Components.Services;

public record LogExportFile(byte[] Content, string ContentType, string FileName);

/// <summary>
/// Builds CSV exports of maintenance log entries for a single vehicle or for all vehicles.
/// </summary>
public interface ILogExportService
{
    /// <summary>
    /// Builds the CSV text (header plus one row per entry, sorted by date ascending).
    /// The Vehicle column is included only when <paramref name="includeVehicleColumn"/> is true.
    /// </summary>
    string BuildCsv(IEnumerable<LogEntry> entries, bool includeVehicleColumn);

    /// <summary>
    /// Returns the download file name; a null vehicle gives the all-vehicles file name.
    /// </summary>
    string GetFileName(Vehicle? vehicle, DateTime date);

    /// <summary>
    /// Exports the entries for one vehicle, or for all vehicles when <paramref name="vehicleId"/> is null.
    /// Returns null when a vehicle id is given but no such vehicle exists.
    /// </summary>
    Task<LogExportFile?> ExportAsync(int? vehicleId);
}
