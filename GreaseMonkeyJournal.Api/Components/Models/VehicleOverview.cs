namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// Pure selection helpers behind the vehicle details hub (service status, upcoming reminders,
/// recent entries) and the CreateReminder vehicle preselection. No DI and no I/O, so they can be
/// unit tested without rendering components.
/// </summary>
public static class VehicleOverview
{
    /// <summary>
    /// Returns the highest recorded speedometer reading, or null when no entry has one.
    /// The maximum is used rather than the newest entry's reading so back-dated entries don't hide it.
    /// </summary>
    public static decimal? GetLatestReading(IEnumerable<LogEntry> entries) =>
        entries.Max(e => e.SpeedometerReading);

    /// <summary>
    /// Returns the latest-dated maintenance entry (type matched case-insensitively), or null.
    /// </summary>
    public static LogEntry? GetLastService(IEnumerable<LogEntry> entries) =>
        entries
            .Where(e => e.Date.HasValue && string.Equals(e.Type, "maintenance", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.Date)
            .FirstOrDefault();

    /// <summary>
    /// Returns up to <paramref name="count"/> uncompleted reminders, soonest due first
    /// (so overdue reminders come first).
    /// </summary>
    public static List<Reminder> GetUpcomingReminders(IEnumerable<Reminder> reminders, int count = 3) =>
        reminders
            .Where(r => !r.IsCompleted)
            .OrderBy(r => r.DueDate)
            .Take(count)
            .ToList();

    /// <summary>
    /// Returns up to <paramref name="count"/> entries, newest date first, with undated entries last.
    /// </summary>
    public static List<LogEntry> GetRecentEntries(IEnumerable<LogEntry> entries, int count = 5) =>
        entries
            .OrderBy(e => e.Date.HasValue ? 0 : 1)
            .ThenByDescending(e => e.Date)
            .Take(count)
            .ToList();

    /// <summary>
    /// True when the reminder is not completed and its due date is before <paramref name="today"/>.
    /// </summary>
    public static bool IsOverdue(Reminder reminder, DateTime today) =>
        !reminder.IsCompleted && reminder.DueDate.Date < today.Date;

    /// <summary>
    /// Resolves a "vehicleId" query string value to one of <paramref name="vehicles"/>.
    /// Returns null for missing, non-numeric, non-positive or unknown ids.
    /// </summary>
    public static Vehicle? ResolvePreselectedVehicle(string? vehicleIdQuery, IEnumerable<Vehicle> vehicles)
    {
        if (string.IsNullOrEmpty(vehicleIdQuery) || !int.TryParse(vehicleIdQuery, out var id) || id <= 0)
            return null;

        return vehicles.FirstOrDefault(v => v.Id == id);
    }
}
