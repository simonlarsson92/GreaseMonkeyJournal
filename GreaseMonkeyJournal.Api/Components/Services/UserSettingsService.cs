using Microsoft.JSInterop;
using Microsoft.Extensions.Logging;

namespace GreaseMonkeyJournal.Api.Components.Services;

public class UserSettingsService : IUserSettingsService
{
    private readonly IJSRuntime _jsRuntime;
    private readonly ILogger<UserSettingsService> _logger;
    private const string CurrencyCodeKey = "currencyCode";
    private const string DefaultCurrencyCode = "USD";
    private static readonly HashSet<string> SupportedCurrencyCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "USD",
        "EUR",
        "GBP",
        "SEK"
    };
    private const string DateFormatKey = "dateFormat";
    private const string DefaultDateFormat = "en-US";
    private static readonly string[] SupportedDateFormats =
    [
        "en-US",
        "en-GB",
        "sv-SE",
        "de-DE",
        "ISO"
    ];

    public UserSettingsService(IJSRuntime jsRuntime, ILogger<UserSettingsService> logger)
    {
        _jsRuntime = jsRuntime;
        _logger = logger;
    }

    public async Task<string> GetCurrencyCodeAsync()
    {
        try
        {
            var storedCurrencyCode = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", CurrencyCodeKey);
            if (string.IsNullOrWhiteSpace(storedCurrencyCode))
                return DefaultCurrencyCode;

            return SupportedCurrencyCodes.Contains(storedCurrencyCode) ? storedCurrencyCode.ToUpperInvariant() : DefaultCurrencyCode;
        }
        catch (JSException ex)
        {
            _logger.LogWarning(ex, "JavaScript interop failed while reading currency code from localStorage");
            return DefaultCurrencyCode;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Currency code read from localStorage was cancelled");
            return DefaultCurrencyCode;
        }
        catch (InvalidOperationException)
        {
            return DefaultCurrencyCode;
        }
    }

    public async Task SetCurrencyCodeAsync(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code cannot be empty.", nameof(currencyCode));

        var normalizedCurrencyCode = currencyCode.ToUpperInvariant();
        if (!SupportedCurrencyCodes.Contains(normalizedCurrencyCode))
            throw new ArgumentException("Unsupported currency code.", nameof(currencyCode));

        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", CurrencyCodeKey, normalizedCurrencyCode);
    }

    public async Task<string> GetDateFormatAsync()
    {
        try
        {
            var storedDateFormat = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", DateFormatKey);
            if (string.IsNullOrWhiteSpace(storedDateFormat))
                return DefaultDateFormat;

            return FindSupportedDateFormat(storedDateFormat) ?? DefaultDateFormat;
        }
        catch (JSException ex)
        {
            _logger.LogWarning(ex, "JavaScript interop failed while reading date format from localStorage");
            return DefaultDateFormat;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Date format read from localStorage was cancelled");
            return DefaultDateFormat;
        }
        catch (InvalidOperationException)
        {
            return DefaultDateFormat;
        }
    }

    public async Task SetDateFormatAsync(string format)
    {
        if (string.IsNullOrWhiteSpace(format))
            throw new ArgumentException("Date format cannot be empty.", nameof(format));

        var normalizedDateFormat = FindSupportedDateFormat(format)
            ?? throw new ArgumentException("Unsupported date format.", nameof(format));

        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", DateFormatKey, normalizedDateFormat);
    }

    public async Task<DisplayFormatter> GetDisplayFormatterAsync()
    {
        var dateFormat = await GetDateFormatAsync();
        var currencyCode = await GetCurrencyCodeAsync();
        return new DisplayFormatter(dateFormat, currencyCode);
    }

    private static string? FindSupportedDateFormat(string format) =>
        SupportedDateFormats.FirstOrDefault(f => string.Equals(f, format, StringComparison.OrdinalIgnoreCase));
}
