# Release History

## Unreleased

### Features Added

- The table list is now the same as in Meta Scanner and View Driver: favorites and other tables in one list with group headers, table criteria (custom, system, activity, public, ...; only audit-enabled tables are ever listed), sort by display name or logical name, the logical name shown under each table, and a filter that also matches logical name, schema name and type code. Clicking a table still adds audit records of it. Your favorites are kept

### Other Changes

- Restyled the entity filter box: search icon, placeholder text, and a clear button inside the box that only shows while there is text. Esc clears the filter
- Filter boxes apply the filter once you stop typing (300 ms) instead of on every keystroke, so typing fast no longer lags; clearing still applies immediately

## 1.0.25353 (2025-12-19)

### Features Added

- Added status bar at bottom with count and total record count
- Improved Entity Audit loading.  Auditing is now loaded with inifite append scrolling instead of single bulk load

### Bugs Fixed

- Issue #1, sorting is now across all record and no longer grouped per entity.

### Other Changes

- Minor tweaks
- Limited Entity Audit to Audit Enabled Entities, "Default" Entity Audits(Created On and Last Modified On) are disabled for now

## 1.0.0 (2025-11-08)

Initial release
