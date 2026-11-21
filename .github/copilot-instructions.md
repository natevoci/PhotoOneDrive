# GitHub Copilot Instructions — Photo OneDrive

Project-wide instructions for generating and modifying code in this repository.
Scoped instructions for specific areas are in `.github/instructions/`.

---

## Project Overview

Photo OneDrive is a Windows desktop app prototype that combines:
- local OneDrive-synced photo browsing,
- File Explorer interop (copy/paste now, drag/drop later),
- custom virtual album management backed by SQLite.

### Solution Structure

```
PhotoOneDrive.sln
├── PhotoOneDrive.Core/
│   ├── Models/      # Domain models (Photo, Album, metadata, account, folder)
│   └── Services/    # Service contracts/interfaces
├── PhotoOneDrive.Data/
│   ├── IAlbumDatabase.cs
│   ├── AlbumDatabaseSchema.cs
│   └── SqliteAlbumDatabase.cs
└── PhotoOneDrive.WinUI/
    ├── MainWindow.xaml(.cs)      # MVP shell and workflows
    └── Services/                 # WinUI-side local discovery / clipboard integration
```

### Current Technology

- C# / .NET 8
- WPF desktop shell (project name remains `PhotoOneDrive.WinUI`)
- SQLite (`System.Data.SQLite`)
- CommunityToolkit.Mvvm available in the app project (but keep architecture explicit and simple)

---

## Changelog Maintenance

**After every code change, update `changelog.md`.**

- Add an entry under the current date (`YYYY-MM-DD`) at the top of the **Feature History** section.
- Use format: `**feat/fix/refactor: Short description**` and include concise bullet details.
- Do not skip this step; changelog maintenance is required work.

---

## Self-Improving Instructions

When follow-up feedback contains phrases like:
- "you forgot to …"
- "always do …" / "always use …"
- "never do …" / "never use …"
- "remember to …"
- "make sure you …"

Treat it as a durable lesson. After applying the correction:
1. Identify the most relevant `.github/instructions/*.instructions.md` file.
2. Add a concise rule/note so the mistake is not repeated.
3. If no scoped file fits, add the rule to this root instructions file.

Keep instructions concise and maintainable; prefer references to real source files over large embedded examples.

---

## Architecture Rules

- Keep domain types and service contracts in `PhotoOneDrive.Core`.
- Keep persistence implementation and SQL schema in `PhotoOneDrive.Data`.
- Keep UI workflow orchestration and Windows-specific UI behavior in `PhotoOneDrive.WinUI`.
- Avoid moving Windows UI dependencies into `Core` or `Data`.

## Data and Album Model Rules

- Albums are virtual references only (do not duplicate photo files).
- Photo identity should remain centered on `OneDriveId` semantics; local-path fallbacks are acceptable only as temporary MVP behavior.
- Schema updates must be made in `AlbumDatabaseSchema` and reflected in `SqliteAlbumDatabase`.

## Service Contract Rules

- Keep async APIs cancellable (default `CancellationToken`).
- Prefer typed enums over free-form strings in public contracts.
- Keep interfaces implementation-agnostic; implementation details belong in `Data`/`WinUI`.

## WinUI / UX Rules

- Preserve keyboard-driven Explorer interop (`Ctrl+C` for selected photos).
- Keep folder filtering and album operations responsive; avoid blocking UI thread for scans or DB calls.
- Prefer clear status messages for user actions/failures.

## Build and Validation

- Validate `PhotoOneDrive.Core`, `PhotoOneDrive.Data`, and desktop UI project with `dotnet build`.
- Keep build/run/publish guidance in `README.md` aligned with the current project stack.

---

## Scoped Instructions

| File | Applies to |
|------|------------|
| [core.instructions.md](instructions/core.instructions.md) | `PhotoOneDrive.Core/**` |
| [data.instructions.md](instructions/data.instructions.md) | `PhotoOneDrive.Data/**` |
| [winui.instructions.md](instructions/winui.instructions.md) | `PhotoOneDrive.WinUI/**` |
