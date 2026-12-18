using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace GreaseMonkeyJournal.E2ETests.Infrastructure;

/// <summary>
/// Runs the real app on Kestrel at a free loopback port, backed by an EF Core
/// in-memory database that is unique to this fixture instance (one per test class).
/// Does nothing unless E2E tests are enabled.
/// </summary>
public sealed class AppHostFixture : IAsyncLifetime
{
    private E2EWebApplicationFactory? _factory;

    /// <summary>The account every test signs in with (created when the host starts).</summary>
    public const string UserEmail = "e2e@example.com";
    public const string UserPassword = "Test123!";

    public string BaseUrl { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        if (!E2EFactAttribute.IsEnabled)
            return;

        _factory = new E2EWebApplicationFactory($"gmj-e2e-{Guid.NewGuid()}");
        _factory.UseKestrel(0);
        _factory.StartServer();

        var addresses = _factory.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>();
        BaseUrl = addresses.Addresses.First();

        // Every page requires login: create the single account so tests can sign in
        await SeedAsync<IAccountSetupService>(async s =>
        {
            var result = await s.CreateInitialUserAsync(UserEmail, UserPassword);
            if (!result.Succeeded)
                throw new InvalidOperationException("Could not create the E2E account.");
        });
    }

    /// <summary>
    /// Seeds data through one of the app's service interfaces, e.g.
    /// <c>await App.SeedAsync&lt;IVehicleService&gt;(s =&gt; s.AddAsync(vehicle));</c>
    /// </summary>
    public async Task SeedAsync<TService>(Func<TService, Task> seed) where TService : notnull
    {
        if (_factory is null)
            throw new InvalidOperationException("The app host is not running. Set RUN_E2E_TESTS=1.");

        using var scope = _factory.Services.CreateScope();
        await seed(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
    }

    private sealed class E2EWebApplicationFactory(string databaseName) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                // Swap the MariaDB registration for an in-memory database
                services.RemoveAll<DbContextOptions<VehicleLogDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<VehicleLogDbContext>>();
                services.AddDbContext<VehicleLogDbContext>(options => options.UseInMemoryDatabase(databaseName));

                // No reminder e-mails from the test host
                var reminderService = services.Where(d =>
                    d.ServiceType == typeof(IHostedService) &&
                    d.ImplementationType == typeof(ReminderNotificationBackgroundService)).ToList();
                foreach (var descriptor in reminderService)
                    services.Remove(descriptor);
            });
        }
    }
}
