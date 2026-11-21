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
- VS Code (optional) with C# Dev Kit extension for editing/debugging C#

> `dotnet build` on CLI may fail for WinUI if the Windows XAML compiler/build tools are not present in the environment. Core/Data projects build successfully from CLI.

## Visual Studio workflow (build, run, publish)

1. Open `PhotoOneDrive.sln` in Visual Studio.
2. **Build**: `Build` → `Build Solution` (`Ctrl+Shift+B`).
3. Set startup project to `PhotoOneDrive.WinUI`.
4. **Run**: press `F5`.
5. In the app:
   - confirm/edit the root path,
   - add folder filters as needed,
   - click **Scan**,
   - select photos and click **Copy Selected to Explorer** (or press `Ctrl+C`),
   - create/select an album and click **Add Selected to Album**.
6. **Publish**:
   - Right-click `PhotoOneDrive.WinUI` → `Publish...`
   - Target: `Folder`
   - Configuration: `Release`
   - Runtime: `win-x64` (or `win-x86` if needed)
   - Click `Publish`.

## VS Code workflow (build, run, publish)

VS Code is supported for editing and for building Core/Data projects from terminal.  
For WinUI app run/debug/publish, Visual Studio is still the recommended path.

1. Open the repository folder in VS Code.
2. Install extensions (if prompted):
   - **C#**
   - **C# Dev Kit**
3. Open terminal in the workspace root.
4. **Build**:
   - `dotnet restore`
   - `dotnet build PhotoOneDrive.Core\PhotoOneDrive.Core.csproj`
   - `dotnet build PhotoOneDrive.Data\PhotoOneDrive.Data.csproj`
5. **Run**:
   - Use Visual Studio for WinUI app run/debug (`PhotoOneDrive.WinUI`).
6. **Publish**:
   - Use Visual Studio publish flow above, or CLI publish commands below if WinUI tooling is fully available.

## Command-line workflow (build, run, publish)

From repository root:

- **Restore dependencies**:
  - `dotnet restore`
- **Build Core project**:
  - `dotnet build PhotoOneDrive.Core\PhotoOneDrive.Core.csproj`
- **Build Data project**:
  - `dotnet build PhotoOneDrive.Data\PhotoOneDrive.Data.csproj`
- **Build WinUI project**:
  - `dotnet build PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj`
- **Run WinUI project**:
  - `dotnet run --project PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj`
- **Publish WinUI project**:
  - `dotnet publish PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj -c Release -r win-x64 --self-contained true`
  - Output is under: `PhotoOneDrive.WinUI\bin\Release\net9.0-windows10.0.22621.0\win-x64\publish\`

If WinUI build/run/publish fails with XAML compiler/tooling errors, install/repair Visual Studio 2022 workloads for Windows app development and retry (Visual Studio is the most reliable path for WinUI packaging/tooling).

## Notes

- The app currently generates deterministic local IDs for discovered files until Graph-backed OneDrive IDs are wired.
- Album records are virtual references (path + id/hash metadata), not duplicated image files.
