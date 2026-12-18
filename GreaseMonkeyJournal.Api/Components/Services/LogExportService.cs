using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Api.Components.Services;

public class LogExportService : ILogExportService
{
    private const string ContentType = "text/csv; charset=utf-8";

    private readonly ILogEntryService _logEntryService;
    private readonly IVehicleService _vehicleService;

    public LogExportService(ILogEntryService logEntryService, IVehicleService vehicleService)
    {
        _logEntryService = logEntryService;
        _vehicleService = vehicleService;
    }

    public async Task<LogExportFile?> ExportAsync(int? vehicleId)
    {
        Vehicle? vehicle = null;
        List<LogEntry> entries;

        if (vehicleId.HasValue)
        {
            // Ids are positive; VehicleService rejects non-positive ids, so treat them as not found
            if (vehicleId.Value <= 0) return null;
            vehicle = await _vehicleService.GetByIdAsync(vehicleId.Value);
            if (vehicle == null) return null;
            entries = await _logEntryService.GetByVehicleIdAsync(vehicleId.Value);
        }
        else
        {
            entries = await _logEntryService.GetAllAsync();
        }

        var csv = BuildCsv(entries, includeVehicleColumn: !vehicleId.HasValue);
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var content = encoding.GetPreamble().Concat(encoding.GetBytes(csv)).ToArray();

        return new LogExportFile(content, ContentType, GetFileName(vehicle, DateTime.Today));
    }

    public string BuildCsv(IEnumerable<LogEntry> entries, bool includeVehicleColumn)
    {
        var sb = new StringBuilder();
        var header = includeVehicleColumn
            ? new[] { "Date", "Vehicle", "Type", "Description", "Cost", "Speedometer Reading", "Notes" }
            : new[] { "Date", "Type", "Description", "Cost", "Speedometer Reading", "Notes" };
        AppendRow(sb, header);

        // OrderBy is a stable sort, and null dates sort first
        foreach (var entry in entries.OrderBy(e => e.Date))
        {
            var fields = new List<string>
            {
                entry.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty
            };
            if (includeVehicleColumn)
                fields.Add(GuardFormula(FormatVehicle(entry.Vehicle)));
            fields.Add(GuardFormula(entry.Type ?? string.Empty));
            fields.Add(GuardFormula(entry.Description ?? string.Empty));
            fields.Add(entry.Cost.ToString("0.00", CultureInfo.InvariantCulture));
            fields.Add(FormatReading(entry));
            fields.Add(GuardFormula(entry.Notes ?? string.Empty));
            AppendRow(sb, fields);
        }

        return sb.ToString();
    }

    public string GetFileName(Vehicle? vehicle, DateTime date)
    {
        var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (vehicle == null)
            return $"maintenance-logs-{dateText}.csv";

        return $"{SanitizeFileNamePart(vehicle.Make)}-{SanitizeFileNamePart(vehicle.Model)}-maintenance-log-{dateText}.csv";
    }

    private static string FormatVehicle(Vehicle? vehicle) =>
        vehicle == null
            ? string.Empty
            : $"{vehicle.Make} {vehicle.Model} {vehicle.GetIdentifierParenthetical()}".Trim();

    private static string FormatReading(LogEntry entry)
    {
        if (entry.SpeedometerReading == null || entry.Vehicle == null) return string.Empty;

        var unit = entry.Vehicle.SpeedometerType switch
        {
            SpeedometerType.KM => "km",
            SpeedometerType.Hours => "h",
            _ => null
        };
        if (unit == null) return string.Empty;

        return $"{entry.SpeedometerReading.Value.ToString("0.##", CultureInfo.InvariantCulture)} {unit}";
    }

    // Prefix values that spreadsheet apps would evaluate as formulas
    private static string GuardFormula(string value) =>
        value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? "'" + value : value;

    private static string Quote(string value) =>
        value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    private static void AppendRow(StringBuilder sb, IEnumerable<string> fields)
    {
        sb.Append(string.Join(",", fields.Select(Quote)));
        sb.Append("\r\n");
    }

    private static string SanitizeFileNamePart(string? value)
    {
        var result = Regex.Replace(value ?? string.Empty, @"\s+", "-");
        result = Regex.Replace(result, @"[^\p{L}\p{Nd}_-]", string.Empty).Trim('-');
        return result.Length == 0 ? "vehicle" : result;
    }
}
