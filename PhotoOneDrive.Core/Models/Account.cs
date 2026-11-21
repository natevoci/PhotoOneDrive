namespace PhotoOneDrive.Core.Models;

/// <summary>
/// Represents the currently authenticated OneDrive account.
/// </summary>
public class OneDriveAccount
{
    /// <summary>
    /// User principal name (email).
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Display name of the user.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// OneDrive root folder path on this PC.
    /// </summary>
    public string OneDrivePath { get; set; } = string.Empty;

    /// <summary>
    /// Total storage quota in bytes.
    /// </summary>
    public long TotalQuota { get; set; }

    /// <summary>
    /// Used storage in bytes.
    /// </summary>
    public long UsedQuota { get; set; }

    /// <summary>
    /// User's Office 365 tenant ID.
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>
    /// When the account was last authenticated.
    /// </summary>
    public DateTime LastAuthenticatedDateTime { get; set; }

    /// <summary>
    /// Whether the access token needs to be refreshed.
    /// </summary>
    public bool NeedsTokenRefresh { get; set; }
}
