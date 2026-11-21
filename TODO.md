# Photo OneDrive TODO

This list tracks the **remaining** items from the implementation plan after the current MVP.

## 1) Authentication and OneDrive API

- [ ] Implement OAuth 2.0 sign-in flow with Microsoft account.
- [ ] Store and refresh tokens securely (Windows Credential Manager).
- [ ] Add logout and current-account display.
- [ ] Implement Graph API client service for OneDrive metadata.

## 2) Metadata and Identity

- [ ] Load enriched metadata (tags, people, location, EXIF) from Graph on demand.
- [ ] Replace pseudo photo IDs with real OneDrive file IDs/GUIDs.
- [ ] Validate GUID consistency between original and shared shortcut folders.
- [ ] Add metadata cache and staleness/refresh strategy.

## 3) Gallery and Navigation Enhancements

- [x] Add proper virtualized thumbnail pipeline/cache (current converter is MVP-only).
- [x] Add single-photo detail pane/view with metadata.
- [ ] Add next/previous navigation, zoom, and slideshow.
- [x] Add sort options (date taken, date modified, name).

## 4) Album System Completion

- [x] Add album rename/delete/move operations.
- [ ] Add album folder hierarchy management UI.
- [x] Show selected album contents as active gallery filter.
- [ ] Add broken-link validation and relink flow for moved/deleted files.

## 5) Explorer Interop

- [x] Implement drag-and-drop from app to Explorer.
- [x] Add context menus for photo actions (copy/open/add-to-album/etc.).
- [ ] Add optional cut/move semantics where appropriate.

## 6) Sharing and Multi-user

- [ ] Improve shared-folder detection with OneDrive ownership/shortcut metadata (not path/attributes only).
- [ ] Support cross-user album references by OneDrive ID.
- [ ] Add sync-log driven conflict detection/resolution for concurrent edits.
- [ ] Add optional user attribution/audit display for album changes.

## 7) Import / Export

- [x] Implement export selected album/photos to destination folder.
- [x] Add duplicate filename conflict handling policy (skip/rename/overwrite).
- [x] Add progress UI for large exports.

## 8) File Watching and Reliability

- [x] Add persisted scan cache to avoid full-scan startup delay.
- [x] Add FileSystemWatcher-based incremental updates.
- [x] Add manual full re-scan command (in addition to current scan action).
- [ ] Add resilience for inaccessible paths/network/offline states.
- [ ] Add structured logging and error telemetry hooks.

## 9) Settings and UX polish

- [ ] Expand settings (thumbnail size, cache limits, default sort, metadata refresh age).
- [ ] Improve visual design to more closely match mood-board styling.
- [x] Add startup state restoration (last album/filter/selection).
- [ ] Add first-run onboarding for folder selection/authentication.

## 10) Packaging, Tests, and Release

- [ ] Add unit tests for core/data services.
- [ ] Add integration tests for scan + album persistence flows.
- [ ] Finalize publish profiles and release packaging.
- [ ] Add release notes/changelog process for ongoing updates.
