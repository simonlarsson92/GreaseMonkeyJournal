using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace GreaseMonkeyJournal.E2ETests.Infrastructure;

/// <summary>
/// Playwright helpers for Blazor Server pages.
/// </summary>
public static class BlazorPageExtensions
{
    private static readonly TimeSpan CircuitTimeout = TimeSpan.FromSeconds(30);
    private static readonly byte[] RenderBatchTarget = Encoding.UTF8.GetBytes("JS.RenderBatch");

    /// <summary>
    /// Navigates to a path relative to the app's base URL and waits until the Blazor
    /// circuit is interactive: the server has sent its first render batch over the
    /// <c>_blazor</c> WebSocket, which is when event handlers get attached.
    /// </summary>
    public static async Task GotoBlazorAsync(this IPage page, string relativePath)
    {
        var interactive = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnFrameReceived(object? sender, IWebSocketFrame frame)
        {
            if ((frame.Binary is { } binary && binary.AsSpan().IndexOf(RenderBatchTarget) >= 0)
                || frame.Text?.Contains("JS.RenderBatch") == true)
                interactive.TrySetResult();
        }

        void OnWebSocket(object? sender, IWebSocket webSocket)
        {
            if (webSocket.Url.Contains("/_blazor"))
                webSocket.FrameReceived += OnFrameReceived;
        }

        page.WebSocket += OnWebSocket;
        try
        {
            await page.GotoAsync(relativePath);
            await interactive.Task.WaitAsync(CircuitTimeout);
        }
        finally
        {
            page.WebSocket -= OnWebSocket;
        }
    }

    /// <summary>
    /// Signs in on the (static SSR) login page and waits until it redirects to the home page.
    /// </summary>
    public static async Task SignInAsync(this IPage page, string email, string password)
    {
        await page.GotoAsync("/account/login");
        await page.Locator("#email").FillAsync(email);
        await page.Locator("#password").FillAsync(password);
        await page.Locator("main form button[type=submit]").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/$"));
    }

    /// <summary>
    /// Sets a form field's value so Blazor's <c>@bind</c> (onchange) picks it up.
    /// Selects pick the option with the given value; other inputs are filled and
    /// then get a change event.
    /// </summary>
    public static async Task FillFieldAsync(this IPage page, string selector, string value)
    {
        var field = page.Locator(selector);
        var tagName = await field.EvaluateAsync<string>("el => el.tagName");

        if (tagName.Equals("SELECT", StringComparison.OrdinalIgnoreCase))
        {
            await field.SelectOptionAsync(value);
        }
        else
        {
            await field.FillAsync(value);
            await field.DispatchEventAsync("change");
        }
    }

    /// <summary>
    /// Clicks a submit button and waits until the expected element is visible.
    /// </summary>
    public static async Task SubmitAndWaitForAsync(this IPage page, string submitSelector, ILocator expected)
    {
        await page.Locator(submitSelector).ClickAsync();
        await Expect(expected).ToBeVisibleAsync();
    }

    /// <summary>
    /// Clicks a submit button and waits until the expected text is visible on the page.
    /// </summary>
    public static Task SubmitAndWaitForTextAsync(this IPage page, string submitSelector, string expectedText) =>
        page.SubmitAndWaitForAsync(submitSelector, page.GetByText(expectedText));
}
