using System.Globalization;

namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// Formats amounts in the user's currency using a culture that matches the currency code.
/// No DI and no I/O, so it can be unit tested directly.
/// </summary>
public static class CurrencyFormat
{
    private const string DefaultCulture = "en-US";

    private static readonly Dictionary<string, string> CurrencyCultureMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = "en-US",
        ["EUR"] = "de-DE",
        ["GBP"] = "en-GB",
        ["SEK"] = "sv-SE"
    };

    /// <summary>
    /// Formats <paramref name="amount"/> as currency in the culture mapped to <paramref name="currencyCode"/>,
    /// or en-US for an unknown code.
    /// </summary>
    public static string Format(decimal amount, string currencyCode)
    {
        if (!CurrencyCultureMap.TryGetValue(currencyCode, out var cultureName))
            cultureName = DefaultCulture;
        return amount.ToString("C", CultureInfo.GetCultureInfo(cultureName));
    }
}
