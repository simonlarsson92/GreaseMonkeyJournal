using Bunit;
using GreaseMonkeyJournal.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace GreaseMonkeyJournal.Tests.Components;

public class NavMenuTests : BunitContext
{
    [Fact]
    public void NavMenu_HasNoSettingsLink_AndNoCreateVehicleLink()
    {
        var cut = Render<NavMenu>();

        var links = cut.FindAll("a");
        Assert.DoesNotContain(links, a => a.GetAttribute("href") is "settings" or "/settings");
        Assert.DoesNotContain(links, a => a.GetAttribute("href") == "create-vehicle");
    }

    [Fact]
    public void NavMenu_OnRemindersPage_MarksRemindersLinkActive()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("reminders");

        var cut = Render<NavMenu>();

        Assert.Contains("active", cut.Find("a[href=reminders]").ClassList);
        Assert.DoesNotContain("active", cut.Find("a[href=vehicles]").ClassList);
    }
}
