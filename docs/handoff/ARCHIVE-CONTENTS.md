# Archive contents and exclusions

- app/: current self-contained Windows x64 build, browser bundle and runtime integrity manifest.
- src/: all current C# and readable browser source, project file and NuGet lockfile.
- tests/: unit/adapter/renderer, browser, HTTP, native layout and release fixtures; supervised hardware-session scripts remain clearly separate.
- tools/, vendor/, licenses/, .github/: bundling/installer helpers, JS dependency lockfiles, upstream protocol reference source/notices and CI.
- Root scripts and Markdown: build/package/setup/start/update/uninstall entry points, security/license/contribution documents and older workflow notes.
- classic-interface/: historical compiled classic assets. Active source is src/wwwroot/.
- recovery/.../wwwroot/: tracked historical website source/assets only, included for completeness. No historical executable is included. Do not run recovery assets as the current app.
- START-HERE.md, CLAUDE.md and docs/handoff/: migration instructions and current product/architecture/state notes.
- CHANGE-HISTORY.md: commit hashes, dates and subjects, without author identity or a Git object database. Initialize a new Git repository after extracting if desired.
- FILES.sha256: file-by-file SHA-256 inventory. snapshot-manifest.json: snapshot metadata and verification scope.

Excluded: live settings/installation records, phone/master credentials, local profiles, screenshots/network logs, personal workspace experiment files, dependency caches, bin/obj, .scratch directories, .git data and obsolete recovery executables. All tracked source/scripts/assets are included even when outside the normal distribution allowlist. Historical files contain duplicates by design; they are references, not a second active implementation.

The ZIP is for code/project migration. It does not transfer working credentials, auto-configure a new machine, certify hardware support, or install itself when uploaded to Claude.
