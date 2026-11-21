# Photo OneDrive (MVP)

Windows desktop app prototype that combines:
- local OneDrive photo browsing
- Explorer copy/paste interop
- custom virtual albums backed by SQLite

## MVP features implemented

- Scan one or more selected folder filters for photos (recursive).
- Display discovered photos in a multi-select list.
- Copy selected photos to clipboard in Explorer-compatible file format (`Ctrl+C`), then paste in File Explorer.
- Create albums in a local/shared SQLite database.
- Add selected photos to selected album (virtual references, no file copy).
- View photos linked to the selected album.

## Current scope

Implemented now:
- Local disk-based discovery from OneDrive-synced folders.
- Album persistence in SQLite (`.photo-onedrive\album-library.db` under the selected root when possible).

Planned next (not complete in this MVP):
- OneDrive OAuth login + Microsoft Graph metadata (tags/people/location).
- Drag-and-drop out to Explorer.
- Rich thumbnails and OneDrive ID reconciliation against Graph.

## Run prerequisites

- Windows 11
- .NET SDK 9.0.x
- Visual Studio 2022 with Windows App SDK / WinUI build tools installed

> `dotnet build` on CLI may fail for WinUI if the Windows XAML compiler/build tools are not present in the environment. Core/Data projects build successfully from CLI.

## Running

1. Open `PhotoOneDrive.sln` in Visual Studio.
2. Set startup project to `PhotoOneDrive.WinUI`.
3. Run (F5).
4. In the app:
   - confirm/edit the root path,
   - add folder filters as needed,
   - click **Scan**,
   - select photos and click **Copy Selected to Explorer** (or press `Ctrl+C`),
   - create/select an album and click **Add Selected to Album**.

## Notes

- The app currently generates deterministic local IDs for discovered files until Graph-backed OneDrive IDs are wired.
- Album records are virtual references (path + id/hash metadata), not duplicated image files.
