using System.Text.Json;
using PhotoOneDrive.Core.Models;
using PhotoOneDrive.Core.Services;
using PhotoOneDrive.Data;

namespace PhotoOneDrive.WinUI.Services;

public sealed class SqliteMetadataCacheService : IMetadataCacheService
{
    private readonly IAlbumDatabase _database;
    private readonly Func<TimeSpan> _maxAgeProvider;

    public SqliteMetadataCacheService(IAlbumDatabase database, Func<TimeSpan> maxAgeProvider)
    {
        _database = database;
        _maxAgeProvider = maxAgeProvider;
    }

    public async Task<PhotoMetadata?> GetAsync(string oneDriveId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(oneDriveId))
        {
            return null;
        }

        var cached = await _database.GetCachedPhotoAsync(oneDriveId);
        if (cached is null ||
            !string.Equals(cached.MetadataState, "loaded", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(cached.MetadataJson))
        {
            return null;
        }

        if (cached.MetadataLastSyncUtc.HasValue && DateTime.UtcNow - cached.MetadataLastSyncUtc.Value > _maxAgeProvider.Invoke())
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PhotoMetadata>(cached.MetadataJson);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to deserialize cached metadata.", ex);
            return null;
        }
    }

    public async Task SetAsync(string oneDriveId, PhotoMetadata metadata, CancellationToken cancellationToken = default)
    {
        var cached = await _database.GetCachedPhotoAsync(oneDriveId);
        if (cached is null)
        {
            return;
        }

        cached.MetadataState = "loaded";
        cached.MetadataLastSyncUtc = metadata.GraphMetadataLastRefreshedUtc ?? DateTime.UtcNow;
        cached.MetadataCTag = metadata.CTag;
        cached.MetadataJson = JsonSerializer.Serialize(metadata);
        cached.CacheTimestamp = DateTime.UtcNow;
        await _database.UpsertCachedPhotoAsync(cached);
    }

    public async Task InvalidateAsync(string oneDriveId, CancellationToken cancellationToken = default)
    {
        var cached = await _database.GetCachedPhotoAsync(oneDriveId);
        if (cached is null)
        {
            return;
        }

        cached.MetadataState = "pending";
        cached.MetadataLastSyncUtc = null;
        cached.MetadataCTag = null;
        cached.MetadataJson = null;
        cached.CacheTimestamp = DateTime.UtcNow;
        await _database.UpsertCachedPhotoAsync(cached);
    }

    public async Task<int> InvalidateStaleAsync(TimeSpan maxAge, CancellationToken cancellationToken = default)
    {
        var all = await _database.GetAllCachedPhotosAsync();
        var invalidated = 0;
        foreach (var cached in all)
        {
            if (!cached.MetadataLastSyncUtc.HasValue ||
                DateTime.UtcNow - cached.MetadataLastSyncUtc.Value <= maxAge)
            {
                continue;
            }

            cached.MetadataState = "pending";
            cached.MetadataLastSyncUtc = null;
            cached.MetadataCTag = null;
            cached.MetadataJson = null;
            cached.CacheTimestamp = DateTime.UtcNow;
            await _database.UpsertCachedPhotoAsync(cached);
            invalidated++;
        }

        return invalidated;
    }
}
