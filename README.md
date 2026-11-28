# Photo OneDrive (MVP)

Windows desktop app prototype that combines:
- local OneDrive photo browsing
- Explorer copy/paste interop
- custom virtual albums backed by SQLite

## MVP features implemented

- Scan one or more selected folder filters for photos (recursive).
- Manage root and included folders in a **Settings** dialog.
- Display discovered photos in a multi-select **gallery view**.
- Navigate selected photos with detail-panel **previous/next**, **zoom**, and **slideshow** controls.
- Sign in with Microsoft account and load Graph metadata for selected photos.
- Copy selected photos to clipboard in Explorer-compatible file format (`Ctrl+C`), then paste in File Explorer.
- Move selected photos to another folder from inside the app.
- Create albums in a local/shared SQLite database.
- Add selected photos to selected album (virtual references, no file copy).
- Show albums list in the main form.
- Organize albums into folder hierarchy and filter by album folder.
- Validate and relink broken album photo references.

## Current scope

Implemented now:
- Local disk-based discovery from OneDrive-synced folders.
- Album persistence in SQLite (`.photo-onedrive\album-library.db` under the selected root when possible).

Planned next (not complete in this MVP):
- OneDrive ID reconciliation against Graph.
- Deeper Graph enrichment parity (people/tags/location facets as exposed per tenant/account).

## Run prerequisites

- Windows 11
- .NET SDK 8.0.x
- Visual Studio 2022 (or VS Code) with .NET desktop tooling
- VS Code (optional) with C# Dev Kit extension for editing/debugging C#

> The current MVP desktop shell is WPF (`PhotoOneDrive.WinUI` project name retained for continuity), so CLI build/run/publish works directly with .NET SDK + desktop workload.

## Visual Studio workflow (build, run, publish)

1. Open `PhotoOneDrive.sln` in Visual Studio.
2. **Build**: `Build` → `Build Solution` (`Ctrl+Shift+B`).
3. Set startup project to `PhotoOneDrive.WinUI`.
4. **Run**: press `F5`.
5. In the app:
   - click **Sign In**,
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
For desktop app run/debug/publish, Visual Studio is the most convenient path, but CLI also works.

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
   - Use Visual Studio publish flow above, or CLI publish commands below.

## Command-line workflow (build, run, publish)

From repository root:

- **Restore dependencies**:
  - `dotnet restore`
- **Build Core project**:
  - `dotnet build PhotoOneDrive.Core\PhotoOneDrive.Core.csproj`
- **Build Data project**:
  - `dotnet build PhotoOneDrive.Data\PhotoOneDrive.Data.csproj`
- **Build desktop app project**:
  - `dotnet build PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj`
- **Run desktop app project**:
  - `dotnet run --project PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj`
- **Publish desktop app project**:
  - `dotnet publish PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj -c Release -r win-x64 --self-contained true /p:OneDriveGraphClientId=<your-app-client-id>`
  - Output is under: `PhotoOneDrive.WinUI\bin\Release\net8.0-windows\win-x64\publish\`
  - Or use publish profile: `dotnet publish PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj -p:PublishProfile=FolderProfile`

## Release process

1. Keep `changelog.md` updated with each meaningful feature or fix.
2. Run validation:
   - `dotnet build PhotoOneDrive.sln -v minimal`
   - `dotnet test PhotoOneDrive.Tests\PhotoOneDrive.Tests.csproj -v minimal`
3. Publish with:
   - `dotnet publish PhotoOneDrive.WinUI\PhotoOneDrive.WinUI.csproj -p:PublishProfile=FolderProfile /p:OneDriveGraphClientId=<your-app-client-id>`
4. Create release notes from the latest `changelog.md` entries.

## OAuth app registration and CI secret

- The Graph client ID is now a **build-time setting**, not a UI setting.
- Supply it with MSBuild property `OneDriveGraphClientId` when building/publishing.
- Local build options:
  1. **User-local props file** (recommended):
     - copy `Directory.Build.props.example` to `Directory.Build.props` (gitignored)
     - set `<OneDriveGraphClientId>...</OneDriveGraphClientId>`
  2. **Environment variable**:
     - set `ONEDRIVE_GRAPH_CLIENT_ID` before `dotnet build` / `dotnet publish`
  3. **CLI override**:
     - pass `/p:OneDriveGraphClientId=<your-app-client-id>` directly
- For GitHub Actions installer builds, set repository secret:
  - `ONEDRIVE_GRAPH_CLIENT_ID`
  - Workflow file: `.github/workflows/build-installer.yml`

## Notes

- The app currently generates deterministic local IDs for discovered files until Graph-backed OneDrive IDs are wired.
- After Graph metadata lookup for a photo, OneDrive IDs are upgraded from local pseudo IDs to Graph item IDs.
- Album records are virtual references (path + id/hash metadata), not duplicated image files.
