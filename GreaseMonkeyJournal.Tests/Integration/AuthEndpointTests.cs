using System.Net;
using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GreaseMonkeyJournal.Tests.Integration;

/// <summary>
/// Hosts the real application with the MariaDB context swapped for an in-memory database
/// </summary>
public class AuthWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<VehicleLogDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<VehicleLogDbContext>>();
            services.AddDbContext<VehicleLogDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
        });
    }

    public async Task SeedUserAsync()
    {
        using var scope = Services.CreateScope();
        var setupService = scope.ServiceProvider.GetRequiredService<IAccountSetupService>();
        var result = await setupService.CreateInitialUserAsync("owner@example.com", "Test123!");
        Assert.True(result.Succeeded);
    }

    public HttpClient CreateNonRedirectingClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
}

/// <summary>
/// Verifies that the login requirement applies to pages and endpoints, and that only the
/// account pages, health check and static assets are reachable anonymously
/// </summary>
public class AuthEndpointTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/vehicles")]
    public async Task AnonymousPageRequest_RedirectsToLogin(string url)
    {
        await using var factory = new AuthWebApplicationFactory();
        await factory.SeedUserAsync();
        var client = factory.CreateNonRedirectingClient();

        var response = await client.GetAsync(url);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/account/login", response.Headers.Location!.PathAndQuery);
    }

    [Theory]
    [InlineData("/api/attachments/1")]
    [InlineData("/api/backup")]
    [InlineData("/api/logs/export")]
    [InlineData("/api/logs/export?vehicleId=1")]
    public async Task AnonymousApiRequest_IsNotServed(string url)
    {
        await using var factory = new AuthWebApplicationFactory();
        await factory.SeedUserAsync();
        var client = factory.CreateNonRedirectingClient();

        var response = await client.GetAsync(url);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            Assert.StartsWith("/account/login", response.Headers.Location!.PathAndQuery);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task AnonymousHealthCheck_IsNotChallenged()
    {
        await using var factory = new AuthWebApplicationFactory();
        var client = factory.CreateNonRedirectingClient();

        var response = await client.GetAsync("/health");

        Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousLoginPage_ReturnsOk_WhenUserExists()
    {
        await using var factory = new AuthWebApplicationFactory();
        await factory.SeedUserAsync();
        var client = factory.CreateNonRedirectingClient();

        var response = await client.GetAsync("/account/login");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SetupPage_ReturnsOk_WhenNoUsersExist()
    {
        await using var factory = new AuthWebApplicationFactory();
        var client = factory.CreateNonRedirectingClient();

        var response = await client.GetAsync("/account/setup");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SetupPage_RedirectsToLogin_WhenUserExists()
    {
        await using var factory = new AuthWebApplicationFactory();
        await factory.SeedUserAsync();
        var client = factory.CreateNonRedirectingClient();

        var response = await client.GetAsync("/account/setup");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/account/login", response.Headers.Location!.PathAndQuery);
    }
}
