**Version 2.1.1**

- Updated the Lua guidelines and examples. Removed redundant template tooltips and kept logging behind the debug switch.
- Detect pretranslated tooltips and combo items and flag localized bind names set only at load time.
- Resolve unambiguous module references stored in tables and used by callbacks.
- Clarify when to compare menu paths and how to refresh bind names.

**Version 2.1.0**

- Split the guides, base API and extended references into separate folders. Added 2,582 functions and methods from kq7v/Umbrella-API after removing overlaps.
- Exact lookups keep overloads and respect case. The search command supports filtering by source and limiting results.
- The checker recognizes nested modules, receivers, object types and deprecated calls. Verify extension availability in the target build.

**Version 2.0.0**

- `locate` and `doctor` discover Umbrella by its directory layout. Select a specific installation with `--root`.
- `new --storage` opens a dedicated `db` subtree for persistent data. The checker flags legacy Config calls. Existing saves remain unchanged.
- `check` supports strict exit codes, source excerpts and JSON. It checks more callback forms, API aliases, widget methods, format strings, and menu paths.
- Preview a migration with `--dry-run` and preserve the original with `--backup`. Conflicting keys and ambiguous edits stop the migration.
- Language updates no longer restore replaced tooltips or combo items. Log filtering uses the latest reload and supports Unicode tags.
- `syntax` and `syntax-batch` now exit with code 1 on parse errors. Strict builds run package and CLI checks.
