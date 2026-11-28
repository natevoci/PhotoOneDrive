# Photo OneDrive TODO

This list reflects the **current direction**: Graph-first folder/photo source, mandatory sign-in UX, and OneDrive-style river gallery behavior.

## 1) Auth-first app flow (P0)

- [ ] Remove all pre-auth interactions: disable/lock gallery, albums, scan/actions until authenticated.
- [ ] On app launch, if no valid session, start sign-in flow immediately.
- [ ] Replace top-right **Sign In** button with profile/avatar icon and flyout card (OneDrive-style account card).
- [ ] Add profile card actions: sign out, switch account, view account link.
- [ ] Add auth-state tests for startup gating behavior.

## 2) Graph-first source model (P0)

- [ ] Remove **OneDrive Root Path** setting and all manual root-path dependencies from primary flow.
- [ ] Remove **Included Folders** setting and local-folder source as primary ingest path.
- [ ] Implement Graph-driven folder inventory (owned + shared) with persistent OneDrive folder IDs.
- [ ] Implement Graph-driven photo inventory with OneDrive file IDs as canonical IDs.
- [ ] Keep local path as an optional cache/interop field only (never canonical identity).
- [ ] Load image bytes/thumbnails from local OneDrive-synced files by default (network fallback only when needed).

## 3) River gallery control (P0/P1)

- [ ] Replace current list layout with custom river layout:
  - fixed row height
  - variable tile widths by aspect ratio
  - as many photos per row as width allows
- [ ] Remove inline tile text from gallery items (filename/path/shared badges).
- [ ] Add date separators between rows only when date changes from previous row, or date changes within the row.
- [ ] Ensure virtualization/recycling for multi-year libraries (no eager materialization).
- [ ] Add targeted performance tests/profiling checks for memory and scroll smoothness.

## 4) Date navigation controls (P1)

- [ ] Add quick-jump controls above gallery:
  - prev/next day
  - prev/next month
  - prev/next year
  - date picker
- [ ] Implement indexed date navigation to scroll directly to nearest date anchor.

## 5) UX polish request items (P1)

- [ ] Make bottom status text selectable/copyable.
- [ ] Align profile card and header styling with mood-board references.

## 6) Client ID build configuration (P0)

- [x] Keep client ID as compile-time setting (not UI-editable).
- [x] Support local builds by documented local MSBuild property source (for example user-local `app.settings`, `Directory.Build.props`, or env var).
- [x] Keep GitHub Actions installer workflow using repository secret injection.
- [x] Add startup validation + clear error message when client ID is missing in build.

## 7) Existing longer-horizon items (P2+)

- [ ] Validate GUID consistency across original/shared surfaces and finalize mapping strategy.
- [ ] Expand Graph metadata facets (tags/people/location parity and filters).
- [ ] Improve shared ownership/shortcut semantics beyond local heuristics.
- [ ] Complete multi-user sync conflict resolution and audit attribution.
- [ ] Improve visual design to more closely match final mood-board styling.
