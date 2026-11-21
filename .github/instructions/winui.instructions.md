---
applyTo: "PhotoOneDrive.WinUI/**"
---

# WinUI Project Instructions — Photo OneDrive

These instructions apply to files under `PhotoOneDrive.WinUI/`.

## Responsibilities

- Provide user workflows for scanning, browsing, selecting, and album actions.
- Bridge Windows-specific interactions (folder picker, clipboard integration, shell open).
- Coordinate between UI and Core/Data services.

## Rules

- Keep long-running operations async; never block the UI thread during scans or DB calls.
- Maintain Explorer interoperability as a first-class behavior:
  - `Ctrl+C` should copy selected files for Explorer paste.
  - Preserve selection-based workflows.
- Keep status/error reporting user-visible and action-oriented.
- Avoid pushing UI framework details into Core/Data projects.
- Keep MVP behavior stable: folder filters, scan, album create/add, album photo display.
