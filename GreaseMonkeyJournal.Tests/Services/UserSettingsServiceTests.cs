using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;
using Moq;

namespace GreaseMonkeyJournal.Tests.Services;

public class UserSettingsServiceTests
{
    private readonly Mock<IJSRuntime> _jsRuntime = new();
    private readonly UserSettingsService _service;

    public UserSettingsServiceTests()
    {
        _service = new UserSettingsService(_jsRuntime.Object, new Mock<ILogger<UserSettingsService>>().Object);
    }

    private void SetupStored(string key, string? value)
    {
        _jsRuntime
            .Setup(js => js.InvokeAsync<string?>("localStorage.getItem", It.Is<object?[]?>(a => a != null && (string?)a[0] == key)))
            .ReturnsAsync(value);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("en-GB")]
    [InlineData("sv-SE")]
    [InlineData("de-DE")]
    [InlineData("ISO")]
    public async Task GetDateFormatAsync_ReturnsStoredCode(string stored)
    {
        SetupStored("dateFormat", stored);

        var result = await _service.GetDateFormatAsync();

        Assert.Equal(stored, result);
    }

    [Theory]
    [InlineData("iso", "ISO")]
    [InlineData("SV-se", "sv-SE")]
    [InlineData("EN-GB", "en-GB")]
    public async Task GetDateFormatAsync_NormalizesCasing(string stored, string expected)
    {
        SetupStored("dateFormat", stored);

        var result = await _service.GetDateFormatAsync();

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("fr-FR")]
    public async Task GetDateFormatAsync_FallsBackToDefault_ForMissingOrUnknownValue(string? stored)
    {
        SetupStored("dateFormat", stored);

        var result = await _service.GetDateFormatAsync();

        Assert.Equal("en-US", result);
    }

    [Fact]
    public async Task GetDateFormatAsync_FallsBackToDefault_WhenJSExceptionThrown()
    {
        _jsRuntime
            .Setup(js => js.InvokeAsync<string?>("localStorage.getItem", It.IsAny<object?[]?>()))
            .ThrowsAsync(new JSException("localStorage unavailable"));

        var result = await _service.GetDateFormatAsync();

        Assert.Equal("en-US", result);
    }

    [Fact]
    public async Task GetDateFormatAsync_FallsBackToDefault_WhenInvalidOperationExceptionThrown()
    {
        _jsRuntime
            .Setup(js => js.InvokeAsync<string?>("localStorage.getItem", It.IsAny<object?[]?>()))
            .ThrowsAsync(new InvalidOperationException("JS interop not available during prerender"));

        var result = await _service.GetDateFormatAsync();

        Assert.Equal("en-US", result);
    }

    [Theory]
    [InlineData("ISO", "ISO")]
    [InlineData("iso", "ISO")]
    [InlineData("de-de", "de-DE")]
    public async Task SetDateFormatAsync_WritesCanonicalCode(string input, string expected)
    {
        await _service.SetDateFormatAsync(input);

        _jsRuntime.Verify(js => js.InvokeAsync<IJSVoidResult>(
            "localStorage.setItem",
            It.Is<object?[]?>(a => a != null && a.Length == 2 && (string?)a[0] == "dateFormat" && (string?)a[1] == expected)),
            Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("fr-FR")]
    public async Task SetDateFormatAsync_ThrowsForEmptyOrUnsupportedValue(string input)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SetDateFormatAsync(input));

        _jsRuntime.Verify(js => js.InvokeAsync<IJSVoidResult>(It.IsAny<string>(), It.IsAny<object?[]?>()), Times.Never);
    }

    [Fact]
    public async Task GetDisplayFormatterAsync_CombinesBothStoredValues()
    {
        SetupStored("dateFormat", "ISO");
        SetupStored("currencyCode", "SEK");
        var date = new DateTime(2025, 12, 31, 14, 5, 0);

        var formatter = await _service.GetDisplayFormatterAsync();
        var expected = new DisplayFormatter("ISO", "SEK");

        Assert.Equal("2025-12-31", formatter.ShortDate(date));
        Assert.Equal(expected.DateAndTime(date), formatter.DateAndTime(date));
        Assert.Equal(expected.Currency(1234.56m), formatter.Currency(1234.56m));
        Assert.NotEqual(new DisplayFormatter("ISO", "USD").Currency(1234.56m), formatter.Currency(1234.56m));
    }
}
