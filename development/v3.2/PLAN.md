# SysHealth Pro 3.2 — FreezeGuard and bilingual application

Status: Phase 1 automated Windows validation passed on the development branch. Phase 1B automated Windows build, regression, resource and preview MSIX validation also passed on `develop/v3.2-freezeguard-i18n`; practitioner, interactive accessibility, and physical-display acceptance remain open. See `PHASE1-VALIDATION.md` and `PHASE1B-VALIDATION.md`. The preview is `3.2.0-preview.2` with a separate preview MSIX identity/version; certified Community package defaults remain 3.1.2.0.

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

Phase 1 localization architecture and automated Windows build/package validation completed on `develop/v3.2-freezeguard-i18n`; interactive physical-device, accessibility, DPI and bilingual practitioner review remain acceptance requirements. Phase 1B adds tested English/French CHKDSK parsing, allowlisted structured event analysis, preview data isolation, culture-consistency checks and expanded regression workflows. Phase 1B automated Windows validation passed on code commit `269b87e6a3eb7f4048557299f59c77784b5832f6`; its detailed report records the run links, 50 combined preview regression passes, 2 hosted-layout skips, package inspection, and untested acceptance items. Phase 1B acceptance remains open for those remaining reviews. FreezeGuard is not implemented and must not start until Phase 1B acceptance is explicitly recorded.

## Phase status and gates

1. **Phase 1 — localization foundation:** automated Windows validation passed for both editions and preview packaging; interactive accessibility, real DPI, signed installation, and bilingual practitioner review are still untested.
2. **Phase 1B — diagnostic/localization hardening:** automated Community, Professional, localization, and preview MSIX checks passed; complete the open practitioner, accessibility, and physical-DPI acceptance items in `PHASE1B-VALIDATION.md` before Phase 1B is accepted.
3. **Phase 2 — FreezeGuard core:** not started. Use the fake event providers and clock described in `FREEZEGUARD.md`; first implement bounded incident recording and deterministic classification, then recovery UI and reports. Keep the feature opt-in and read-only, with no process termination, forced restart, service, driver, automatic repair or security bypass.
4. **Phase 3 — FreezeGuard UI and retention:** only after core validation and privacy review; include localization and preview/production data-path tests.
5. **Acceptance:** verify both editions, culture fallbacks, isolated data, satellite resources and actual preview MSIX in Windows CI; then complete interactive accessibility, long-label layout, physical DPI and French terminology review on an approved test machine. No installation or release is implied by CI artifact generation.

## Launch remains a separate track
Website gallery is already committed and GitHub Pages deployment succeeded on 7181d8a. Screenshots show the earlier version and are labeled synthetic. Current Store 3.1.2.0 remains private. Public launch gates include installed signature evidence, actual DPI testing, user review of the draft PR and explicit Store visibility approval. FreezeGuard and translation are not prerequisites for publishing the existing release unless the maintainer decides otherwise.
