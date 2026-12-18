namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// The values a user records when completing a <see cref="Reminder"/>: the log entry to create
/// and, optionally, the next reminder to schedule.
/// </summary>
public class ReminderCompletion
{
    public string LogDescription { get; set; } = string.Empty;
    public DateTime LogDate { get; set; }
    public decimal Cost { get; set; }
    public decimal? SpeedometerReading { get; set; } // Reading in KM or Hours at the time of the work
    public string? Notes { get; set; }
    public bool ScheduleNext { get; set; }
    public DateTime? NextDueDate { get; set; }
    public decimal? NextDueSpeedometerReading { get; set; }
}
