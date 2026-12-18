using Bunit;
using GreaseMonkeyJournal.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace GreaseMonkeyJournal.Tests.Components;

public class NavMenuTests : BunitContext
{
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
}
