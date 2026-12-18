namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// Recurrence helpers for <see cref="Reminder"/>: the display text shown in reminder lists and
/// the default "next due" values suggested when a reminder is completed.
/// </summary>
public static class ReminderExtensions
{
    /// <summary>Number of days ahead a next reminder is due when no day interval applies.</summary>
    public const int DefaultNextDueDays = 30;

    /// <summary>
    /// Returns the recurrence as display text, e.g. "every 365 days / 250 h", or null when the
    /// reminder is not recurring. The reading part is shown only for vehicles with a speedometer.
    /// </summary>
    public static string? GetRecurrenceDisplay(this Reminder reminder, SpeedometerType speedometerType)
    {
        if (!reminder.IsRecurring)
            return null;

        var parts = new List<string>();
        if (reminder.RecurrenceIntervalDays.HasValue)
            parts.Add($"{reminder.RecurrenceIntervalDays.Value} days");

        if (reminder.RecurrenceIntervalSpeedometerUnits.HasValue && speedometerType != SpeedometerType.None)
            parts.Add($"{FormatReading(reminder.RecurrenceIntervalSpeedometerUnits.Value)} {GetUnitSuffix(speedometerType)}");

        return parts.Count == 0 ? null : "every " + string.Join(" / ", parts);
    }

    /// <summary>
    /// Returns the suggested due date for the next reminder: the log date plus the day interval for
    /// a recurring reminder with one, otherwise <paramref name="today"/> plus <see cref="DefaultNextDueDays"/>.
    /// </summary>
    public static DateTime GetDefaultNextDueDate(this Reminder reminder, DateTime logDate, DateTime today) =>
        reminder.IsRecurring && reminder.RecurrenceIntervalDays.HasValue
            ? logDate.AddDays(reminder.RecurrenceIntervalDays.Value)
            : today.AddDays(DefaultNextDueDays);

    /// <summary>
    /// Returns the suggested due reading for the next reminder: the entered reading plus the reading
    /// interval for a recurring reminder, or null when either value is unknown or the vehicle has no speedometer.
    /// </summary>
    public static decimal? GetDefaultNextDueSpeedometerReading(this Reminder reminder, decimal? reading, SpeedometerType speedometerType) =>
        reminder.IsRecurring && speedometerType != SpeedometerType.None && reading.HasValue && reminder.RecurrenceIntervalSpeedometerUnits.HasValue
            ? reading.Value + reminder.RecurrenceIntervalSpeedometerUnits.Value
            : null;

    /// <summary>Formats a reading without trailing zeros (250, not 250.000).</summary>
    public static string FormatReading(decimal value) => value.ToString("0.##########");

    private static string GetUnitSuffix(SpeedometerType speedometerType) =>
        speedometerType == SpeedometerType.Hours ? "h" : "km";
}
