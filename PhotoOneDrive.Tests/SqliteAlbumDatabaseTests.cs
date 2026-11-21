using PhotoOneDrive.Core.Models;
using PhotoOneDrive.Data;

namespace PhotoOneDrive.Tests;

public sealed class SqliteAlbumDatabaseTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly string _databasePath;

    public SqliteAlbumDatabaseTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "PhotoOneDriveTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _databasePath = Path.Combine(_tempDirectory, "albums.db");
    }

    [Fact]
    public async Task InitializeAsync_CreatesDatabaseWithSchemaVersion()
    {
        var db = new SqliteAlbumDatabase(_databasePath);
        try
        {
            await db.InitializeAsync();
            var version = await db.GetSchemaVersionAsync();
            Assert.Equal(AlbumDatabaseSchema.SchemaVersion, version);
        }
        finally
        {
            await db.CloseAsync();
        }
    }

    [Fact]
    public async Task AlbumCrud_PersistsAlbumLifecycle()
    {
        var db = new SqliteAlbumDatabase(_databasePath);
        try
        {
            await db.InitializeAsync();
            var album = new Album
            {
                Name = "Test Album",
                CreatedBy = "test@example.com",
                LastModifiedBy = "test@example.com"
            };

            await db.InsertAlbumAsync(album);
            var inserted = await db.GetAlbumAsync(album.Id);
            Assert.NotNull(inserted);
            Assert.Equal("Test Album", inserted!.Name);

            inserted.Name = "Renamed Album";
            await db.UpdateAlbumAsync(inserted);
            var updated = await db.GetAlbumAsync(album.Id);
            Assert.NotNull(updated);
            Assert.Equal("Renamed Album", updated!.Name);

            await db.DeleteAlbumAsync(album.Id);
            var deleted = await db.GetAlbumAsync(album.Id);
            Assert.Null(deleted);
        }
        finally
        {
            await db.CloseAsync();
        }
    }

    [Fact]
    public async Task PhotoCache_UpsertAndReadRoundTrip()
    {
        var db = new SqliteAlbumDatabase(_databasePath);
        try
        {
            await db.InitializeAsync();
            var cached = new CachedPhoto
            {
                OneDriveId = "od-id-1",
                LocalPath = @"D:\photos\one.jpg",
                FileName = "one.jpg",
                FileSize = 1204,
                Sha256Hash = "hash",
                LastModifiedDateTime = DateTime.UtcNow.AddMinutes(-10),
                DateTaken = DateTime.UtcNow.AddDays(-2),
                IsShared = true,
                CacheTimestamp = DateTime.UtcNow,
                MetadataState = "loaded",
                MetadataLastSyncUtc = DateTime.UtcNow.AddMinutes(-5),
                MetadataCTag = "ctag-1",
                MetadataJson = "{\"sample\":true}"
            };

            await db.UpsertCachedPhotoAsync(cached);
            var loaded = await db.GetCachedPhotoAsync(cached.OneDriveId);

            Assert.NotNull(loaded);
            Assert.Equal(cached.LocalPath, loaded!.LocalPath);
            Assert.Equal("loaded", loaded.MetadataState);
            Assert.Equal("ctag-1", loaded.MetadataCTag);
            Assert.Equal("{\"sample\":true}", loaded.MetadataJson);
        }
        finally
        {
            await db.CloseAsync();
        }
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }
        catch
        {
            // ignore cleanup failures in tests
        }
    }

}
