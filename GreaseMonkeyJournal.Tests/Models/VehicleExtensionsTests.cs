using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Tests.Models;

public class VehicleExtensionsTests
{
    private static readonly List<Vehicle> Vehicles = new()
    {
        new() { Id = 1, Make = "Toyota", IsArchived = false },
        new() { Id = 2, Make = "Honda", IsArchived = true }
    };

    [Fact]
    public void FilterByArchived_ReturnsOnlyActiveVehicles_WhenShowArchivedIsFalse()
    {
        var result = Vehicles.FilterByArchived(showArchived: false).ToList();

        var vehicle = Assert.Single(result);
        Assert.Equal(1, vehicle.Id);
    }

    [Fact]
    public void FilterByArchived_ReturnsAllVehicles_WhenShowArchivedIsTrue()
    {
        var result = Vehicles.FilterByArchived(showArchived: true).ToList();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, v => v.IsArchived);
    }
}
