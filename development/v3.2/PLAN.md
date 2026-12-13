# SysHealth Pro 3.2 — FreezeGuard and bilingual application

Status: Phase 1, Phase 1B and Phase 2 core automated Windows validation passed on `develop/v3.2-freezeguard-i18n`. The Phase 2 code tested at `c32d2dc38c1f9dac7178344970b3b73176b971eb` built and passed the Community and Professional regression suites; its experimental unsigned preview MSIX passed manifest/resource inspection. The owner conditionally accepted Phase 1B as an automated engineering baseline at `70b1a0fc514ca9c5ae5cb68a32f2898ed39cda01`; this does not pass or waive the mandatory release gates for physical hardware, interactive accessibility, real DPI, French practitioner review, or signed installation validation. Phase 2 adds no dashboard or automated recovery. See `PHASE1-VALIDATION.md`, `PHASE1B-VALIDATION.md`, and `PHASE2-VALIDATION.md`. The preview is `3.2.0-preview.3` / package version `3.2.2.0`, with a separate preview MSIX identity; certified Community package defaults remain 3.1.2.0.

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

Phase 1 localization architecture and automated Windows build/package validation completed on `develop/v3.2-freezeguard-i18n`; interactive physical-device, accessibility, DPI and bilingual practitioner review remain release requirements. Phase 1B adds tested English/French CHKDSK parsing, allowlisted structured event analysis, preview data isolation, culture-consistency checks and expanded regression workflows. Phase 1B automated Windows validation passed on code commit `269b87e6a3eb7f4048557299f59c77784b5832f6`; its detailed report records the run links, 50 combined preview regression passes, 2 hosted-layout skips, package inspection, and untested release gates. The owner subsequently recorded conditional Phase 1B acceptance as an automated engineering baseline at `70b1a0fc514ca9c5ae5cb68a32f2898ed39cda01`; those release gates remain mandatory and unpassed. Phase 2 is now in progress on the same development branch.

## Phase status and gates

1. **Phase 1 — localization foundation:** automated Windows validation passed for both editions and preview packaging; interactive accessibility, real DPI, signed installation, and bilingual practitioner review are still untested.
2. **Phase 1B — diagnostic/localization hardening:** conditionally accepted as an automated engineering baseline at `70b1a0fc514ca9c5ae5cb68a32f2898ed39cda01`; keep the open release gates in `PHASE1B-VALIDATION.md` unpassed until their required human/device checks occur.
3. **Phase 2 — FreezeGuard core:** bounded recorder, versioned local journal, deterministic recovery, conservative evidence classification and synthetic fault-injection regressions are implemented. Automated Community/Professional Windows builds and preview package validation passed; boot identity, hardware, runtime and human acceptance limits remain open. No dashboard or automated recovery is included. See `PHASE2-VALIDATION.md` and `FREEZEGUARD.md`.
4. **Phase 3 — FreezeGuard UI and retention controls:** design the opt-in user workflow, incident presentation, explicit retention/deletion controls and localized reports. Coordinate or coalesce existing Monitor sampling before enabling both paths at once. Keep recovery guidance informational; do not automate process termination, repairs, restart or shutdown.
5. **Release acceptance:** verify both editions, cultures, data isolation, satellite resources and actual preview MSIX in Windows CI; separately complete physical hardware, interactive accessibility, real DPI, French practitioner review, and signed installation validation. CI artifacts are not release approval, and unsigned preview packages must not be installed.

## Launch remains a separate track
Website gallery is already committed and GitHub Pages deployment succeeded on 7181d8a. Screenshots show the earlier version and are labeled synthetic. Current Store 3.1.2.0 remains private. Public launch gates include installed signature evidence, actual DPI testing, user review of the draft PR and explicit Store visibility approval. FreezeGuard and translation are not prerequisites for publishing the existing release unless the maintainer decides otherwise.
