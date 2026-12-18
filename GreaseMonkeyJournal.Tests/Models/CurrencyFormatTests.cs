using System.Globalization;
using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class CurrencyFormatTests
{
    [Theory]
    [InlineData("USD", "en-US")]
    [InlineData("usd", "en-US")]
    [InlineData("EUR", "de-DE")]
    [InlineData("GBP", "en-GB")]
    [InlineData("SEK", "sv-SE")]
    public void Format_UsesCultureMappedToCurrencyCode(string currencyCode, string cultureName)
    {
        Assert.Equal(
            1234.5m.ToString("C", CultureInfo.GetCultureInfo(cultureName)),
            CurrencyFormat.Format(1234.5m, currencyCode));
    }

    [Fact]
    public void Format_FormatsUsdAndSek()
    {
        Assert.Equal("$1,234.50", CurrencyFormat.Format(1234.5m, "USD"));
        Assert.Contains("kr", CurrencyFormat.Format(1234.5m, "SEK"));
    }

    [Fact]
    public void Format_FallsBackToEnUs_ForUnknownCode()
    {
        Assert.Equal("$12.00", CurrencyFormat.Format(12m, "XYZ"));
    }
}
