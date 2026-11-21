namespace PhotoOneDrive.Data;

/// <summary>
/// SQL DDL and schema for the album metadata database.
/// </summary>
public static class AlbumDatabaseSchema
{
    /// <summary>
    /// Database schema version. Increment when making breaking changes.
    /// </summary>
    public const string SchemaVersion = "1.1";

    /// <summary>
    /// Gets all CREATE TABLE statements for initializing the database.
    /// </summary>
    public static IEnumerable<string> GetCreateTableStatements()
    {
        yield return CreateAlbumsTable();
        yield return CreateAlbumFoldersTable();
        yield return CreateAlbumPhotosTable();
        yield return CreateCachedPhotosTable();
        yield return CreatePhotoGuidMappingTable();
        yield return CreateSyncLogTable();
        yield return CreateDatabaseMetadataTable();
    }

    private static string CreateAlbumsTable() => @"
CREATE TABLE IF NOT EXISTS albums (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    parent_id TEXT,
    created_by TEXT NOT NULL,
    created_date TEXT NOT NULL,
    last_modified_date TEXT NOT NULL,
    last_modified_by TEXT,
    is_deleted INTEGER DEFAULT 0,
    FOREIGN KEY (parent_id) REFERENCES album_folders(id)
);
CREATE INDEX IF NOT EXISTS idx_albums_parent_id ON albums(parent_id);
CREATE INDEX IF NOT EXISTS idx_albums_created_by ON albums(created_by);
";

    private static string CreateAlbumFoldersTable() => @"
CREATE TABLE IF NOT EXISTS album_folders (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    parent_id TEXT,
    created_date TEXT NOT NULL,
    is_deleted INTEGER DEFAULT 0,
    FOREIGN KEY (parent_id) REFERENCES album_folders(id)
);
CREATE INDEX IF NOT EXISTS idx_album_folders_parent_id ON album_folders(parent_id);
";

    private static string CreateAlbumPhotosTable() => @"
CREATE TABLE IF NOT EXISTS album_photos (
    album_id TEXT NOT NULL,
    onedrive_photo_id TEXT NOT NULL,
    local_path TEXT NOT NULL,
    file_hash TEXT NOT NULL,
    date_added TEXT NOT NULL,
    notes TEXT,
    is_broken INTEGER DEFAULT 0,
    PRIMARY KEY (album_id, onedrive_photo_id),
    FOREIGN KEY (album_id) REFERENCES albums(id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS idx_album_photos_onedrive_id ON album_photos(onedrive_photo_id);
CREATE INDEX IF NOT EXISTS idx_album_photos_local_path ON album_photos(local_path);
CREATE INDEX IF NOT EXISTS idx_album_photos_is_broken ON album_photos(is_broken);
";

    private static string CreateCachedPhotosTable() => @"
CREATE TABLE IF NOT EXISTS photo_cache (
    onedrive_id TEXT PRIMARY KEY,
    local_path TEXT NOT NULL,
    file_name TEXT NOT NULL,
    file_size INTEGER NOT NULL,
    sha256_hash TEXT NOT NULL,
    last_modified_date_time TEXT NOT NULL,
    date_taken TEXT,
    is_shared INTEGER DEFAULT 0,
    cache_timestamp TEXT NOT NULL,
    metadata_state TEXT NOT NULL DEFAULT 'pending',
    metadata_last_sync_utc TEXT,
    metadata_ctag TEXT,
    metadata_json TEXT
);
CREATE INDEX IF NOT EXISTS idx_photo_cache_local_path ON photo_cache(local_path);
CREATE INDEX IF NOT EXISTS idx_photo_cache_date_taken ON photo_cache(date_taken);
CREATE INDEX IF NOT EXISTS idx_photo_cache_is_shared ON photo_cache(is_shared);
";

    private static string CreatePhotoGuidMappingTable() => @"
CREATE TABLE IF NOT EXISTS photo_guid_mapping (
    onedrive_id TEXT PRIMARY KEY,
    user_email TEXT NOT NULL,
    local_path TEXT NOT NULL,
    mapped_date TEXT NOT NULL,
    UNIQUE(user_email, local_path)
);
CREATE INDEX IF NOT EXISTS idx_guid_mapping_user_email ON photo_guid_mapping(user_email);
CREATE INDEX IF NOT EXISTS idx_guid_mapping_local_path ON photo_guid_mapping(local_path);
";

    private static string CreateSyncLogTable() => @"
CREATE TABLE IF NOT EXISTS sync_log (
    id TEXT PRIMARY KEY,
    table_name TEXT NOT NULL,
    operation TEXT NOT NULL,
    timestamp TEXT NOT NULL,
    user_email TEXT NOT NULL,
    record_id TEXT NOT NULL,
    data_snapshot TEXT,
    is_applied INTEGER DEFAULT 1
);
CREATE INDEX IF NOT EXISTS idx_sync_log_table_name ON sync_log(table_name);
CREATE INDEX IF NOT EXISTS idx_sync_log_timestamp ON sync_log(timestamp);
CREATE INDEX IF NOT EXISTS idx_sync_log_user_email ON sync_log(user_email);
CREATE INDEX IF NOT EXISTS idx_sync_log_is_applied ON sync_log(is_applied);
";

    private static string CreateDatabaseMetadataTable() => $@"
CREATE TABLE IF NOT EXISTS database_metadata (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL,
    last_updated TEXT NOT NULL
);
INSERT OR IGNORE INTO database_metadata (key, value, last_updated) 
VALUES ('schema_version', '{SchemaVersion}', datetime('now'));
";
}
