using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for handling OneDrive OAuth authentication and token management.
/// </summary>
public interface IAuthenticationService
{
    /// <summary>
    /// Gets the currently authenticated account, or null if not logged in.
    /// </summary>
    OneDriveAccount? CurrentAccount { get; }

    /// <summary>
    /// Whether a user is currently authenticated.
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Event raised when authentication status changes.
    /// </summary>
    event EventHandler<AuthenticationChangedEventArgs>? AuthenticationChanged;

    /// <summary>
    /// Authenticates user with OneDrive using OAuth 2.0 flow.
    /// </summary>
    Task<OneDriveAccount?> AuthenticateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Logs out the current user and clears cached tokens.
    /// </summary>
    Task LogoutAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a valid access token, refreshing if necessary.
    /// </summary>
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads account information from stored credentials if available.
    /// </summary>
    Task<bool> TryLoadSavedAccountAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Event arguments for authentication changes.
/// </summary>
public class AuthenticationChangedEventArgs : EventArgs
{
    public AuthenticationChangedEventArgs(bool isAuthenticated, OneDriveAccount? account)
    {
        IsAuthenticated = isAuthenticated;
        Account = account;
    }

    public bool IsAuthenticated { get; }
    public OneDriveAccount? Account { get; }
}
