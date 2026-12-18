using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace GreaseMonkeyJournal.Tests.Services;

public class VehiclePartServiceTests
{
    private VehicleLogDbContext GetDbContext()
    {
        var options = new DbContextOptionsBuilder<VehicleLogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new VehicleLogDbContext(options);

        // Seed two vehicles; vehicle 1 gets two parts inserted out of alphabetical order
        context.Vehicles.AddRange(
            new Vehicle { Id = 1, Make = "Volvo", Model = "V70", Year = 2008, Registration = "ABC123" },
            new Vehicle { Id = 2, Make = "Husqvarna", Model = "TS 138", Year = 2019, VehicleType = VehicleType.Lawnmower }
        );

        context.VehicleParts.AddRange(
            new VehiclePart { Id = 1, VehicleId = 1, Name = "Oil filter", PartNumber = "OF-1", Supplier = "Biltema", LastPrice = 89m, QuantityPerService = 1m, Unit = "pcs" },
            new VehiclePart { Id = 2, VehicleId = 1, Name = "Air filter", PartNumber = "AF-1", Supplier = "Mekonomen", LastPrice = 149m },
            new VehiclePart { Id = 3, VehicleId = 2, Name = "Spark plug", PartNumber = "SP-1" }
        );

        context.SaveChanges();

        return context;
    }

    private static IVehiclePartService CreateService(VehicleLogDbContext context)
    {
        var mockLogger = new Mock<ILogger<VehiclePartService>>();
        return new VehiclePartService(context, mockLogger.Object);
    }

    [Fact]
    public async Task GetByVehicleIdAsync_ReturnsOnlyPartsForVehicle()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        var result = await service.GetByVehicleIdAsync(1);

        Assert.Equal(2, result.Count);
        Assert.All(result, p => Assert.Equal(1, p.VehicleId));
        Assert.DoesNotContain(result, p => p.Name == "Spark plug");
    }

    [Fact]
    public async Task GetByVehicleIdAsync_ReturnsPartsSortedByName()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        var result = await service.GetByVehicleIdAsync(1);

        Assert.Equal(new[] { "Air filter", "Oil filter" }, result.Select(p => p.Name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetByVehicleIdAsync_WithInvalidId_ThrowsArgumentException(int vehicleId)
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetByVehicleIdAsync(vehicleId));
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsCorrectPart()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal("Oil filter", result.Name);
        Assert.Equal("OF-1", result.PartNumber);
        Assert.Equal(89m, result.LastPrice);
    }

    [Fact]
    public async Task GetByIdAsync_WithMissingId_ReturnsNull()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        var result = await service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_WithInvalidId_ThrowsArgumentException()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetByIdAsync(0));
    }

    [Fact]
    public async Task AddAsync_AddsPartToDatabase()
    {
        using var context = GetDbContext();
        var service = CreateService(context);
        var newPart = new VehiclePart
        {
            VehicleId = 1,
            Name = "Engine oil",
            PartNumber = "5W30-5L",
            Supplier = "Biltema",
            LastPrice = 299m,
            QuantityPerService = 4.5m,
            Unit = "L",
            Notes = "Fully synthetic"
        };

        await service.AddAsync(newPart);

        Assert.True(newPart.Id > 0);
        var part = await context.VehicleParts.FirstOrDefaultAsync(p => p.Name == "Engine oil");
        Assert.NotNull(part);
        Assert.Equal(1, part.VehicleId);
        Assert.Equal("5W30-5L", part.PartNumber);
        Assert.Equal("Biltema", part.Supplier);
        Assert.Equal(299m, part.LastPrice);
        Assert.Equal(4.5m, part.QuantityPerService);
        Assert.Equal("L", part.Unit);
        Assert.Equal("Fully synthetic", part.Notes);
    }

    [Fact]
    public async Task UpdateAsync_CopiesAllFields()
    {
        using var context = GetDbContext();
        var service = CreateService(context);
        var update = new VehiclePart
        {
            Id = 1,
            VehicleId = 1,
            Name = "Oil filter (OEM)",
            PartNumber = "OF-2",
            Supplier = "Volvo dealer",
            LastPrice = 129.5m,
            QuantityPerService = 2m,
            Unit = "st",
            Notes = "Change every service"
        };

        await service.UpdateAsync(update);

        var updated = await context.VehicleParts.FindAsync(1);
        Assert.NotNull(updated);
        Assert.Equal("Oil filter (OEM)", updated.Name);
        Assert.Equal("OF-2", updated.PartNumber);
        Assert.Equal("Volvo dealer", updated.Supplier);
        Assert.Equal(129.5m, updated.LastPrice);
        Assert.Equal(2m, updated.QuantityPerService);
        Assert.Equal("st", updated.Unit);
        Assert.Equal("Change every service", updated.Notes);
    }

    [Fact]
    public async Task UpdateAsync_WithMissingId_DoesNotThrow()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await service.UpdateAsync(new VehiclePart { Id = 999, VehicleId = 1, Name = "Ghost" }); // should not throw

        Assert.Null(await context.VehicleParts.FindAsync(999));
    }

    [Fact]
    public async Task DeleteAsync_RemovesPartFromDatabase()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        Assert.NotNull(await context.VehicleParts.FindAsync(1));

        await service.DeleteAsync(1);

        Assert.Null(await context.VehicleParts.FindAsync(1));
    }

    [Fact]
    public async Task DeleteAsync_WithMissingId_DoesNotThrow()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await service.DeleteAsync(999); // should not throw

        Assert.Equal(3, await context.VehicleParts.CountAsync());
    }

    [Fact]
    public async Task DeleteAsync_WithInvalidId_ThrowsArgumentException()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.DeleteAsync(0));
    }

    [Fact]
    public async Task AddAsync_WithNullPart_ThrowsArgumentNullException()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentNullException>(() => service.AddAsync(null!));
    }

    [Fact]
    public async Task UpdateAsync_WithNullPart_ThrowsArgumentNullException()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentNullException>(() => service.UpdateAsync(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddAsync_WithEmptyName_ThrowsAndSavesNothing(string name)
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.AddAsync(new VehiclePart { VehicleId = 1, Name = name }));

        Assert.Equal(3, await context.VehicleParts.CountAsync());
    }

    [Fact]
    public async Task AddAsync_WithNegativePrice_ThrowsAndSavesNothing()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.AddAsync(new VehiclePart { VehicleId = 1, Name = "Wiper", LastPrice = -1m }));

        Assert.Equal(3, await context.VehicleParts.CountAsync());
    }

    [Fact]
    public async Task AddAsync_WithNegativeQuantity_ThrowsAndSavesNothing()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.AddAsync(new VehiclePart { VehicleId = 1, Name = "Wiper", QuantityPerService = -0.5m }));

        Assert.Equal(3, await context.VehicleParts.CountAsync());
    }

    [Fact]
    public async Task UpdateAsync_WithEmptyName_ThrowsAndLeavesPartUnchanged()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new VehiclePart { Id = 1, VehicleId = 1, Name = " " }));

        context.ChangeTracker.Clear();
        var part = await context.VehicleParts.FindAsync(1);
        Assert.Equal("Oil filter", part!.Name);
    }

    [Fact]
    public async Task UpdateAsync_WithNegativePriceOrQuantity_ThrowsAndLeavesPartUnchanged()
    {
        using var context = GetDbContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new VehiclePart { Id = 1, VehicleId = 1, Name = "Oil filter", LastPrice = -10m }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new VehiclePart { Id = 1, VehicleId = 1, Name = "Oil filter", QuantityPerService = -1m }));

        context.ChangeTracker.Clear();
        var part = await context.VehicleParts.FindAsync(1);
        Assert.Equal(89m, part!.LastPrice);
        Assert.Equal(1m, part.QuantityPerService);
    }
}
