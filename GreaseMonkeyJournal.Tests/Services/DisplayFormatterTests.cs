using System.Globalization;
using GreaseMonkeyJournal.Api.Components.Services;

namespace GreaseMonkeyJournal.Tests.Services;

public class DisplayFormatterTests
{
    private static readonly DateTime Today = new(2025, 6, 15);
    private static readonly DateTime SampleDate = new(2025, 12, 31, 14, 5, 0);

    [Fact]
    public void ShortDate_EnUs_UsesMonthDayYear()
    {
        Assert.Equal("12/31/2025", new DisplayFormatter("en-US", "USD").ShortDate(SampleDate));
    }

    [Fact]
    public void ShortDate_Iso_UsesYearMonthDay()
    {
        Assert.Equal("2025-12-31", new DisplayFormatter("ISO", "USD").ShortDate(SampleDate));
    }

    [Theory]
    [InlineData("en-GB")]
    [InlineData("sv-SE")]
    [InlineData("de-DE")]
    public void ShortDate_Culture_UsesCultureShortDatePattern(string code)
    {
        var expected = SampleDate.ToString("d", CultureInfo.GetCultureInfo(code));

        Assert.Equal(expected, new DisplayFormatter(code, "USD").ShortDate(SampleDate));
    }

    [Theory]
    [InlineData("en-US", "MMM dd", "MMM dd, yyyy")]
    [InlineData("en-GB", "dd MMM", "dd MMM yyyy")]
    [InlineData("sv-SE", "d MMM", "d MMM yyyy")]
    [InlineData("de-DE", "dd. MMM", "dd. MMM yyyy")]
    [InlineData("ISO", "MM-dd", "yyyy-MM-dd")]
    public void CompactDate_UsesCurrentYearAndOtherYearPatterns(string code, string currentYearPattern, string otherYearPattern)
    {
        var culture = code == "ISO" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(code);
        var formatter = new DisplayFormatter(code, "USD", Today);
        var thisYear = new DateTime(2025, 3, 5);
        var otherYear = new DateTime(2024, 3, 5);

        Assert.Equal(thisYear.ToString(currentYearPattern, culture), formatter.CompactDate(thisYear));
        Assert.Equal(otherYear.ToString(otherYearPattern, culture), formatter.CompactDate(otherYear));
    }

    [Fact]
    public void CompactDate_EnUs_HardCoded()
    {
        var formatter = new DisplayFormatter("en-US", "USD", Today);

        Assert.Equal("Mar 05", formatter.CompactDate(new DateTime(2025, 3, 5)));
        Assert.Equal("Mar 05, 2024", formatter.CompactDate(new DateTime(2024, 3, 5)));
    }

    [Fact]
    public void CompactDate_Iso_HardCoded()
    {
        var formatter = new DisplayFormatter("ISO", "USD", Today);

        Assert.Equal("03-05", formatter.CompactDate(new DateTime(2025, 3, 5)));
        Assert.Equal("2024-03-05", formatter.CompactDate(new DateTime(2024, 3, 5)));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ISO")]
    [InlineData("de-DE")]
    public void DateMethods_ReturnNA_ForNull(string code)
    {
        var formatter = new DisplayFormatter(code, "USD", Today);

        Assert.Equal("N/A", formatter.ShortDate(null));
        Assert.Equal("N/A", formatter.CompactDate(null));
    }

    [Fact]
    public void DateAndTime_EnUs_UsesGeneralShortPattern()
    {
        // Compared against the culture rather than a literal: ICU may put a narrow no-break space before "PM".
        var expected = SampleDate.ToString("g", CultureInfo.GetCultureInfo("en-US"));

        Assert.StartsWith("12/31/2025 2:05", expected);
        Assert.Equal(expected, new DisplayFormatter("en-US", "USD").DateAndTime(SampleDate));
    }

    [Fact]
    public void DateAndTime_Iso_UsesYearMonthDayAnd24HourTime()
    {
        Assert.Equal("2025-12-31 14:05", new DisplayFormatter("ISO", "USD").DateAndTime(SampleDate));
    }

    [Fact]
    public void Number_EnUs_UsesCommaGrouping()
    {
        Assert.Equal("1,234,567", new DisplayFormatter("en-US", "USD").Number(1234567m));
    }

    [Fact]
    public void Number_SvSe_UsesSwedishGrouping()
    {
        var expected = 1234567m.ToString("N0", CultureInfo.GetCultureInfo("sv-SE"));

        Assert.Equal(expected, new DisplayFormatter("sv-SE", "USD").Number(1234567m));
    }

    [Theory]
    [InlineData("USD", "en-US")]
    [InlineData("EUR", "de-DE")]
    [InlineData("GBP", "en-GB")]
    [InlineData("SEK", "sv-SE")]
    public void Currency_UsesCurrencyCulture_RegardlessOfDateFormat(string currencyCode, string cultureName)
    {
        var amount = 1234.56m;
        var expected = amount.ToString("C", CultureInfo.GetCultureInfo(cultureName));

        Assert.Equal(expected, new DisplayFormatter("en-US", currencyCode).Currency(amount));
        Assert.Equal(expected, new DisplayFormatter("de-DE", currencyCode).Currency(amount));
    }

    [Fact]
    public void UnknownCodes_FallBackToEnUsAndUsd()
    {
        var unknown = new DisplayFormatter("xx-XX", "XYZ", Today);
        var fallback = new DisplayFormatter("en-US", "USD", Today);

        Assert.Equal(fallback.ShortDate(SampleDate), unknown.ShortDate(SampleDate));
        Assert.Equal(fallback.CompactDate(SampleDate), unknown.CompactDate(SampleDate));
        Assert.Equal(fallback.DateAndTime(SampleDate), unknown.DateAndTime(SampleDate));
        Assert.Equal(fallback.Number(1234567m), unknown.Number(1234567m));
        Assert.Equal("$1,234.56", unknown.Currency(1234.56m));
    }
}
