using System.Data.Common;
using System.Data.SQLite;
using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Data;

public sealed class SqliteAlbumDatabase : IAlbumDatabase
{
    private readonly string _connectionString;
    private SQLiteConnection? _connection;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SqliteAlbumDatabase(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("Database path is required.", nameof(databasePath));
        }

        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = $"Data Source={databasePath};Version=3;";
    }

    public async Task InitializeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _connection = new SQLiteConnection(_connectionString);
            await _connection.OpenAsync().ConfigureAwait(false);

            foreach (var statement in AlbumDatabaseSchema.GetCreateTableStatements())
            {
                using var command = new SQLiteCommand(statement, _connection);
                await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }

            await EnsurePhotoCacheColumnsAsync().ConfigureAwait(false);
            await UpdateSchemaVersionAsync(AlbumDatabaseSchema.SchemaVersion).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> GetSchemaVersionAsync()
    {
        const string sql = "SELECT value FROM database_metadata WHERE key = 'schema_version' LIMIT 1;";
        return (await ExecuteScalarAsync(sql).ConfigureAwait(false) as string) ?? AlbumDatabaseSchema.SchemaVersion;
    }

    public async Task<List<Album>> GetAllAlbumsAsync()
    {
        const string sql = """
            SELECT id, name, parent_id, created_by, created_date, last_modified_date, last_modified_by, is_deleted
            FROM albums
            WHERE is_deleted = 0
            ORDER BY name;
            """;

        var albums = new List<Album>();
        await ExecuteReaderAsync(sql, null, reader =>
        {
            albums.Add(ReadAlbum(reader));
        }).ConfigureAwait(false);

        foreach (var album in albums)
        {
            album.PhotoReferences = await GetAlbumPhotoReferencesAsync(album.Id).ConfigureAwait(false);
        }

        return albums;
    }

    public async Task<Album?> GetAlbumAsync(string albumId)
    {
        const string sql = """
            SELECT id, name, parent_id, created_by, created_date, last_modified_date, last_modified_by, is_deleted
            FROM albums
            WHERE id = @id AND is_deleted = 0
            LIMIT 1;
            """;

        Album? album = null;
        await ExecuteReaderAsync(sql, cmd => cmd.Parameters.AddWithValue("@id", albumId), reader =>
        {
            album = ReadAlbum(reader);
        }).ConfigureAwait(false);

        if (album is null)
        {
            return null;
        }

        album.PhotoReferences = await GetAlbumPhotoReferencesAsync(album.Id).ConfigureAwait(false);
        return album;
    }

    public async Task<List<Album>> GetAlbumsInFolderAsync(string folderId)
    {
        const string sql = """
            SELECT id, name, parent_id, created_by, created_date, last_modified_date, last_modified_by, is_deleted
            FROM albums
            WHERE parent_id = @folderId AND is_deleted = 0
            ORDER BY name;
            """;

        var albums = new List<Album>();
        await ExecuteReaderAsync(sql, cmd => cmd.Parameters.AddWithValue("@folderId", folderId), reader =>
        {
            albums.Add(ReadAlbum(reader));
        }).ConfigureAwait(false);

        foreach (var album in albums)
        {
            album.PhotoReferences = await GetAlbumPhotoReferencesAsync(album.Id).ConfigureAwait(false);
        }

        return albums;
    }

    public async Task<Album> InsertAlbumAsync(Album album)
    {
        const string sql = """
            INSERT INTO albums(id, name, parent_id, created_by, created_date, last_modified_date, last_modified_by, is_deleted)
            VALUES (@id, @name, @parentId, @createdBy, @createdDate, @lastModifiedDate, @lastModifiedBy, @isDeleted);
            """;

        await ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@id", album.Id);
            cmd.Parameters.AddWithValue("@name", album.Name);
            cmd.Parameters.AddWithValue("@parentId", DbValue(album.ParentId));
            cmd.Parameters.AddWithValue("@createdBy", album.CreatedBy);
            cmd.Parameters.AddWithValue("@createdDate", album.CreatedDate.ToString("O"));
            cmd.Parameters.AddWithValue("@lastModifiedDate", album.LastModifiedDate.ToString("O"));
            cmd.Parameters.AddWithValue("@lastModifiedBy", DbValue(album.LastModifiedBy));
            cmd.Parameters.AddWithValue("@isDeleted", album.IsDeleted ? 1 : 0);
        }).ConfigureAwait(false);

        return album;
    }

    public Task UpdateAlbumAsync(Album album)
    {
        const string sql = """
            UPDATE albums
            SET name = @name,
                parent_id = @parentId,
                last_modified_date = @lastModifiedDate,
                last_modified_by = @lastModifiedBy,
                is_deleted = @isDeleted
            WHERE id = @id;
            """;

        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@id", album.Id);
            cmd.Parameters.AddWithValue("@name", album.Name);
            cmd.Parameters.AddWithValue("@parentId", DbValue(album.ParentId));
            cmd.Parameters.AddWithValue("@lastModifiedDate", album.LastModifiedDate.ToString("O"));
            cmd.Parameters.AddWithValue("@lastModifiedBy", DbValue(album.LastModifiedBy));
            cmd.Parameters.AddWithValue("@isDeleted", album.IsDeleted ? 1 : 0);
        });
    }

    public Task DeleteAlbumAsync(string albumId)
    {
        const string sql = "UPDATE albums SET is_deleted = 1, last_modified_date = @now WHERE id = @id;";
        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@id", albumId);
            cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
        });
    }

    public async Task<List<AlbumFolder>> GetAllAlbumFoldersAsync()
    {
        const string sql = """
            SELECT id, name, parent_id, created_date, is_deleted
            FROM album_folders
            WHERE is_deleted = 0
            ORDER BY name;
            """;

        var folders = new List<AlbumFolder>();
        await ExecuteReaderAsync(sql, null, reader =>
        {
            folders.Add(ReadAlbumFolder(reader));
        }).ConfigureAwait(false);

        return folders;
    }

    public async Task<AlbumFolder?> GetAlbumFolderAsync(string folderId)
    {
        const string sql = """
            SELECT id, name, parent_id, created_date, is_deleted
            FROM album_folders
            WHERE id = @id AND is_deleted = 0
            LIMIT 1;
            """;

        AlbumFolder? folder = null;
        await ExecuteReaderAsync(sql, cmd => cmd.Parameters.AddWithValue("@id", folderId), reader =>
        {
            folder = ReadAlbumFolder(reader);
        }).ConfigureAwait(false);

        return folder;
    }

    public async Task<List<AlbumFolder>> GetFoldersInFolderAsync(string parentId)
    {
        const string sql = """
            SELECT id, name, parent_id, created_date, is_deleted
            FROM album_folders
            WHERE parent_id = @parentId AND is_deleted = 0
            ORDER BY name;
            """;

        var folders = new List<AlbumFolder>();
        await ExecuteReaderAsync(sql, cmd => cmd.Parameters.AddWithValue("@parentId", parentId), reader =>
        {
            folders.Add(ReadAlbumFolder(reader));
        }).ConfigureAwait(false);

        return folders;
    }

    public async Task<AlbumFolder> InsertAlbumFolderAsync(AlbumFolder folder)
    {
        const string sql = """
            INSERT INTO album_folders(id, name, parent_id, created_date, is_deleted)
            VALUES (@id, @name, @parentId, @createdDate, @isDeleted);
            """;

        await ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@id", folder.Id);
            cmd.Parameters.AddWithValue("@name", folder.Name);
            cmd.Parameters.AddWithValue("@parentId", DbValue(folder.ParentId));
            cmd.Parameters.AddWithValue("@createdDate", folder.CreatedDate.ToString("O"));
            cmd.Parameters.AddWithValue("@isDeleted", folder.IsDeleted ? 1 : 0);
        }).ConfigureAwait(false);

        return folder;
    }

    public Task UpdateAlbumFolderAsync(AlbumFolder folder)
    {
        const string sql = """
            UPDATE album_folders
            SET name = @name,
                parent_id = @parentId,
                is_deleted = @isDeleted
            WHERE id = @id;
            """;

        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@id", folder.Id);
            cmd.Parameters.AddWithValue("@name", folder.Name);
            cmd.Parameters.AddWithValue("@parentId", DbValue(folder.ParentId));
            cmd.Parameters.AddWithValue("@isDeleted", folder.IsDeleted ? 1 : 0);
        });
    }

    public Task DeleteAlbumFolderAsync(string folderId)
    {
        const string sql = "UPDATE album_folders SET is_deleted = 1 WHERE id = @id;";
        return ExecuteNonQueryAsync(sql, cmd => cmd.Parameters.AddWithValue("@id", folderId));
    }

    public async Task<List<AlbumPhotoReference>> GetAlbumPhotoReferencesAsync(string albumId)
    {
        const string sql = """
            SELECT onedrive_photo_id, local_path, file_hash, date_added, notes, is_broken
            FROM album_photos
            WHERE album_id = @albumId
            ORDER BY date_added DESC;
            """;

        var references = new List<AlbumPhotoReference>();
        await ExecuteReaderAsync(sql, cmd => cmd.Parameters.AddWithValue("@albumId", albumId), reader =>
        {
            references.Add(new AlbumPhotoReference
            {
                OneDrivePhotoId = reader.GetString(0),
                LocalPath = reader.GetString(1),
                FileHash = reader.GetString(2),
                DateAdded = DateTime.Parse(reader.GetString(3)),
                Notes = reader.IsDBNull(4) ? null : reader.GetString(4),
                IsBroken = reader.GetInt32(5) == 1
            });
        }).ConfigureAwait(false);

        return references;
    }

    public Task AddPhotoReferenceAsync(string albumId, AlbumPhotoReference reference)
    {
        const string sql = """
            INSERT OR REPLACE INTO album_photos(album_id, onedrive_photo_id, local_path, file_hash, date_added, notes, is_broken)
            VALUES (@albumId, @oneDrivePhotoId, @localPath, @fileHash, @dateAdded, @notes, @isBroken);
            """;

        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@albumId", albumId);
            cmd.Parameters.AddWithValue("@oneDrivePhotoId", reference.OneDrivePhotoId);
            cmd.Parameters.AddWithValue("@localPath", reference.LocalPath);
            cmd.Parameters.AddWithValue("@fileHash", reference.FileHash);
            cmd.Parameters.AddWithValue("@dateAdded", reference.DateAdded.ToString("O"));
            cmd.Parameters.AddWithValue("@notes", DbValue(reference.Notes));
            cmd.Parameters.AddWithValue("@isBroken", reference.IsBroken ? 1 : 0);
        });
    }

    public Task RemovePhotoReferenceAsync(string albumId, string oneDrivePhotoId)
    {
        const string sql = "DELETE FROM album_photos WHERE album_id = @albumId AND onedrive_photo_id = @oneDrivePhotoId;";
        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@albumId", albumId);
            cmd.Parameters.AddWithValue("@oneDrivePhotoId", oneDrivePhotoId);
        });
    }

    public Task UpdatePhotoReferenceAsync(string albumId, AlbumPhotoReference reference)
    {
        const string sql = """
            UPDATE album_photos
            SET local_path = @localPath,
                file_hash = @fileHash,
                notes = @notes,
                is_broken = @isBroken
            WHERE album_id = @albumId AND onedrive_photo_id = @oneDrivePhotoId;
            """;

        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@albumId", albumId);
            cmd.Parameters.AddWithValue("@oneDrivePhotoId", reference.OneDrivePhotoId);
            cmd.Parameters.AddWithValue("@localPath", reference.LocalPath);
            cmd.Parameters.AddWithValue("@fileHash", reference.FileHash);
            cmd.Parameters.AddWithValue("@notes", DbValue(reference.Notes));
            cmd.Parameters.AddWithValue("@isBroken", reference.IsBroken ? 1 : 0);
        });
    }

    public async Task<List<CachedPhoto>> GetAllCachedPhotosAsync()
    {
        const string sql = """
            SELECT onedrive_id, local_path, file_name, file_size, sha256_hash, last_modified_date_time, date_taken, is_shared, cache_timestamp, metadata_state, metadata_last_sync_utc, metadata_ctag, metadata_json
            FROM photo_cache
            ORDER BY cache_timestamp DESC;
            """;
        var rows = new List<CachedPhoto>();
        await ExecuteReaderAsync(sql, null, reader => rows.Add(ReadCachedPhoto(reader))).ConfigureAwait(false);
        return rows;
    }

    public async Task<CachedPhoto?> GetCachedPhotoAsync(string oneDriveId)
    {
        const string sql = """
            SELECT onedrive_id, local_path, file_name, file_size, sha256_hash, last_modified_date_time, date_taken, is_shared, cache_timestamp, metadata_state, metadata_last_sync_utc, metadata_ctag, metadata_json
            FROM photo_cache
            WHERE onedrive_id = @oneDriveId
            LIMIT 1;
            """;
        CachedPhoto? row = null;
        await ExecuteReaderAsync(sql, cmd => cmd.Parameters.AddWithValue("@oneDriveId", oneDriveId), reader => row = ReadCachedPhoto(reader)).ConfigureAwait(false);
        return row;
    }

    public async Task<List<CachedPhoto>> GetCachedPhotosByPathAsync(string localPath)
    {
        const string sql = """
            SELECT onedrive_id, local_path, file_name, file_size, sha256_hash, last_modified_date_time, date_taken, is_shared, cache_timestamp, metadata_state, metadata_last_sync_utc, metadata_ctag, metadata_json
            FROM photo_cache
            WHERE local_path = @localPath;
            """;
        var rows = new List<CachedPhoto>();
        await ExecuteReaderAsync(sql, cmd => cmd.Parameters.AddWithValue("@localPath", localPath), reader => rows.Add(ReadCachedPhoto(reader))).ConfigureAwait(false);
        return rows;
    }

    public Task UpsertCachedPhotoAsync(CachedPhoto photo)
    {
        const string sql = """
            INSERT INTO photo_cache(onedrive_id, local_path, file_name, file_size, sha256_hash, last_modified_date_time, date_taken, is_shared, cache_timestamp, metadata_state, metadata_last_sync_utc, metadata_ctag, metadata_json)
            VALUES(@oneDriveId, @localPath, @fileName, @fileSize, @sha256Hash, @lastModifiedDateTime, @dateTaken, @isShared, @cacheTimestamp, @metadataState, @metadataLastSyncUtc, @metadataCTag, @metadataJson)
            ON CONFLICT(onedrive_id) DO UPDATE SET
                local_path = excluded.local_path,
                file_name = excluded.file_name,
                file_size = excluded.file_size,
                sha256_hash = excluded.sha256_hash,
                last_modified_date_time = excluded.last_modified_date_time,
                date_taken = excluded.date_taken,
                is_shared = excluded.is_shared,
                cache_timestamp = excluded.cache_timestamp,
                metadata_state = excluded.metadata_state,
                metadata_last_sync_utc = excluded.metadata_last_sync_utc,
                metadata_ctag = excluded.metadata_ctag,
                metadata_json = excluded.metadata_json;
            """;

        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@oneDriveId", photo.OneDriveId);
            cmd.Parameters.AddWithValue("@localPath", photo.LocalPath);
            cmd.Parameters.AddWithValue("@fileName", photo.FileName);
            cmd.Parameters.AddWithValue("@fileSize", photo.FileSize);
            cmd.Parameters.AddWithValue("@sha256Hash", photo.Sha256Hash);
            cmd.Parameters.AddWithValue("@lastModifiedDateTime", photo.LastModifiedDateTime.ToString("O"));
            cmd.Parameters.AddWithValue("@dateTaken", DbValue(photo.DateTaken?.ToString("O")));
            cmd.Parameters.AddWithValue("@isShared", photo.IsShared ? 1 : 0);
            cmd.Parameters.AddWithValue("@cacheTimestamp", photo.CacheTimestamp.ToString("O"));
            cmd.Parameters.AddWithValue("@metadataState", string.IsNullOrWhiteSpace(photo.MetadataState) ? "pending" : photo.MetadataState);
            cmd.Parameters.AddWithValue("@metadataLastSyncUtc", DbValue(photo.MetadataLastSyncUtc?.ToString("O")));
            cmd.Parameters.AddWithValue("@metadataCTag", DbValue(photo.MetadataCTag));
            cmd.Parameters.AddWithValue("@metadataJson", DbValue(photo.MetadataJson));
        });
    }

    public Task DeleteCachedPhotoAsync(string oneDriveId)
    {
        const string sql = "DELETE FROM photo_cache WHERE onedrive_id = @oneDriveId;";
        return ExecuteNonQueryAsync(sql, cmd => cmd.Parameters.AddWithValue("@oneDriveId", oneDriveId));
    }

    public Task AddSyncLogEntryAsync(SyncLogEntry entry)
    {
        const string sql = """
            INSERT INTO sync_log(id, table_name, operation, timestamp, user_email, record_id, data_snapshot, is_applied)
            VALUES(@id, @tableName, @operation, @timestamp, @userEmail, @recordId, @dataSnapshot, @isApplied);
            """;

        return ExecuteNonQueryAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@id", entry.Id);
            cmd.Parameters.AddWithValue("@tableName", entry.TableName);
            cmd.Parameters.AddWithValue("@operation", entry.Operation);
            cmd.Parameters.AddWithValue("@timestamp", entry.Timestamp.ToString("O"));
            cmd.Parameters.AddWithValue("@userEmail", entry.User);
            cmd.Parameters.AddWithValue("@recordId", entry.RecordId);
            cmd.Parameters.AddWithValue("@dataSnapshot", DbValue(entry.DataSnapshot));
            cmd.Parameters.AddWithValue("@isApplied", entry.IsApplied ? 1 : 0);
        });
    }

    public async Task<List<SyncLogEntry>> GetSyncLogEntriesAsync(DateTime startDate, DateTime endDate)
    {
        const string sql = """
            SELECT id, table_name, operation, timestamp, user_email, record_id, data_snapshot, is_applied
            FROM sync_log
            WHERE timestamp BETWEEN @startDate AND @endDate
            ORDER BY timestamp DESC;
            """;

        var entries = new List<SyncLogEntry>();
        await ExecuteReaderAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("@startDate", startDate.ToString("O"));
            cmd.Parameters.AddWithValue("@endDate", endDate.ToString("O"));
        }, reader => entries.Add(ReadSyncLogEntry(reader))).ConfigureAwait(false);

        return entries;
    }

    public async Task<List<SyncLogEntry>> GetUnappliedSyncEntriesAsync()
    {
        const string sql = """
            SELECT id, table_name, operation, timestamp, user_email, record_id, data_snapshot, is_applied
            FROM sync_log
            WHERE is_applied = 0
            ORDER BY timestamp ASC;
            """;
        var entries = new List<SyncLogEntry>();
        await ExecuteReaderAsync(sql, null, reader => entries.Add(ReadSyncLogEntry(reader))).ConfigureAwait(false);
        return entries;
    }

    public Task MarkSyncEntriesAsAppliedAsync(List<string> syncEntryIds)
    {
        if (syncEntryIds.Count == 0)
        {
            return Task.CompletedTask;
        }

        var parameters = syncEntryIds.Select((_, i) => $"@id{i}").ToList();
        var sql = $"UPDATE sync_log SET is_applied = 1 WHERE id IN ({string.Join(", ", parameters)});";
        return ExecuteNonQueryAsync(sql, cmd =>
        {
            for (var i = 0; i < syncEntryIds.Count; i++)
            {
                cmd.Parameters.AddWithValue(parameters[i], syncEntryIds[i]);
            }
        });
    }

    public async Task CloseAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_connection is not null)
            {
                await _connection.CloseAsync().ConfigureAwait(false);
                _connection.Dispose();
                _connection = null;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ExecuteNonQueryAsync(string sql, Action<SQLiteCommand>? configure)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            using var command = CreateCommand(sql, configure);
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<object?> ExecuteScalarAsync(string sql)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            using var command = CreateCommand(sql, null);
            return await command.ExecuteScalarAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ExecuteReaderAsync(string sql, Action<SQLiteCommand>? configure, Action<DbDataReader> rowAction)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            using var command = CreateCommand(sql, configure);
            using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                rowAction(reader);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private SQLiteCommand CreateCommand(string sql, Action<SQLiteCommand>? configure)
    {
        var connection = _connection ?? throw new InvalidOperationException("Database is not initialized.");
        var command = new SQLiteCommand(sql, connection);
        configure?.Invoke(command);
        return command;
    }

    private static object DbValue(string? value) => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;

    private static Album ReadAlbum(DbDataReader reader) => new()
    {
        Id = reader.GetString(0),
        Name = reader.GetString(1),
        ParentId = reader.IsDBNull(2) ? null : reader.GetString(2),
        CreatedBy = reader.GetString(3),
        CreatedDate = DateTime.Parse(reader.GetString(4)),
        LastModifiedDate = DateTime.Parse(reader.GetString(5)),
        LastModifiedBy = reader.IsDBNull(6) ? null : reader.GetString(6),
        IsDeleted = reader.GetInt32(7) == 1
    };

    private static AlbumFolder ReadAlbumFolder(DbDataReader reader) => new()
    {
        Id = reader.GetString(0),
        Name = reader.GetString(1),
        ParentId = reader.IsDBNull(2) ? null : reader.GetString(2),
        CreatedDate = DateTime.Parse(reader.GetString(3)),
        IsDeleted = reader.GetInt32(4) == 1
    };

    private static CachedPhoto ReadCachedPhoto(DbDataReader reader) => new()
    {
        OneDriveId = reader.GetString(0),
        LocalPath = reader.GetString(1),
        FileName = reader.GetString(2),
        FileSize = reader.GetInt64(3),
        Sha256Hash = reader.GetString(4),
        LastModifiedDateTime = DateTime.Parse(reader.GetString(5)),
        DateTaken = reader.IsDBNull(6) ? null : DateTime.Parse(reader.GetString(6)),
        IsShared = reader.GetInt32(7) == 1,
        CacheTimestamp = DateTime.Parse(reader.GetString(8)),
        MetadataState = reader.IsDBNull(9) ? "pending" : reader.GetString(9),
        MetadataLastSyncUtc = reader.IsDBNull(10) ? null : DateTime.Parse(reader.GetString(10)),
        MetadataCTag = reader.IsDBNull(11) ? null : reader.GetString(11),
        MetadataJson = reader.IsDBNull(12) ? null : reader.GetString(12)
    };

    private static SyncLogEntry ReadSyncLogEntry(DbDataReader reader) => new()
    {
        Id = reader.GetString(0),
        TableName = reader.GetString(1),
        Operation = reader.GetString(2),
        Timestamp = DateTime.Parse(reader.GetString(3)),
        User = reader.GetString(4),
        RecordId = reader.GetString(5),
        DataSnapshot = reader.IsDBNull(6) ? null : reader.GetString(6),
        IsApplied = reader.GetInt32(7) == 1
    };

    private async Task EnsurePhotoCacheColumnsAsync()
    {
        var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var pragma = new SQLiteCommand("PRAGMA table_info(photo_cache);", _connection);
        using var reader = await pragma.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            if (!reader.IsDBNull(1))
            {
                existingColumns.Add(reader.GetString(1));
            }
        }

        await EnsureColumnAsync(existingColumns, "metadata_state", "TEXT NOT NULL DEFAULT 'pending'").ConfigureAwait(false);
        await EnsureColumnAsync(existingColumns, "metadata_last_sync_utc", "TEXT").ConfigureAwait(false);
        await EnsureColumnAsync(existingColumns, "metadata_ctag", "TEXT").ConfigureAwait(false);
        await EnsureColumnAsync(existingColumns, "metadata_json", "TEXT").ConfigureAwait(false);
    }

    private async Task EnsureColumnAsync(HashSet<string> existingColumns, string columnName, string definition)
    {
        if (existingColumns.Contains(columnName))
        {
            return;
        }

        using var alter = new SQLiteCommand($"ALTER TABLE photo_cache ADD COLUMN {columnName} {definition};", _connection);
        await alter.ExecuteNonQueryAsync().ConfigureAwait(false);
        existingColumns.Add(columnName);
    }

    private async Task UpdateSchemaVersionAsync(string version)
    {
        using var command = new SQLiteCommand("""
            INSERT INTO database_metadata (key, value, last_updated)
            VALUES ('schema_version', @version, datetime('now'))
            ON CONFLICT(key) DO UPDATE SET
                value = excluded.value,
                last_updated = excluded.last_updated;
            """, _connection);
        command.Parameters.AddWithValue("@version", version);
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
