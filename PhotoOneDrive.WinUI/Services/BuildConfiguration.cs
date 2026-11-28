using System.Reflection;

namespace PhotoOneDrive.WinUI.Services;

public static class BuildConfiguration
{
    private const string Placeholder = "__SET_ONEDRIVE_GRAPH_CLIENT_ID__";

    public static string OneDriveGraphClientId =>
        Assembly.GetExecutingAssembly()
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => string.Equals(attribute.Key, "OneDriveGraphClientId", StringComparison.Ordinal))?
            .Value ?? string.Empty;

    public static bool IsGraphClientIdConfigured =>
        Guid.TryParse(OneDriveGraphClientId, out _) &&
        !string.Equals(OneDriveGraphClientId, Placeholder, StringComparison.OrdinalIgnoreCase);

    public static string MissingClientIdMessage =>
        "Graph client ID is missing. Rebuild with OneDriveGraphClientId (or ONEDRIVE_GRAPH_CLIENT_ID).";
}
