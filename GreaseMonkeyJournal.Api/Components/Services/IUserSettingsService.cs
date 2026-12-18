namespace GreaseMonkeyJournal.Api.Components.Services;

public interface IUserSettingsService
{
    Task<string> GetCurrencyCodeAsync();
    Task SetCurrencyCodeAsync(string currencyCode);
    Task<string> GetDateFormatAsync();
    Task SetDateFormatAsync(string format);
    Task<DisplayFormatter> GetDisplayFormatterAsync();
}
