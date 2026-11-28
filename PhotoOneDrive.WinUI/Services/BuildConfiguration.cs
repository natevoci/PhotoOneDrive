using System.Reflection;

namespace PhotoOneDrive.WinUI.Services;

public static class BuildConfiguration
{
    public static string OneDriveGraphClientId =>
        Assembly.GetExecutingAssembly()
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => string.Equals(attribute.Key, "OneDriveGraphClientId", StringComparison.Ordinal))?
            .Value ?? string.Empty;
}
