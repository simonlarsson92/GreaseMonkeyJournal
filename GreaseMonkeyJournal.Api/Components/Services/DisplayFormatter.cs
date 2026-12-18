using System.Globalization;

namespace GreaseMonkeyJournal.Api.Components.Services;

/// <summary>
/// Formats dates, numbers and currency for display according to the user's
/// date/number format and currency preferences.
/// </summary>
public class DisplayFormatter
{
    private const string DefaultDateFormat = "en-US";
    private const string DefaultCurrencyCode = "USD";
    private const string IsoFormat = "ISO";

    private static readonly Dictionary<string, (string CurrentYear, string OtherYear)> CompactPatterns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] = ("MMM dd", "MMM dd, yyyy"),
        ["en-GB"] = ("dd MMM", "dd MMM yyyy"),
        ["sv-SE"] = ("d MMM", "d MMM yyyy"),
        ["de-DE"] = ("dd. MMM", "dd. MMM yyyy"),
        [IsoFormat] = ("MM-dd", "yyyy-MM-dd")
    };

    private static readonly Dictionary<string, string> CurrencyCultureMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = "en-US",
        ["EUR"] = "de-DE",
        ["GBP"] = "en-GB",
        ["SEK"] = "sv-SE"
    };

    private readonly bool _isIso;
    private readonly CultureInfo _culture;
    private readonly CultureInfo _currencyCulture;
    private readonly (string CurrentYear, string OtherYear) _compactPattern;
    private readonly int _currentYear;

    public DisplayFormatter(string dateFormat, string currencyCode, DateTime? today = null)
    {
        if (string.IsNullOrWhiteSpace(dateFormat) || !CompactPatterns.ContainsKey(dateFormat))
            dateFormat = DefaultDateFormat;
        if (string.IsNullOrWhiteSpace(currencyCode) || !CurrencyCultureMap.ContainsKey(currencyCode))
            currencyCode = DefaultCurrencyCode;

        _isIso = string.Equals(dateFormat, IsoFormat, StringComparison.OrdinalIgnoreCase);
        _culture = _isIso ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(dateFormat);
        _currencyCulture = CultureInfo.GetCultureInfo(CurrencyCultureMap[currencyCode]);
        _compactPattern = CompactPatterns[dateFormat];
        _currentYear = (today ?? System.DateTime.Today).Year;
    }

    public string ShortDate(DateTime? date)
    {
        if (date is null)
            return "N/A";

        return date.Value.ToString(_isIso ? "yyyy-MM-dd" : "d", _culture);
    }

    public string CompactDate(DateTime? date)
    {
        if (date is null)
            return "N/A";

        var pattern = date.Value.Year == _currentYear ? _compactPattern.CurrentYear : _compactPattern.OtherYear;
        return date.Value.ToString(pattern, _culture);
    }

    public string DateAndTime(DateTime value)
    {
        return value.ToString(_isIso ? "yyyy-MM-dd HH:mm" : "g", _culture);
    }

    public string Number(decimal value)
    {
        return value.ToString("N0", _culture);
    }

    public string Number(int value)
    {
        return value.ToString("N0", _culture);
    }

    public string Currency(decimal amount)
    {
        return amount.ToString("C", _currencyCulture);
    }
}
