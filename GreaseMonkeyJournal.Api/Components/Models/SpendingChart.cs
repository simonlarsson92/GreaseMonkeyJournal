using System.Globalization;

namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// One bar of a spending chart: its label, its cost per type (types with entries only, in list order)
/// and its total.
/// </summary>
public sealed record ChartBar(string Label, IReadOnlyList<TypeCost> Segments, decimal Total);

/// <summary>
/// Groups log entry costs into bars for the spending charts. No DI and no I/O, so it can be
/// unit tested directly. Undated entries are skipped.
/// </summary>
public static class SpendingChart
{
    /// <summary>
    /// Returns one bar per calendar year with at least one dated entry, oldest first, labelled with the year.
    /// </summary>
    public static IReadOnlyList<ChartBar> GetYearBars(IEnumerable<LogEntry> entries) =>
        entries
            .Where(e => e.Date.HasValue)
            .GroupBy(e => e.Date!.Value.Year)
            .OrderBy(g => g.Key)
            .Select(g => ToBar(g.Key.ToString(CultureInfo.InvariantCulture), g.ToList()))
            .ToList();

    /// <summary>
    /// Returns exactly 12 bars, oldest first, ending with the month of <paramref name="today"/>.
    /// Labels are "MMM yyyy" in the invariant culture; months without entries have a total of 0.
    /// </summary>
    public static IReadOnlyList<ChartBar> GetMonthBars(IEnumerable<LogEntry> entries, DateTime today)
    {
        var dated = entries.Where(e => e.Date.HasValue).ToList();
        var lastMonth = new DateTime(today.Year, today.Month, 1);
        return Enumerable.Range(0, 12)
            .Select(i => lastMonth.AddMonths(i - 11))
            .Select(month => ToBar(
                month.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                dated.Where(e => e.Date!.Value.Year == month.Year && e.Date.Value.Month == month.Month).ToList()))
            .ToList();
    }

    private static ChartBar ToBar(string label, List<LogEntry> entries) =>
        new(label, LogEntryTypes.GetCostByType(entries), entries.Sum(e => e.Cost));
}
