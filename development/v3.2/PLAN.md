# SysHealth Pro 3.2 — FreezeGuard and bilingual application

Status: design / implementation not started. Proposed version 3.2.0; no Store package version change in this planning commit.

## Branch isolation
- Public website and certified Community maintenance: develop/v3.1-beta (Pages /docs).
- New development: develop/v3.2-freezeguard-i18n, based on 7181d8a (gallery and certified 3.1.2 source baseline).
- Keep main and draft PR #1 unchanged; do not publish releases or submit Store updates from this track.
- Existing CI branch filters include develop/**. Before any new executable is produced, distinguish future preview builds and artifacts from certified 3.1.2, including a preview version and artifact labeling. Never upload an experimental MSIX to the Store. No production distribution until explicitly approved.
- Prefer feature-sized commits; localization foundation first, then recorder, incident classifier, UI, and tests. Do not add these experimental features to the live product website.

## Requirements
Both Community and Professional must support English and French, including FreezeGuard. Community remains standard-user, read-only in system operations, generative-AI-free and offline for core diagnostics. Professional's existing experimental AI remains separate. No automatic reboot, kill, driver reset, service or registry changes, security bypass or kernel driver. No paid dependency.

Acceptance requires bilingual end-to-end tests and actual Windows runtime testing, not just compilation. Do not simulate a physical hard hang on a user's daily-use computer.

## Implementation sequence
1. Stable language-independent diagnostic model and resource catalogs, language preference, tab/status/assessment translation. Migrate every user-visible string, report and prompt. See LOCALIZATION.md.
2. FreezeGuard core recorder and deterministic classifier, with fake providers/clock and crash-safe test fixtures. See FREEZEGUARD.md.
3. Bilingual FreezeGuard tab, guided recovery, incident list, local reports, retention and delete controls.
4. Test both editions, EN/FR, packaging resources and permissions, security, resource use, cancellation and recovery from a synthetic abruptly stopped recorder. Test real DPI; verify Store installation on a separate approved release cycle.
5. Consider optional separate watchdog/ETW only as a later explicitly approved design; evaluate Store policy and permissions separately.

## Launch remains a separate track
Website gallery is already committed and GitHub Pages deployment succeeded on 7181d8a. Screenshots show the earlier version and are labeled synthetic. Current Store 3.1.2.0 remains private. Public launch gates include installed signature evidence, actual DPI testing, user review of the draft PR and explicit Store visibility approval. FreezeGuard and translation are not prerequisites for publishing the existing release unless the maintainer decides otherwise.
