namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// The status filters available on the All Reminders page.
/// </summary>
public enum ReminderStatus
{
    Pending,
    Overdue,
    DueSoon,
    Completed,
    All
}

/// <summary>
/// Shared overdue/due-soon rules and status filtering for reminders.
/// Callers pass <see cref="DateTime.Today"/> as <c>today</c>.
/// </summary>
public static class ReminderStatusFilter
{
    /// <summary>
    /// Number of days ahead (inclusive) that counts as "due soon".
    /// </summary>
    public const int DueSoonDays = 7;

    /// <summary>
    /// True when the reminder is not completed and its due date is before <paramref name="today"/>.
    /// </summary>
    public static bool IsOverdue(Reminder reminder, DateTime today)
    {
        return !reminder.IsCompleted && reminder.DueDate < today;
    }

    /// <summary>
    /// True when the reminder is not completed and is due between <paramref name="today"/>
    /// and <paramref name="today"/> + 7 days, inclusive.
    /// </summary>
    public static bool IsDueSoon(Reminder reminder, DateTime today)
    {
        return !reminder.IsCompleted && reminder.DueDate >= today && reminder.DueDate <= today.AddDays(DueSoonDays);
    }

    /// <summary>
    /// True when the reminder belongs in the given filter.
    /// </summary>
    public static bool Matches(Reminder reminder, ReminderStatus filter, DateTime today)
    {
        return filter switch
        {
            ReminderStatus.Pending => !reminder.IsCompleted,
            ReminderStatus.Overdue => IsOverdue(reminder, today),
            ReminderStatus.DueSoon => IsDueSoon(reminder, today),
            ReminderStatus.Completed => reminder.IsCompleted,
            ReminderStatus.All => true,
            _ => false
        };
    }

    /// <summary>
    /// Parses a <c>?status=</c> query value (case-insensitive). Null, empty or unknown values give <see cref="ReminderStatus.Pending"/>.
    /// </summary>
    public static ReminderStatus Parse(string? value)
    {
        return value?.ToLowerInvariant() switch
        {
            "overdue" => ReminderStatus.Overdue,
            "due-soon" => ReminderStatus.DueSoon,
            "completed" => ReminderStatus.Completed,
            "all" => ReminderStatus.All,
            _ => ReminderStatus.Pending
        };
    }

    /// <summary>
    /// Returns the <c>?status=</c> query value for a filter.
    /// </summary>
    public static string ToQueryValue(ReminderStatus filter)
    {
        return filter switch
        {
            ReminderStatus.Overdue => "overdue",
            ReminderStatus.DueSoon => "due-soon",
            ReminderStatus.Completed => "completed",
            ReminderStatus.All => "all",
            _ => "pending"
        };
    }
}
