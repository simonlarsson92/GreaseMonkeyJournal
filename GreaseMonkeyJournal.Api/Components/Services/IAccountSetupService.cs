using Microsoft.AspNetCore.Identity;

namespace GreaseMonkeyJournal.Api.Components.Services;

/// <summary>
/// Provides first-run setup of the single application account.
/// </summary>
/// <remarks>
/// The application has exactly one login. Until it exists, the setup page creates it;
/// once it exists, no further accounts can be created.
/// </remarks>
public interface IAccountSetupService
{
    /// <summary>
    /// Determines whether first-run setup is still required.
    /// </summary>
    /// <returns>True when no user account exists; otherwise false.</returns>
    Task<bool> IsSetupRequiredAsync();

    /// <summary>
    /// Creates the initial user account, using the email address as the user name.
    /// </summary>
    /// <param name="email">The email address of the account.</param>
    /// <param name="password">The account password.</param>
    /// <returns>
    /// The <see cref="IdentityResult"/> of the creation; a failed result without creating anything
    /// when a user account already exists.
    /// </returns>
    Task<IdentityResult> CreateInitialUserAsync(string email, string password);
}
