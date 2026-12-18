using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using GreaseMonkeyJournal.Api.Extensions;
using GreaseMonkeyJournal.Components;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Exceptions;

try
{
    Log.Information("Starting GreaseMonkeyJournal application");

    var builder = WebApplication.CreateBuilder(args);

    // Configure Serilog using builder pattern
    builder.Host.UseSerilog((context, configuration) =>
    {
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithEnvironmentName()
            .Enrich.WithExceptionDetails();

        var seqUrl = context.Configuration["Seq:ServerUrl"];
        if (!string.IsNullOrEmpty(seqUrl))
        {
            configuration.WriteTo.Seq(seqUrl, apiKey: context.Configuration["Seq:ApiKey"]);
        }
    });

    // Configure AppSettings
    builder.Services.Configure<AppSettings>(
        builder.Configuration.GetSection(AppSettings.SectionName));

    // Configure EmailSettings
    builder.Services.Configure<EmailSettings>(
        builder.Configuration.GetSection(EmailSettings.SectionName));

    // Add health checks
    builder.Services.AddHealthChecks()
        .AddDbContextCheck<VehicleLogDbContext>();

    // Add MariaDB EF Core with fixed server version to avoid auto-detect connection issues
    builder.Services.AddDbContext<VehicleLogDbContext>(options =>
        options.UseMySql(
            builder.Configuration.GetConnectionString("MariaDbConnection"),
            ServerVersion.Create(new Version(11, 0, 0), Pomelo.EntityFrameworkCore.MySql.Infrastructure.ServerType.MariaDb)
        ));

    // Single-user login with ASP.NET Core Identity, stored in the application database
    builder.Services.AddCascadingAuthenticationState();
    builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        })
        .AddIdentityCookies();
    builder.Services.AddIdentityCore<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = false)
        .AddEntityFrameworkStores<VehicleLogDbContext>()
        .AddSignInManager();
    builder.Services.ConfigureApplicationCookie(options => options.LoginPath = "/account/login");

    // Every endpoint requires a signed-in user unless it explicitly allows anonymous access
    builder.Services.AddAuthorization(options =>
        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build());

    // Persist data protection keys when a path is configured (Docker volume), so logins survive restarts
    var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
    if (!string.IsNullOrEmpty(dataProtectionKeysPath))
    {
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
            .SetApplicationName("GreaseMonkeyJournal");
    }

    // Add Blazor components
    builder.Services.AddRazorComponents()
        .AddInteractiveServerComponents();

    // Increase SignalR message size for file uploads (10 MB + overhead)
    builder.Services.AddSignalR(o => o.MaximumReceiveMessageSize = 11 * 1024 * 1024);

    // Add application services using extension method
    builder.Services.AddApplicationServices();

    // Add background service for daily reminder notifications
    builder.Services.AddHostedService<ReminderNotificationBackgroundService>();

    var app = builder.Build();

    // Add Serilog request logging
    app.UseSerilogRequestLogging(options =>
    {
        options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
            diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
        };
    });

    // Configure the HTTP request pipeline.
    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error", createScopeForErrors: true);
        // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
        app.UseHsts();
    }

    // Add health check endpoint
    app.MapHealthChecks("/health").AllowAnonymous();

    // Only use HTTPS redirection in development
    if (app.Environment.IsDevelopment())
    {
        app.UseHttpsRedirection();
    }

    app.UseAuthentication();
    app.UseAuthorization();

    app.UseAntiforgery();

    // File download endpoint for log attachments (requires a signed-in user via the fallback policy)
    app.MapGet("/api/attachments/{id:int}", async (int id, ILogAttachmentService attachmentService) =>
    {
        var download = await attachmentService.GetFileAsync(id);
        if (download == null) return Results.NotFound();
        return Results.File(download.Content, download.ContentType, download.FileName);
    });

    // Backup export: streams a zip of every table plus attachment files straight to the response (requires a signed-in user via the fallback policy)
    app.MapGet("/api/backup", async (HttpContext httpContext, IBackupService backupService) =>
    {
        var response = httpContext.Response;
        response.ContentType = "application/zip";
        response.Headers.ContentDisposition = $"attachment; filename=\"greasemonkey-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.zip\"";
        response.Headers.CacheControl = "no-store";
        await backupService.WriteBackupAsync(response.Body, httpContext.RequestAborted);
    });

    // CSV export of maintenance logs (one vehicle, or all vehicles when vehicleId is omitted; requires a signed-in user via the fallback policy)
    app.MapGet("/api/logs/export", async (int? vehicleId, ILogExportService exportService) =>
    {
        var export = await exportService.ExportAsync(vehicleId);
        if (export == null) return Results.NotFound();
        return Results.File(export.Content, export.ContentType, export.FileName);
    });

    // Sign out; a POST with an antiforgery token (bound through the form) is required
    app.MapPost("/account/logout", async (IFormCollection form, SignInManager<IdentityUser> signInManager) =>
    {
        await signInManager.SignOutAsync();
        return Results.LocalRedirect("/account/login");
    }).RequireAuthorization();

    app.MapStaticAssets().AllowAnonymous();
    app.MapRazorComponents<App>()
        .AddInteractiveServerRenderMode();

    // Run database migrations on startup with retry logic (skipped for non-relational test databases)
    using (var scope = app.Services.CreateScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<VehicleLogDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        
        if (context.Database.IsRelational())
        {
            // Retry logic for database connection
            var maxRetries = 10;
            var delay = TimeSpan.FromSeconds(5);
        
            logger.LogInformation("Starting database migration with {MaxRetries} retries", maxRetries);
        
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    await context.Database.CanConnectAsync();
                    logger.LogInformation("Database connection established successfully");
                
                    await context.Database.MigrateAsync();
                    logger.LogInformation("Database migrations applied successfully");
                    break;
                }
                catch (Exception ex) when (i < maxRetries - 1)
                {
                    logger.LogWarning(ex, "Database connection attempt {Attempt} of {MaxRetries} failed. Retrying in {DelaySeconds} seconds", 
                        i + 1, maxRetries, delay.TotalSeconds);
                    await Task.Delay(delay);
                }
                catch (Exception ex) when (i == maxRetries - 1)
                {
                    logger.LogCritical(ex, "Failed to connect to database after {MaxRetries} attempts. Application cannot start", maxRetries);
                    throw;
                }
            }
        }
        else
        {
            // Non-relational providers (the E2E tests' in-memory database) have no migrations
            await context.Database.EnsureCreatedAsync();
        }
    }

    Log.Information("Application started successfully. Environment: {Environment}", app.Environment.EnvironmentName);
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }
