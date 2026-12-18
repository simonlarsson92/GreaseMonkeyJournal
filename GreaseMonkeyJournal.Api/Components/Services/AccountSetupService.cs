using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreaseMonkeyJournal.Api.Components.Services;

/// <summary>
/// Concrete implementation of <see cref="IAccountSetupService"/> backed by ASP.NET Core Identity.
/// </summary>
public class AccountSetupService : IAccountSetupService
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly ILogger<AccountSetupService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountSetupService"/> class.
    /// </summary>
    /// <param name="userManager">The Identity user manager.</param>
    /// <param name="logger">The logger used for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">Thrown when any dependency is null.</exception>
    public AccountSetupService(UserManager<IdentityUser> userManager, ILogger<AccountSetupService> logger)
    {
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<bool> IsSetupRequiredAsync()
    {
        return !await _userManager.Users.AnyAsync();
    }

    /// <inheritdoc />
    public async Task<IdentityResult> CreateInitialUserAsync(string email, string password)
    {
        if (!await IsSetupRequiredAsync())
        {
            _logger.LogWarning("Rejected initial account creation because an account already exists");
            return IdentityResult.Failed(new IdentityError
            {
                Code = "SetupAlreadyCompleted",
                Description = "An account already exists."
            });
        }

        var user = new IdentityUser { UserName = email, Email = email };
        var result = await _userManager.CreateAsync(user, password);

        if (result.Succeeded)
        {
            _logger.LogInformation("Created initial account {Email}", email);
        }

        return result;
    }
}
