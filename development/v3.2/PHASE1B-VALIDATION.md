# Phase 1B — Diagnostic and Localization Hardening

- Branch: `develop/v3.2-freezeguard-i18n`
- Baseline: `a094aaab59bd7193ac49f5f155309a1978dc038c`
- Preview identifier: product `3.2.0-preview.2`; preview MSIX identity `MaigaTechLab.SysHealthPro.Preview`, package version `3.2.1.0`
- Status: **automated Windows validation PASSED** for code commit `269b87e6a3eb7f4048557299f59c77784b5832f6`. Phase 1B acceptance remains open for French practitioner review, interactive accessibility, and physical-display validation. FreezeGuard is not implemented.

## Architecture changes

`Engine.ParseCheck` now parses separate English and French formatted CHKDSK summaries, normalizes accents, French `œ`/`æ` ligatures and supported Unicode space separators, and validates thousands groups independently of the current UI culture. It retains field-level evidence states and a report-level state (`Confirmed`, `Unknown`, `Incomplete`, `Ambiguous`, or `Unsupported`). Missing fields remain null/unknown; malformed or contradictory evidence is not normalized to zero or a clean result. Parsed evidence includes volume, summary/repair status, bitmap corrections, no-further-action text, file records, bad file records, orphan recovery, bad sectors, unused security descriptors, volume totals, stage 4/5 evidence, and completion wording. The application only reads the existing event message; it does not start CHKDSK or perform repairs.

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

The Phase 1B diff from baseline `a094aaab59bd7193ac49f5f155309a1978dc038c` contains 29 files:

- Workflows: `.github/workflows/store-package.yml`, `.github/workflows/v32-preview.yml`, `.github/workflows/windows-build.yml`.
- Documentation: `development/v3.2/LOCALIZATION.md`, `development/v3.2/PHASE1B-VALIDATION.md`, `development/v3.2/PLAN.md`.
- Application: `src/Advanced.cs`, `src/App.cs`, `src/Assessment.cs`, `src/Engine.cs`, `src/IntegrationTests.cs`, `src/Localization.cs`, `src/SysHealthPro.csproj`, `src/Resources/Strings.resx`, `src/Resources/Strings.fr.resx`.
- Synthetic CHKDSK fixtures: `tests/fixtures/phase1b/chkdsk.ambiguous.en-US.txt`, `chkdsk.en-US.txt`, `chkdsk.fr-FR.txt`, `chkdsk.incomplete.fr-FR.txt`, `chkdsk.unsupported.txt`.
- Synthetic structured event fixtures: `tests/fixtures/phase1b/event-bugcheck-1001.xml`, `event-disk-153.xml`, `event-display-4101.xml`, `event-eventlog-6008.xml`, `event-kernel-power-41.xml`, `event-ntfs-55.xml`, `event-storahci-129.xml`, `event-wer-1001-livekernel.xml`, `event-whea-18.xml`.

## Test results

### Final Windows Actions results

The final source-validation commit was `269b87e6a3eb7f4048557299f59c77784b5832f6`. All three final runs succeeded:

| Workflow | Result | Observed totals and build output |
|---|---|---|
| [Windows build and parser tests — run 49066835489](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49066835489) | **PASSED** | Professional build; 26 regression modes passed, `layout-simulated` skipped; 0 compiler warnings and 0 errors. French satellite found in build output. |
| [Community MSIX build — run 49066835543](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49066835543) | **PASSED** | Community build; 24 regression modes passed, `layout-simulated` skipped; 0 compiler warnings and 0 errors. French satellite found in build output. |
| [SysHealth Pro 3.2 bilingual preview — run 49066835533](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49066835533) | **PASSED** | Built both editions; Community 24 modes passed / 1 skipped, Professional 26 passed / 1 skipped (50 passed, 2 skipped total); both builds had 0 compiler warnings and 0 errors. |

Final CI failures: **none**. Earlier validation attempts did fail and were corrected on this branch before the successful runs: build/API and local-name errors, lost self-test failure detail, CHKDSK cleanup-prefixed/grouped-number parsing, WHEA parity classification precedence, and French ligature normalization. The final reruns above include those corrections. GitHub Actions emitted a runner-level Node.js 20 deprecation advisory for the pinned `checkout@v4`, `upload-artifact@v4`, and `setup-msbuild@v2` actions; it was not a compiler warning or test failure.

### Feature checks

| Check | Result | Evidence |
|---|---|---|
| Resource key/value and placeholder parity | **PASSED** | Shared English/French catalogs (430 keys) passed parity; the Professional build also checked 19 Professional-only keys and placeholders. Four culture fallbacks (`en-US`, `en-CA`, `fr-CA`, `fr-FR`) passed in the edition regression suites. |
| English/French CHKDSK and regional grouping | **PASSED** | Synthetic independent fixtures validated confirmed fields, volume/status, bitmap/orphan/record/sector/surface evidence, grouping, and unknown/ambiguous/incomplete/unsupported cases. No repair was run. |
| Structured event XML classification | **PASSED** | Kernel-Power, WHEA, WER, display, and NTFS fixtures passed; missing, duplicate, malformed, DTD, unexpected-version, mismatched metadata, range-check, and privacy-allowlist cases passed. |
| Culture-independent assessments and exports | **PASSED** | English/French canonical assessment and severity parity, APIC and bugcheck facts, history comparison across language changes, localized TXT/CSV/HTML, and unchanged JSON compatibility passed. |
| Preview data isolation and language persistence | **PASSED** | Temporary-directory Community/Professional/production path separation, repeated language selection, preference merge, cross-process persistence, and no migration/overwrite checks passed. |
| Community edition boundary | **PASSED** | Community regression verified no Professional resources, inference methods, or Ollama endpoint/UI markers in executable and French satellite. |
| Professional functionality | **PASSED** | Ten-tab/inference boundary plus `ai-unavailable` and `ai-protocol` synthetic regression modes passed; no paid or external translation service was added. |
| French resource in actual preview MSIX | **PASSED** | Packager inspected the generated archive and found `fr/SysHealthPro.resources.dll`; it also verified the packed manifest and package metadata. |
| Preview MSIX identity, labels, execution level | **PASSED** | Generated package uses `MaigaTechLab.SysHealthPro.Preview`, publisher `CN=D373EB93-8F4C-4B1A-9507-24B8241828F7`, x64, version `3.2.1.0`, four declared locales, and experimental “not approved for Store submission” branding. The packaged executable manifest was extracted with Windows SDK `mt.exe` and checked for `asInvoker` / `uiAccess=false`. It was not installed. |
| MSIX and artifact separation from certified 3.1.2.0 | **PASSED** | The preview build requires a `.Preview` identity and rejects version `3.1.2.0`; actual package filename is `SysHealthPro-v3.2-community-x64-UNSIGNED-preview.msix`. The combined artifact is [UNSIGNED development preview](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49066835533/artifacts/16655419605); the Professional files are in the [Professional preview artifact](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49066835489/artifacts/16655774753). Neither artifact was installed or submitted. |
| Synthetic PDF/export and report safety | **PASSED** | Existing Edge renderer produced a synthetic two-page PDF with valid signature/EOF; localized HTML/TXT/CSV output and JSON compatibility passed. No real diagnostics were included. |
| Full simulated layout | **SKIPPED** | Hosted desktop clamped at least one simulated viewport. Other viewport assertions and standard/elevated status binding completed, but this does not establish real DPI behavior. |
| Local machine compile | **UNTESTED LOCALLY / BLOCKED** | `dotnet --list-sdks` returned no SDK (the host had runtimes only); no Visual Studio MSBuild installation was found. The only local MSBuild was `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe`, which cannot build this SDK-style project. No dependency was installed. Windows CI located Visual Studio 2022 Enterprise / MSBuild 17.14.60 and compiled both editions successfully. |
| Physical DPI, interactive accessibility, French practitioner review, real-world CHKDSK language variants and physical hardware | **UNTESTED** | No interactive desktop review or physical hardware run was performed. CI live scan exercised the hosted Windows runner only. |

The final report and plan update are documentation-only changes made after the tested source commit; no program files changed after the successful workflows.

## Privacy and security impact

The new event parser bounds XML size, prohibits DTDs/external resolution, and copies only explicit field allowlists. It does not preserve raw XML, WHEA MCI/raw data, WER attachment paths, account names, or arbitrary `UserData`. Raw formatted event messages remain in the report because they are existing diagnostic evidence and can contain OS-language strings. CHKDSK parsing reads saved event text only and does not launch the command. Preview persistence is separated from production and by edition; tests use unique runner temporary directories and share a folder only for intentional cross-process persistence pairs. No privilege elevation, service, driver, repair, termination, restart, AI endpoint change, Store install, or security-setting change is introduced.

## Localization and remaining limitations

- English and French summary forms are fixture-tested; actual Wininit output from all Windows builds/regions is not yet sampled. Less common wording remains unsupported and must remain unknown.
- French technical terminology, long-label layout, screen-reader names, keyboard-only navigation, actual DPI (100/125/150/200%), and real print output need practitioner/interactive review.
- Unicode fallback now folds common French `œ`/`æ` ligatures in parser/classifier text; this is not a general transliteration engine, and other untested language variants remain unsupported.
- Raw OS event messages, provider names, event IDs, error symbols, bugcheck names, WMI values, third-party update titles, and unsupported event payloads are intentionally not translated.
- WER 1001 has multiple providers and schema variants. Only the allowlisted application WER fixture pattern is interpreted; unknown versions/fields are not generalized.
- WHEA parity classification still uses a narrow English/French formatted-message fallback when structured fields cannot establish the sub-type. The report flags this result incomplete. `ErrorType` numeric values are not mapped.
- No runtime screenshots are included: validation used hosted Windows runners without an interactive desktop review surface. No screenshot-based accessibility or DPI claim is made.
- GitHub artifact generation and MSIX inspection do not authorize installation, signing, Store submission, release publication, or merge.

## Recommended FreezeGuard sequence

1. Close Phase 1B automation and review the completed result table. Obtain the outstanding French practitioner, accessibility, and physical DPI acceptance separately.
2. Implement only the Phase 2 opt-in, bounded, local incident recorder with deterministic clock/provider abstractions and crash-safe tests described in `FREEZEGUARD.md`.
3. Add synthetic timeout/recovery cases without freezing or crashing a physical machine. Preserve read-only/standard-user behavior and preview-only data paths.
4. After core tests/privacy review, implement the bilingual incident list, recovery guidance, retention, delete consent, and local reports.
5. Re-run both edition workflows and inspect preview packages before any separate, explicitly approved signed deployment or Store cycle.
