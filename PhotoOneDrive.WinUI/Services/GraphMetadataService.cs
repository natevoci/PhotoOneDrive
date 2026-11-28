using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using PhotoOneDrive.Core.Models;
using PhotoOneDrive.Core.Services;

namespace PhotoOneDrive.WinUI.Services;

public sealed class GraphMetadataService : IGraphMetadataService
{
    private readonly IAuthenticationService _authenticationService;
    private readonly Func<string> _oneDriveRootPathProvider;

    public GraphMetadataService(IAuthenticationService authenticationService, Func<string> oneDriveRootPathProvider)
    {
        _authenticationService = authenticationService;
        _oneDriveRootPathProvider = oneDriveRootPathProvider;
    }

    public async Task<PhotoMetadata?> GetPhotoMetadataAsync(string oneDriveId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(oneDriveId))
        {
            return null;
        }

        var token = await _authenticationService.GetAccessTokenAsync(cancellationToken);
        var url = $"https://graph.microsoft.com/v1.0/me/drive/items/{Uri.EscapeDataString(oneDriveId)}?$select=id,name,createdDateTime,lastModifiedDateTime,size,image,photo,file,parentReference,cTag";
        var json = await SendGraphGetAsync(url, token, cancellationToken);
        return json is null ? null : ParsePhotoMetadata(json.RootElement);
    }

    public async Task<GraphLookupResult?> GetPhotoMetadataByPathAsync(string localPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
        {
            return null;
        }

        var oneDriveRoot = _oneDriveRootPathProvider.Invoke();
        if (string.IsNullOrWhiteSpace(oneDriveRoot))
        {
            return null;
        }

        var fullRoot = Path.GetFullPath(oneDriveRoot).TrimEnd('\\');
        var fullPath = Path.GetFullPath(localPath);
        if (!fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var relative = fullPath[fullRoot.Length..].TrimStart('\\');
        var graphPath = string.Join("/", relative.Split('\\').Select(Uri.EscapeDataString));
        var token = await _authenticationService.GetAccessTokenAsync(cancellationToken);
        var url = $"https://graph.microsoft.com/v1.0/me/drive/root:/{graphPath}?$select=id,name,createdDateTime,lastModifiedDateTime,size,image,photo,file,parentReference,shared,cTag";
        var json = await SendGraphGetAsync(url, token, cancellationToken);
        if (json is null)
        {
            return null;
        }

        var root = json.RootElement;
        var metadata = ParsePhotoMetadata(root);
        var oneDriveId = root.TryGetProperty("id", out var id) ? id.GetString() : null;
        var isShared = root.TryGetProperty("shared", out _);

        return string.IsNullOrWhiteSpace(oneDriveId)
            ? null
            : new GraphLookupResult(oneDriveId, isShared, metadata);
    }

    public async Task<Dictionary<string, PhotoMetadata>> GetPhotoMetadataBatchAsync(List<string> oneDriveIds, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, PhotoMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in oneDriveIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var metadata = await GetPhotoMetadataAsync(id, cancellationToken);
            if (metadata is not null)
            {
                result[id] = metadata;
            }
        }

        return result;
    }

    public Task<List<Photo>> GetPhotosByTagsAsync(List<string> tags, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<Photo>());
    }

    public Task<List<Photo>> GetPhotosByPeopleAsync(List<string> personNames, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<Photo>());
    }

    public Task<List<Photo>> SearchPhotosAsync(string searchText, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<Photo>());
    }

    public Task<List<Photo>> GetPhotosByLocationAsync(double latitude, double longitude, double radiusKm, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<Photo>());
    }

    private static async Task<JsonDocument?> SendGraphGetAsync(string url, string token, CancellationToken cancellationToken)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            AppLogger.Warn($"Graph request failed: {(int)response.StatusCode} {response.ReasonPhrase} for {url}");
            return null;
        }

        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonDocument.Parse(payload);
    }

    private static PhotoMetadata ParsePhotoMetadata(JsonElement root)
    {
        var metadata = new PhotoMetadata
        {
            IsGraphMetadataLoaded = true,
            GraphMetadataLastRefreshedUtc = DateTime.UtcNow,
            GraphMetadataSource = "graph",
            CTag = root.TryGetProperty("cTag", out var cTag) ? cTag.GetString() : null
        };

        if (root.TryGetProperty("image", out var image))
        {
            metadata.Image = new ImageProperties
            {
                Width = image.TryGetProperty("width", out var width) ? width.GetInt32() : 0,
                Height = image.TryGetProperty("height", out var height) ? height.GetInt32() : 0
            };
        }

        if (root.TryGetProperty("photo", out var photo))
        {
            metadata.Photo = new PhotoProperties
            {
                CameraMake = photo.TryGetProperty("cameraMake", out var cameraMake) ? cameraMake.GetString() : null,
                CameraModel = photo.TryGetProperty("cameraModel", out var cameraModel) ? cameraModel.GetString() : null,
                FocalLength = photo.TryGetProperty("focalLength", out var focalLength) ? focalLength.GetDouble() : 0,
                FNumber = photo.TryGetProperty("fNumber", out var fNumber) ? fNumber.GetDouble() : 0,
                IsoSpeed = photo.TryGetProperty("iso", out var iso) ? iso.GetInt32() : 0,
                TakenDateTime = photo.TryGetProperty("takenDateTime", out var takenDateTime) && DateTime.TryParse(takenDateTime.GetString(), out var parsed)
                    ? parsed
                    : null
            };
        }

        return metadata;
    }
}

public sealed record GraphLookupResult(string OneDriveId, bool IsShared, PhotoMetadata Metadata);
