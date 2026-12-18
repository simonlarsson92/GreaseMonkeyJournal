using Bunit;
using Bunit.TestDoubles;
using GreaseMonkeyJournal.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace GreaseMonkeyJournal.Tests.Components;

public class NavMenuTests : BunitContext
{
    private readonly BunitAuthorizationContext _auth;

    public NavMenuTests()
    {
        // NavMenu renders an AuthorizeView for the signed-in user block
        _auth = AddAuthorization();
    }

    [Fact]
    public void NavMenu_HasSettingsLink_AndNoCreateVehicleLink()
    {
        var cut = Render<NavMenu>();

        var links = cut.FindAll("a");
        var settings = Assert.Single(links, a => a.GetAttribute("href") == "settings");
        Assert.Contains("Settings", settings.TextContent);
        Assert.DoesNotContain(links, a => a.GetAttribute("href") == "create-vehicle");
    }

    [Fact]
    public void NavMenu_OnSettingsPage_MarksSettingsLinkActive()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("settings");

        var cut = Render<NavMenu>();

        Assert.Contains("active", cut.Find("a[href=settings]").ClassList);
        Assert.DoesNotContain("active", cut.Find("a[href=reminders]").ClassList);
    }

    [Fact]
    public void NavMenu_WhenSignedIn_ShowsUserAndLogoutForm()
    {
        _auth.SetAuthorized("owner@example.com");

        var cut = Render<NavMenu>();

        Assert.Contains("owner@example.com", cut.Markup);
        var form = cut.Find("form[action='account/logout']");
        Assert.Equal("post", form.GetAttribute("method"));
        Assert.Contains("Log out", form.TextContent);
    }

    [Fact]
    public void NavMenu_WhenAnonymous_HasNoLogoutForm()
    {
        var cut = Render<NavMenu>();

        Assert.Empty(cut.FindAll("form[action='account/logout']"));
    }
}
