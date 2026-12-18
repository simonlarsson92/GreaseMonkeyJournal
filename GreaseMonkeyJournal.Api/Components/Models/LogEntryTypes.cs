namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// A log entry or reminder type: the value stored in the Type column and its display label.
/// </summary>
public sealed record LogEntryTypeOption(string Value, string Label);

/// <summary>
/// The cost of all entries of one type.
/// </summary>
public sealed record TypeCost(string Type, string Label, decimal Amount);

/// <summary>
/// The costs of one year: an amount per type in use (0 where the year has none) and the year's total.
/// </summary>
public sealed record YearTypeCosts(int Year, IReadOnlyList<TypeCost> Costs, decimal Total);

/// <summary>
/// The single list of log entry and reminder types, with their labels, badge classes and the
/// per-type cost breakdown. No DI and no I/O, so it can be unit tested directly.
/// Types are matched case-insensitively because existing data mixes casings.
/// </summary>
public static class LogEntryTypes
{
    public const string Repair = "repair";
    public const string Maintenance = "maintenance";
    public const string Inspection = "inspection";
    public const string Fuel = "fuel";
    public const string TyresParts = "tyres-parts";
    public const string Other = "other";

    /// <summary>
    /// Badge class for unknown or empty types; differs from every known type's class.
    /// </summary>
    public const string UnknownBadgeClass = "bg-light text-dark border";

    /// <summary>
    /// All types in display order.
    /// </summary>
    public static readonly IReadOnlyList<LogEntryTypeOption> All = new[]
    {
        new LogEntryTypeOption(Repair, "Repair"),
        new LogEntryTypeOption(Maintenance, "Maintenance"),
        new LogEntryTypeOption(Inspection, "Inspection"),
        new LogEntryTypeOption(Fuel, "Fuel"),
        new LogEntryTypeOption(TyresParts, "Tyres/Parts"),
        new LogEntryTypeOption(Other, "Other")
    };

    private static readonly Dictionary<string, string> BadgeClasses = new()
    {
        [Repair] = "bg-warning",
        [Maintenance] = "bg-success",
        [Inspection] = "bg-info",
        [Fuel] = "bg-primary",
        [TyresParts] = "bg-dark",
        [Other] = "bg-secondary"
    };

    private static LogEntryTypeOption? Find(string? type)
    {
        var trimmed = type?.Trim();
        return string.IsNullOrEmpty(trimmed)
            ? null
            : All.FirstOrDefault(t => string.Equals(t.Value, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Returns the label for a known type, the value unchanged for an unknown one, or "" for null/empty.
    /// </summary>
    public static string GetLabel(string? type) => Find(type)?.Label ?? type ?? string.Empty;

    /// <summary>
    /// Returns the Bootstrap badge class for a type, or <see cref="UnknownBadgeClass"/> for an unknown one.
    /// </summary>
    public static string GetBadgeClass(string? type) =>
        Find(type) is { } option ? BadgeClasses[option.Value] : UnknownBadgeClass;

    /// <summary>
    /// Returns the canonical stored value for a known type, or <see cref="Other"/> for anything else.
    /// </summary>
    public static string Normalize(string? type) => Find(type)?.Value ?? Other;

    /// <summary>
    /// Returns the total cost per type, for types with at least one entry, in list order.
    /// Unknown types are counted under Other, so the amounts sum to the total of all entries.
    /// </summary>
    public static IReadOnlyList<TypeCost> GetCostByType(IEnumerable<LogEntry> entries)
    {
        var byType = entries
            .GroupBy(e => Normalize(e.Type))
            .ToDictionary(g => g.Key, g => g.Sum(e => e.Cost));
        return All
            .Where(t => byType.ContainsKey(t.Value))
            .Select(t => new TypeCost(t.Value, t.Label, byType[t.Value]))
            .ToList();
    }

    /// <summary>
    /// Returns the costs of dated entries per year, newest first. Every row has an amount for each type
    /// used in any dated entry (0 where the year has none), in list order.
    /// </summary>
    public static IReadOnlyList<YearTypeCosts> GetCostByYear(IEnumerable<LogEntry> entries)
    {
        var dated = entries.Where(e => e.Date.HasValue).ToList();
        var typesInUse = GetCostByType(dated);
        return dated
            .GroupBy(e => e.Date!.Value.Year)
            .OrderByDescending(g => g.Key)
            .Select(g =>
            {
                var yearCosts = GetCostByType(g).ToDictionary(c => c.Type, c => c.Amount);
                var costs = typesInUse
                    .Select(t => new TypeCost(t.Type, t.Label, yearCosts.GetValueOrDefault(t.Type)))
                    .ToList();
                return new YearTypeCosts(g.Key, costs, g.Sum(e => e.Cost));
            })
            .ToList();
    }
}
