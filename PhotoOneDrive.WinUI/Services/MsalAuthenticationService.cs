using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Identity.Client;
using PhotoOneDrive.Core.Models;
using PhotoOneDrive.Core.Services;

namespace PhotoOneDrive.WinUI.Services;

public sealed class MsalAuthenticationService : IAuthenticationService
{
    private static readonly string[] Scopes =
    [
        "User.Read",
        "Files.Read",
        "offline_access"
    ];

    private readonly Func<string> _clientIdProvider;
    private readonly string _tokenCachePath;
    private readonly SemaphoreSlim _authGate = new(1, 1);

    private IPublicClientApplication? _app;
    private OneDriveAccount? _currentAccount;

    public MsalAuthenticationService(Func<string> clientIdProvider)
    {
        _clientIdProvider = clientIdProvider;
        _tokenCachePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhotoOneDrive", "auth-cache.bin");
    }

    public OneDriveAccount? CurrentAccount => _currentAccount;
    public bool IsAuthenticated => _currentAccount is not null;

    public event EventHandler<AuthenticationChangedEventArgs>? AuthenticationChanged;

    public async Task<OneDriveAccount?> AuthenticateAsync(CancellationToken cancellationToken = default)
    {
        await _authGate.WaitAsync(cancellationToken);
        try
        {
            var app = GetOrCreateClient();
            AuthenticationResult result;
            try
            {
                result = await app.AcquireTokenInteractive(Scopes).ExecuteAsync(cancellationToken);
            }
            catch (MsalException ex)
            {
                AppLogger.Error("OAuth interactive sign-in failed.", ex);
                return null;
            }

            _currentAccount = await BuildAccountFromTokenAsync(result.AccessToken, cancellationToken);
            RaiseAuthChanged();
            return _currentAccount;
        }
        finally
        {
            _authGate.Release();
        }
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        await _authGate.WaitAsync(cancellationToken);
        try
        {
            if (_app is not null)
            {
                var accounts = await _app.GetAccountsAsync();
                foreach (var account in accounts)
                {
                    await _app.RemoveAsync(account);
                }
            }

            if (File.Exists(_tokenCachePath))
            {
                File.Delete(_tokenCachePath);
            }

            _currentAccount = null;
            RaiseAuthChanged();
        }
        finally
        {
            _authGate.Release();
        }
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        await _authGate.WaitAsync(cancellationToken);
        try
        {
            var app = GetOrCreateClient();
            var accounts = await app.GetAccountsAsync();
            var account = accounts.FirstOrDefault();

            AuthenticationResult result;
            if (account is not null)
            {
                try
                {
                    result = await app.AcquireTokenSilent(Scopes, account).ExecuteAsync(cancellationToken);
                }
                catch (MsalUiRequiredException)
                {
                    result = await app.AcquireTokenInteractive(Scopes).ExecuteAsync(cancellationToken);
                }
            }
            else
            {
                result = await app.AcquireTokenInteractive(Scopes).ExecuteAsync(cancellationToken);
            }

            _currentAccount = await BuildAccountFromTokenAsync(result.AccessToken, cancellationToken);
            RaiseAuthChanged();
            return result.AccessToken;
        }
        finally
        {
            _authGate.Release();
        }
    }

    public async Task<bool> TryLoadSavedAccountAsync(CancellationToken cancellationToken = default)
    {
        await _authGate.WaitAsync(cancellationToken);
        try
        {
            var app = GetOrCreateClient();
            var accounts = await app.GetAccountsAsync();
            var account = accounts.FirstOrDefault();
            if (account is null)
            {
                return false;
            }

            AuthenticationResult result;
            try
            {
                result = await app.AcquireTokenSilent(Scopes, account).ExecuteAsync(cancellationToken);
            }
            catch (MsalUiRequiredException)
            {
                return false;
            }

            _currentAccount = await BuildAccountFromTokenAsync(result.AccessToken, cancellationToken);
            RaiseAuthChanged();
            return true;
        }
        finally
        {
            _authGate.Release();
        }
    }

    private IPublicClientApplication GetOrCreateClient()
    {
        var clientId = _clientIdProvider.Invoke().Trim();
        if (string.IsNullOrWhiteSpace(clientId) ||
            clientId.StartsWith("__SET_", StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParse(clientId, out _))
        {
            throw new InvalidOperationException("Graph client ID is not configured in the build. Supply OneDriveGraphClientId at publish/build time.");
        }

        if (_app is not null)
        {
            return _app;
        }

        var app = PublicClientApplicationBuilder
            .Create(clientId)
            .WithAuthority(AzureCloudInstance.AzurePublic, AadAuthorityAudience.PersonalMicrosoftAccount)
            .WithDefaultRedirectUri()
            .Build();

        app.UserTokenCache.SetBeforeAccess(OnBeforeAccess);
        app.UserTokenCache.SetAfterAccess(OnAfterAccess);

        _app = app;
        return app;
    }

    private async Task<OneDriveAccount> BuildAccountFromTokenAsync(string token, CancellationToken cancellationToken)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var meJson = await http.GetStringAsync("https://graph.microsoft.com/v1.0/me", cancellationToken);
        var driveJson = await http.GetStringAsync("https://graph.microsoft.com/v1.0/me/drive?$select=quota", cancellationToken);

        using var meDoc = JsonDocument.Parse(meJson);
        using var driveDoc = JsonDocument.Parse(driveJson);

        var meRoot = meDoc.RootElement;
        var quota = driveDoc.RootElement.TryGetProperty("quota", out var quotaElement) ? quotaElement : default;

        return new OneDriveAccount
        {
            Email = meRoot.TryGetProperty("userPrincipalName", out var upn) ? upn.GetString() ?? string.Empty : string.Empty,
            DisplayName = meRoot.TryGetProperty("displayName", out var name) ? name.GetString() ?? string.Empty : string.Empty,
            OneDrivePath = string.Empty,
            TotalQuota = quota.ValueKind == JsonValueKind.Object && quota.TryGetProperty("total", out var total) ? total.GetInt64() : 0,
            UsedQuota = quota.ValueKind == JsonValueKind.Object && quota.TryGetProperty("used", out var used) ? used.GetInt64() : 0,
            TenantId = meRoot.TryGetProperty("id", out var id) ? id.GetString() : null,
            LastAuthenticatedDateTime = DateTime.UtcNow,
            NeedsTokenRefresh = false
        };
    }

    private void OnBeforeAccess(TokenCacheNotificationArgs args)
    {
        if (!File.Exists(_tokenCachePath))
        {
            return;
        }

        try
        {
            var encrypted = File.ReadAllBytes(_tokenCachePath);
            var bytes = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            args.TokenCache.DeserializeMsalV3(bytes);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to restore auth token cache.", ex);
        }
    }

    private void OnAfterAccess(TokenCacheNotificationArgs args)
    {
        if (!args.HasStateChanged)
        {
            return;
        }

        try
        {
            var bytes = args.TokenCache.SerializeMsalV3();
            var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            var directory = Path.GetDirectoryName(_tokenCachePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(_tokenCachePath, encrypted);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to persist auth token cache.", ex);
        }
    }

    private void RaiseAuthChanged()
    {
        AuthenticationChanged?.Invoke(this, new AuthenticationChangedEventArgs(_currentAccount is not null, _currentAccount));
    }
}
