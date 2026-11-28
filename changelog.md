# Changelog

## Feature History

### 2026-11-28

**docs: update plan direction and source-of-image clarification**
- Updated `TODO.md` for the current Graph-first roadmap and added an explicit task to keep image loading local-first from OneDrive-synced files.
- Updated the session plan artifact to state local-file image rendering with network fallback only when required.

**build: complete client-id configuration workflow**
- Added startup validation and clear user-visible error when Graph client ID is missing from the build.
- Added local developer configuration path via `Directory.Build.props.example` plus environment-variable fallback (`ONEDRIVE_GRAPH_CLIENT_ID`).
- Hardened CI workflow to fail fast if `ONEDRIVE_GRAPH_CLIENT_ID` secret is missing before publish.
- Marked the TODO “Client ID build configuration” section complete.
- Added local gitignored `Directory.Build.props` with the current app registration client ID for local builds.

### 2026-11-21

**feat: bootstrap project and MVP desktop app**
- Created solution and three projects: Core, Data, and desktop UI.
- Implemented local photo scanning, album persistence (SQLite), Explorer copy support, and album add/create workflows.
- Added settings-driven folder management and gallery + albums main layout.

**feat: expand MVP workflows and album gallery behavior**
- Added album rename/delete actions and active album filtering with a "Show All Photos" reset flow.
- Added photo detail panel, sort modes (date taken/modified/name), right-click photo actions, and drag-out support for Explorer.
- Added export workflow with skip/overwrite/rename conflict policies and visible progress feedback.
- Added incremental auto-refresh via `FileSystemWatcher` coordination and persisted UI state for settings + last selected album.

**feat: startup scan cache with Graph-metadata placeholders**
- Added persisted photo scan cache loading on startup so the gallery can render immediately before background refresh completes.
- Wired scan refresh to upsert cache entries and prune stale entries after each rescan.
- Extended cache schema and models with metadata placeholder fields (`metadata_state`, last sync, cTag, serialized payload) to prepare for Graph tag/people enrichment.

**perf: reduce gallery memory footprint with virtualization and thumbnails**
- Replaced non-virtualized `WrapPanel` gallery rendering with a virtualized/recycling list so only visible rows are realized.
- Switched gallery image loading to a disk thumbnail cache (`%LOCALAPPDATA%\\PhotoOneDrive\\thumb-cache`) instead of decoding original full-resolution files for list tiles.
- Reduced list-tile decode size to keep working set lower while keeping selected-photo preview behavior unchanged.

**perf: keep UI responsive during background refresh**
- Moved scan + cache-upsert work off the UI thread so background refresh no longer repeatedly resumes heavy loops on the dispatcher.
- Changed gallery list replacement to batched async updates with dispatcher yields to avoid long UI freezes when many photos are reloaded.

**feat: complete major TODO workflows (albums, navigation, reliability, release prep)**
- Added album-folder hierarchy management UI (create/rename/delete folder, filter albums by folder, move album between folders).
- Added album link maintenance tools (validate broken references and relink missing photos by filename against current scan inventory).
- Added move semantics for selected photos into another folder.
- Added detail-panel navigation controls (prev/next), zoom slider, and slideshow mode.
- Expanded settings with thumbnail size, thumbnail-cache limit, and Graph client-id placeholder.
- Added first-run onboarding prompt for initial setup and structured file logging under `%LOCALAPPDATA%\\PhotoOneDrive\\logs`.
- Added `PhotoOneDrive.Tests` with SQLite persistence tests and added publish profile `FolderProfile.pubxml`.
- Added release process instructions to `README.md` and CLI publish profile command.

**feat: OAuth + Graph metadata loading**
- Added Microsoft account OAuth sign-in/sign-out with MSAL and persisted encrypted token cache.
- Added Graph metadata service to resolve drive items by local path and fetch OneDrive metadata facets (`image`, `photo`, `cTag`, timestamps, shared state).
- Wired on-demand metadata loading from selection and explicit **Load Graph Metadata** action.
- Added metadata cache service integration to persist and reuse Graph metadata from SQLite-backed cache.

**build: move Graph client id to compile-time configuration**
- Removed Graph client-id input from the Settings UI and switched auth to read `OneDriveGraphClientId` from assembly build metadata.
- Added MSBuild property support in `PhotoOneDrive.WinUI.csproj` so local/CI builds inject the client id at compile/publish time.
- Added GitHub Actions workflow `.github/workflows/build-installer.yml` that builds/tests/publishes and consumes `ONEDRIVE_GRAPH_CLIENT_ID` secret.

**feat: repository guidance and planning artifacts**
- Added Copilot instruction files under `.github/` and scoped instruction files.
- Added `README.md` run/build/publish instructions and `TODO.md` for remaining implementation items.
