# Phase 4 Acceptance Preparation

## Status and baseline

This phase prepares acceptance evidence and operator materials. SysHealth Pro 3.2 is treated as feature-complete; this change adds no application behavior and does not authorize a production release or Store submission.

| Baseline | Verified value |
|---|---|
| Branch | `develop/v3.2-freezeguard-i18n` |
| Application code baseline | `24b3eb54495aa02923dbeeb358958fd181f6767b` |
| Documentation baseline at start | `49707e673d5d891687ca4a6bb2e63c26646f3a04` |
| Worktree at start | Clean |
| Automated source validation | Three Windows Actions runs completed successfully; see below |
| Acceptance status | Automated engineering baseline only; release gates remain open |

The existing run results were checked against GitHub Actions for source commit `24b3eb5`:

- [Windows build and parser tests, run 49146352614](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352614): succeeded.
- [Community MSIX build workflow, run 49146352577](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352577): succeeded as a regression workflow; its package-creation step was intentionally skipped by the development-branch guard.
- [SysHealth Pro 3.2 bilingual preview, run 49146352621](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352621): succeeded; Community and Professional builds, regression loops and experimental unsigned preview package inspection completed.

Each edition build reported zero warnings and zero errors. Community had 28 passing modes and no failed modes; Professional had 30 passing modes and no failed modes, including Professional-only Ollama modes. `layout-simulated` was skipped in each edition because the hosted desktop clamped the requested viewport. French satellites were present in both build outputs and in the inspected experimental MSIX. The preview package used identity `MaigaTechLab.SysHealthPro.Preview`, x64, package version `3.2.5.0`, and explicit experimental/not-for-Store labels. It was unsigned and was not installed. These are code and package-inspection results; the documentation-only baseline has no new application CI result unless a workflow runs for this change.

## Feature-complete release inventory

The validated candidate contains:

| Area | Release inventory |
|---|---|
| Diagnostic application | Existing read-only Windows checks, history, comparisons, diagnostic reports and existing Professional features |
| Localization | English and French resource catalogs, language preference, en-US/en-CA/fr-CA/fr-FR presentation, localized reports and parity/fallback regressions |
| Diagnostic evidence | Bilingual CHKDSK output parsing; structured, language-independent Windows event classification; raw evidence and uncertainty retained |
| Community boundary | Standard-user Community build; Professional-only resources and Ollama code excluded |
| Professional boundary | Existing Professional features retained; Ollama remains optional/local and is exercised by its regression modes |
| FreezeGuard | Opt-in local flight recorder, bounded rolling segments, recovery analysis, shared sampling, bilingual WPF tab, consent, manual observations, safe local reports and explicit storage management |
| Package candidate | Experimental, unsigned Community MSIX with a distinct Preview identity/version and French satellite; never installed and not approved for submission |
| Release material | Phase 1 through Phase 3C validation reports, physical test procedure and proposed acceptance criteria |

No additional user-facing feature is planned in Phase 4. Any newly discovered release defect should be recorded separately from a test that has not yet been performed.

## Defects versus untested gates

### Demonstrated defects

No reproducible defect remains from the final Phase 3C automated runs. Three earlier regressions were observed and fixed before the final green source baseline: a WPF dispatcher ownership error in the performance harness, an accelerated retention-index capacity failure, and stale preview version assertions. Their corrections and final rerun evidence are listed in `PHASE3C-VALIDATION.md`.

This statement is limited to the exercised regression modes. It is not a claim that all device, provider, localization, accessibility or installation defects have been ruled out.

### Known engineering limits and risks

- The best-effort Kernel-General event 12 boot marker can be absent, reused or lost after log reset/rollover; it is not a guaranteed unique boot identity.
- A bounded retention ledger can stop recording explicitly after pathological churn or when protected/corrupt data consumes available capacity. Long-duration physical behavior has not been measured.
- The application cannot guarantee user-mode evidence during a hard system hang, sudden power loss or a provider that ignores cancellation.
- Optional GPU, SSD, power and event sources vary by Windows build and hardware. Hosted runner availability is not representative-device coverage.
- The existing hosted profiles are short engineering signals; the 1,246.8 B/s storage estimate and 11.68-hour capacity extrapolation are not long-run measurements.

### Untested release acceptance

- 30-minute, 2-hour, 8-hour and 24-hour physical-device performance and recording runs, including same-device idle comparisons.
- Device-specific provider availability, low-resource hardware, sleep, hibernation, Fast Startup and normal boot behavior.
- Human French practitioner review in Canadian and European French.
- Interactive Narrator, screen reader, keyboard-only, focus order and automation-name behavior.
- Actual 100%, 125%, 150% and 200% scaling and long-label layout.
- Installation, signature/trust, launch, data isolation and removal with an approved Microsoft Store-signed package.
- Owner approval of performance limits and final release disposition.

## Acceptance toolkit

`tools/Measure-SysHealthAcceptance.ps1` is a PowerShell 5.1-compatible, read-only measurement helper. It observes an already-running process and an explicitly supplied recorder directory; it never starts, stops, restarts or terminates the application. It records process CPU time, CPU-time deltas, private bytes, working set, process I/O counters, elapsed UTC time, recorder directory direct-file size and segment count, observed checkpoint timestamps, limited provider coverage, and optional package identity/version/signature evidence to CSV. It checks process start time between samples and stops if the PID is reused for a different process instance.

The script does not collect process names, executable paths, credentials, document contents, raw event messages/XML, usernames or device serial numbers. It reads at most the last 64 KiB of the newest segment and emits only canonical provider state codes and timestamps. Recorder size includes safe direct files only; a reparse point is rejected and nested directories are reported as not scanned. `ElapsedSeconds` uses a monotonic stopwatch; `WallClockElapsedSeconds` is UTC-based and can diverge after a clock adjustment or sleep. A checkpoint or status observed in a file is evidence of the file contents, not independent proof that the device honored a hardware cache flush. An unavailable process counter is blank/unknown, never zero.

Process I/O counters are queried through the read-only `Win32_Process` CIM provider and exclude work performed in provider processes such as `WmiPrvSE.exe`, Event Log, DWM and other Windows components; the CIM query itself adds observer/provider overhead. Per-provider execution counts are not exposed by the production UI/journal to a read-only external script and are therefore **unavailable** in this toolkit. Process counters do not equal physical disk throughput and do not attribute kernel work reliably. `Get-Process` sampling and recorder directory scans add observer overhead. The script's provider coverage is a bounded view of the newest segment and may be unknown when the current sample has rotated out of the tail. It does not replace the application's status display or a human integrity review.

The template profiles are `IdleBaseline` (30 minutes), `Recording30m`, `Recording2h`, `Recording8h`, `Recording24h`, `MonitorAndRecording` (2 hours), `NearCapacity` and `RepeatedSessions`. The script only labels the profile; it does not create near-capacity conditions or coordinate repeated sessions. Repeated sessions must be measured as separate CSV runs with their own IDs, and the operator must handle app lifecycle manually. Usage examples and measurement limitations are in `PHYSICAL-TEST-PROCEDURE.md` and `ACCEPTANCE-TEST-MATRIX.md`. All physical outcomes start as **Untested**.

## Private Store preview preparation

The owner has supplied a Partner Center screenshot confirming the separate SysHealth Pro Preview identity. The package version 3.2.6.0 and x64 architecture are proposed packaging choices; the private audience and tester group remain unverified. The three packaging configurations, isolated data root, exact manifest identity and guarded workflow are documented in STORE-PRIVATE-PREVIEW.md and PHASE4B-VALIDATION.md.

The private-store-preview GitHub environment is not configured, so its required-reviewer protection cannot be verified. The guarded workflow remains dormant because no request marker exists. No official private candidate has been generated, submitted, certified, Store-signed or installed.
 ## Acceptance documents and exact owner steps

- `ACCEPTANCE-TEST-MATRIX.md` records automated evidence and provides physical profile rows with same-device baselines and explicit outcomes.
- `PHYSICAL-TEST-PROCEDURE.md` describes safe device sessions and measurement checkpoints.
- `FRENCH-REVIEW.md` and `FRENCH-REVIEW-INVENTORY.csv` contain the complete current bilingual review inventory. Human approval is pending for every row.
- `ACCESSIBILITY-CHECKLIST.md` is the step-by-step interactive procedure. No screen-reader or real-DPI pass is claimed.
- `STORE-PRIVATE-PREVIEW.md` has the Partner Center identity mapping and future private-preview packaging guard.

The release owner must verify the private audience and tester group in Partner Center; create and protect the private-store-preview GitHub environment with an owner-approved required reviewer, self-review prevented and administrator bypass disabled, then set the documented owner attestation variable; request and review the guarded unsigned candidate; separately authorize any Store submission; obtain a certified Store-signed package; and complete the device, language, accessibility and performance acceptance matrices before release disposition.

## Changed file inventory

| File | Change |
|---|---|
| `development/v3.2/PHASE4-PREPARATION.md` | Baseline, CI, inventory, defect/gate disposition, toolkit and release-owner handoff |
| `development/v3.2/STORE-PRIVATE-PREVIEW.md` | Separate Store product, Partner Center identity mapping, fail-closed workflow design, isolation and verification commands |
| `development/v3.2/ACCEPTANCE-TEST-MATRIX.md` | Existing automated evidence and physical, performance, localization, security and package acceptance rows |
| `development/v3.2/FRENCH-REVIEW.md` | Practitioner review method, terminology risks and unapproved suggestions |
| `development/v3.2/FRENCH-REVIEW-INVENTORY.csv` | Complete 679-row English/French resource review inventory; all entries pending human review |
| `development/v3.2/ACCESSIBILITY-CHECKLIST.md` | Narrator, keyboard, focus, UI Automation names, four display scales, standard-user and install/removal steps |
| `development/v3.2/tools/Measure-SysHealthAcceptance.ps1` | PowerShell 5.1-compatible read-only measurement helper with explicit CSV output |
| `development/v3.2/PLAN.md` | Phase 3C conditional automated acceptance and Phase 4 preparation status |
| `development/v3.2/FREEZEGUARD.md` | Phase 3C status reconciliation; actual CI is not pending |
| `development/v3.2/PHASE3C-VALIDATION.md` | Reconciles stale CI status and next-phase wording against actual run records |
| `development/v3.2/RELEASE-ACCEPTANCE.md` | Reflects automated Phase 3C baseline and open Phase 4 release gates |
| `development/v3.2/PHYSICAL-TEST-PROCEDURE.md` | Documents toolkit usage, observer limits and unavailable external provider invocation counts |

## Privacy and security impact

This preparation adds a read-only measurement helper, isolated synthetic tests, packaging validation and a guarded artifact workflow. Toolkit CSV output is explicitly caller-selected and rejected under application data roots, the recorder directory and preference/history filenames; reparse points are rejected. The test scripts write only temporary synthetic files and remove them. The private workflow cannot run until environment approval and only uploads a clearly labeled unsigned candidate artifact. No diagnostic event logs, credentials or production preferences/history were collected or changed. No certificate was created or installed, no MSIX was generated or installed, and no physical performance run was made.

## Outcome

Phase 4 acceptance preparation is complete when the validation report, matrices, checklist, inventory and toolkit are reviewed and committed to `develop/v3.2-freezeguard-i18n`. It does not close the outstanding human, physical-device, performance-approval, signed-installation or release-owner gates.
