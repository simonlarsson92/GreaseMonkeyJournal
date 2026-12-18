using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GreaseMonkeyJournal.Tests.Services;

public class AccountSetupServiceTests
{
    private const string Password = "Test123!";

    private static ServiceProvider BuildServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<VehicleLogDbContext>(options =>
            options.UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString()));
        services.AddIdentityCore<IdentityUser>()
            .AddEntityFrameworkStores<VehicleLogDbContext>();
        services.AddScoped<IAccountSetupService, AccountSetupService>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task IsSetupRequiredAsync_ReturnsTrue_WhenNoUsersExist()
    {
        using var provider = BuildServiceProvider();
        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountSetupService>();

        Assert.True(await service.IsSetupRequiredAsync());
    }

    [Fact]
    public async Task IsSetupRequiredAsync_ReturnsFalse_AfterUserCreated()
    {
        using var provider = BuildServiceProvider();
        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountSetupService>();

        await service.CreateInitialUserAsync("owner@example.com", Password);

        Assert.False(await service.IsSetupRequiredAsync());
    }

    [Fact]
    public async Task CreateInitialUserAsync_Succeeds_WhenNoUsersExist()
    {
        using var provider = BuildServiceProvider();
        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountSetupService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        var result = await service.CreateInitialUserAsync("owner@example.com", Password);

        Assert.True(result.Succeeded);
        var user = await userManager.FindByEmailAsync("owner@example.com");
        Assert.NotNull(user);
        Assert.Equal("owner@example.com", user.UserName);
    }

    [Fact]
    public async Task CreateInitialUserAsync_Fails_WhenUserAlreadyExists()
    {
        using var provider = BuildServiceProvider();
        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountSetupService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        await service.CreateInitialUserAsync("owner@example.com", Password);

        var result = await service.CreateInitialUserAsync("intruder@example.com", Password);

        Assert.False(result.Succeeded);
        Assert.Equal(1, await userManager.Users.CountAsync());
        Assert.Null(await userManager.FindByEmailAsync("intruder@example.com"));
    }
}
