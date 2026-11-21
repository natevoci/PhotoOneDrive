---
applyTo: "PhotoOneDrive.Data/**"
---

# Data Project Instructions — Photo OneDrive

These instructions apply to files under `PhotoOneDrive.Data/`.

## Responsibilities

- Own SQLite schema creation/version metadata (`AlbumDatabaseSchema`).
- Implement persistence behavior (`SqliteAlbumDatabase`) for the `IAlbumDatabase` contract.

## Rules

- Keep SQL schema changes centralized in `AlbumDatabaseSchema`; avoid ad-hoc table creation elsewhere.
- Maintain async, non-blocking DB access patterns and thread-safety for shared connection usage.
- Use parameterized SQL for user/data inputs; do not concatenate raw values into SQL.
- Keep mappings between DB rows and Core models explicit and consistent.
- Preserve album model behavior: soft-delete semantics and virtual photo references.
