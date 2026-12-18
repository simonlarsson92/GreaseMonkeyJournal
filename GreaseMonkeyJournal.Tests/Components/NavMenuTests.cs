using Bunit;
using GreaseMonkeyJournal.Components.Layout;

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
}
