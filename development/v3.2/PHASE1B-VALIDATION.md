# Phase 1B — Diagnostic and Localization Hardening

- Branch: `develop/v3.2-freezeguard-i18n`
- Baseline: `a094aaab59bd7193ac49f5f155309a1978dc038c`
- Preview identifier: product `3.2.0-preview.2`; preview MSIX identity `MaigaTechLab.SysHealthPro.Preview`, package version `3.2.1.0`
- Status: implementation prepared for Windows CI; update this report from the actual workflow results before Phase 1B acceptance.

## Architecture changes

`Engine.ParseCheck` now parses separate English and French formatted CHKDSK summaries, normalizes accents and supported Unicode space separators, and validates thousands groups independently of the current UI culture. It retains field-level evidence states and a report-level state (`Confirmed`, `Unknown`, `Incomplete`, `Ambiguous`, or `Unsupported`). Missing fields remain null/unknown; malformed or contradictory evidence is not normalized to zero or a clean result. Parsed evidence includes volume, summary/repair status, bitmap corrections, no-further-action text, file records, bad file records, orphan recovery, bad sectors, unused security descriptors, volume totals, stage 4/5 evidence, and completion wording. The application only reads the existing event message; it does not start CHKDSK or perform repairs.

`Engine.Events` now adds event version and an `EventAnalysis` summary built from `EventRecord.ToXml()`. XML input has a document-size limit, DTD processing disabled, no resolver, and provider/channel/event ID/version checks. The formatted `Message` is preserved separately and unchanged. Structured values are extracted by an explicit provider-specific allowlist; unrelated `EventData` values are not retained, and unvalidated `UserData` is left unsupported. No raw XML is put into the report.

`Assessment.Build` uses canonical provider/ID classifications and structured fields first. Only a small English/French message fallback remains for WHEA parity wording, bugcheck details, and WER display fields when structured data is absent. Such fallback rows receive `AssessmentClassificationSource=LocalizedMessageFallback` and `AssessmentClassificationState=Incomplete`. Unsupported event schemas remain unclassified or incomplete. Severity codes, metric names, event IDs, bugcheck codes, and history comparison values remain language-independent; `Localization.Present` localizes output only.

`Advanced.DataRoot` preserves the legacy unpackaged production root when not building a preview. Preview history, preferences, and the future `FreezeGuard` data path use `LocalAppData\MaigaTechLab\SysHealthPro\Preview-3.2\Community` or `...\Professional`. No migration, deletion, or production write occurs. Existing preference merge, mutex, atomic replace, and test path overrides remain in place.

## Diagnostic parser and classification inventory

| Evidence | Current rule | Structured fields retained | Bounds and unknown behavior |
|---|---|---|---|
| CHKDSK Wininit/CHKDSK report | English/French formatted-output parser; invariant numeric grouping | Parsed `CheckResult`, per-field state; original event `Message` retained | Only tested phrases/locales; unsupported language is `Unsupported`; incomplete/malformed values remain unknown/ambiguous |
| Kernel-Power / System / 41 | Provider + channel + ID; schema fields read only for versions 9/10 | `BugcheckCode`, `SleepInProgress`, nonzero `PowerButtonTimestamp` represented only as `PowerButtonSignal` | Bugcheck parameters and other XML fields are ignored. Code 0 does not establish a bugcheck or restart cause |
| WHEA-Logger / System / 18 or 19 | Provider + channel + ID; version 0 field fixture | `ErrorSource`, `ApicId` only | `ErrorType`, MCA values, `RawData`, and all other data are ignored. Numeric `ErrorType` is not decoded. Parity wording is a marked localized-message fallback |
| Windows Error Reporting / Application / 1001 | Provider + channel + ID; version 0 allowlist fixture | `EventName` only for `LiveKernelEvent`/`BlueScreen`, validated `P1`, GUID `ReportId` | These EventData names are an allowlisted fixture contract, not a claim that every Event 1001 provider/version has this schema. Unknown names/versions remain unsupported; account/path fields are ignored |
| Display / System / 4101 | Exact provider alias + channel + ID | Identity only | No unverified payload schema is consumed |
| NTFS / System / 55 or 98 | Exact provider alias + channel + ID | Identity only | Severity classification describes the historical event identity; message remains raw |
| disk / System / 7, 51, 153, 157 | Exact provider + channel + ID | Identity only | No event payload fields are harvested |
| StorPort / storahci / selected Intel miniport aliases / System / 129 | Allowlisted exact provider + channel + ID | Identity only | Provider-specific schemas are not interpreted |
| WER-SystemErrorReporting or BugCheck / System / 1001 | Exact provider + channel + ID | Identity classification; localized message fallback may identify a code | Code details are not inferred from unvalidated EventData names |
| EventLog / System / 6008 | Exact provider + channel + ID | Identity only | Confirms the event classification, not the cause of shutdown |

Event 41 is treated as an unexpected restart record rather than a causal diagnosis. Microsoft documents its decimal bugcheck field and explains that zero code/timestamp values can occur when Windows cannot record a cause; the parser retains the code but never treats zero as evidence of a clean shutdown. WHEA provider identity follows Microsoft’s WHEA event-log guidance; the allowlisted EventData names are fixture-checked and do not imply a universal WHEA schema. Storage event ID/provider guidance is scoped to the Microsoft troubleshooting article and the exact provider/ID pairs above.

References:

- [CHKDSK, French Microsoft Learn](https://learn.microsoft.com/fr-fr/windows-server/administration/windows-commands/chkdsk)
- [EventRecord.ToXml, Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.eventing.reader.eventrecord.toxml)
- [Kernel-Power Event 41 guidance, Microsoft Learn](https://learn.microsoft.com/en-us/troubleshoot/windows-client/performance/event-id-41-restart)
- [WHEA system event log guidance, Microsoft Learn](https://learn.microsoft.com/en-us/windows-hardware/drivers/whea/querying-the-system-event-log-for-hardware-error-events)
- [WHEA Event 18 sample used to construct a sanitized fixture, Microsoft Q&A](https://learn.microsoft.com/en-us/answers/questions/5559392/whea-logger-event-id-18-causing-unexpected-reboot) — community-provided sample; not treated as a normative schema
- [Storage event ID guidance, French Microsoft Learn](https://learn.microsoft.com/fr-fr/troubleshoot/windows-server/backup-and-storage/troubleshoot-data-corruption-and-disk-errors)
- [Unexpected shutdown / Event 6008 provider guidance, Microsoft Learn](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-unexpected-reboots-system-event-logs)
- [Display timeout detection and recovery, Microsoft Learn](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/timeout-detection-and-recovery)

## Synthetic fixtures

All fixtures are synthetic or sanitized and contain no real machine identity or collected diagnostics. They are under `tests/fixtures/phase1b/`:

- `chkdsk.en-US.txt`, `chkdsk.fr-FR.txt`: independent English/French summary and number-grouping examples.
- `chkdsk.incomplete.fr-FR.txt`, `chkdsk.ambiguous.en-US.txt`, `chkdsk.unsupported.txt`: missing, malformed/conflicting, and unsupported-language examples.
- `event-kernel-power-41.xml`, `event-whea-18.xml`, `event-wer-1001-livekernel.xml`: structured field allowlist fixtures, including synthetic decoy sensitive fields that must not be retained.
- `event-display-4101.xml`, `event-ntfs-55.xml`, `event-disk-153.xml`, `event-storahci-129.xml`, `event-bugcheck-1001.xml`, `event-eventlog-6008.xml`: provider/channel/ID identity fixtures.

## Changed files

Pending final inventory after the CI correction cycle. Expected source/workflow areas include:

- `src/Engine.cs`, `src/Assessment.cs`, `src/Advanced.cs`, `src/App.cs`, `src/Localization.cs`, `src/IntegrationTests.cs`, and `src/SysHealthPro.csproj`.
- `src/Resources/Strings.resx`, `src/Resources/Strings.fr.resx`.
- `.github/workflows/windows-build.yml`, `.github/workflows/store-package.yml`, `.github/workflows/v32-preview.yml`.
- `tests/fixtures/phase1b/*`, `development/v3.2/PLAN.md`, `development/v3.2/LOCALIZATION.md`, and this report.

## Test results

Local static checks so far: English/French catalog XML parses, both catalogs have 430 unique and matching keys, and `git diff --check` passes. Local C# build/test status is **BLOCKED** because the machine has a .NET 8 host but no installed .NET SDK; only legacy .NET Framework MSBuild is available, which cannot build this SDK-style project. No dependency was installed.

Windows workflow results are **PENDING** until the pushed commit runs:

| Check | Result | Details |
|---|---|---|
| Community build and regression modes | PENDING | Include CHKDSK, structured events, culture/export consistency, preview isolation, existing modes, and edition boundary |
| Professional build and regression modes | PENDING | Includes Community-shared modes plus existing `ai-unavailable` and `ai-protocol` tests |
| English/French key and placeholder parity | PENDING | Localization regression mode |
| French satellite in Community/Professional build output | PENDING | Existing workflow checks retained |
| French satellite in preview MSIX | PENDING | Preview packager inspects the actual archive |
| Preview identity/version/asInvoker and not-for-Store markers | PENDING | Preview package identity `.Preview`, package version `3.2.1.0`, `asInvoker`, and explicit experimental label |
| Production/preview data-root isolation | PENDING | Fixture-only temporary paths; no migration or data writes |
| `layout-simulated` / physical DPI / accessibility | PENDING / UNTESTED | Runner may clamp viewport; physical display and screen reader testing are not claimed |
| Physical hardware and real CHKDSK/event-log coverage | UNTESTED | Tests use synthetic fixtures; no repair or hardware stress was run |

After CI completes, replace every `PENDING` with `PASSED`, `FAILED`, `SKIPPED`, or `UNTESTED`, include run links, exact pass/skip/failure totals, compilation warning/error counts, artifact checks, and any correction commits.

## Privacy and security impact

The new event parser bounds XML size, prohibits DTDs/external resolution, and copies only explicit field allowlists. It does not preserve raw XML, WHEA MCI/raw data, WER attachment paths, account names, or arbitrary `UserData`. Raw formatted event messages remain in the report because they are existing diagnostic evidence and can contain OS-language strings. CHKDSK parsing reads saved event text only and does not launch the command. Preview persistence is separated from production and by edition; tests use unique runner temporary directories and share a folder only for intentional cross-process persistence pairs. No privilege elevation, service, driver, repair, termination, restart, AI endpoint change, Store install, or security-setting change is introduced.

## Localization and remaining limitations

- English and French summary forms are fixture-tested; actual Wininit output from all Windows builds/regions is not yet sampled. Less common wording remains unsupported and must remain unknown.
- French technical terminology, long-label layout, screen-reader names, keyboard-only navigation, actual DPI (100/125/150/200%), and real print output need practitioner/interactive review.
- Raw OS event messages, provider names, event IDs, error symbols, bugcheck names, WMI values, third-party update titles, and unsupported event payloads are intentionally not translated.
- WER 1001 has multiple providers and schema variants. Only the allowlisted application WER fixture pattern is interpreted; unknown versions/fields are not generalized.
- WHEA parity classification still uses a narrow English/French formatted-message fallback when structured fields cannot establish the sub-type. The report flags this result incomplete. `ErrorType` numeric values are not mapped.
- No runtime screenshots are captured by this report unless an interactive desktop run becomes available; no screenshot-based accessibility or DPI claim is made.
- GitHub artifact generation and MSIX inspection do not authorize installation, signing, Store submission, release publication, or merge.

## Recommended FreezeGuard sequence

1. Close Phase 1B automation and review the completed result table. Obtain the outstanding French practitioner, accessibility, and physical DPI acceptance separately.
2. Implement only the Phase 2 opt-in, bounded, local incident recorder with deterministic clock/provider abstractions and crash-safe tests described in `FREEZEGUARD.md`.
3. Add synthetic timeout/recovery cases without freezing or crashing a physical machine. Preserve read-only/standard-user behavior and preview-only data paths.
4. After core tests/privacy review, implement the bilingual incident list, recovery guidance, retention, delete consent, and local reports.
5. Re-run both edition workflows and inspect preview packages before any separate, explicitly approved signed deployment or Store cycle.
