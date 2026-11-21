---
applyTo: "PhotoOneDrive.Core/**"
---

# Core Project Instructions — Photo OneDrive

These instructions apply to files under `PhotoOneDrive.Core/`.

## Responsibilities

- `Models/` contains domain data contracts only.
- `Services/` contains service interfaces and shared contract types (event args, enums, results).

## Rules

- Keep `Core` free of WinUI-specific and SQLite-specific implementation dependencies.
- Preserve nullability and sane defaults on model properties.
- Keep public contract changes deliberate and backwards-aware: if you add a required contract member, update dependent interfaces/types coherently.
- Prefer strongly typed options/results (enums and dedicated classes) over magic strings.
- Keep cross-user semantics explicit where relevant (`OneDriveId`, shared-folder considerations, virtual album linking).
