# Phase 2 — FreezeGuard core and persistent flight recorder

Status: automated Windows validation passed on the Phase 2 code commit `c32d2dc38c1f9dac7178344970b3b73176b971eb` on `develop/v3.2-freezeguard-i18n`; the strengthened Professional artifact label was then verified by successful Windows run 32 on follow-up commit `fae0237102d42af6f0b76b67a5a17f5011f668bb`. No dashboard, user recovery workflow, automatic repair or automated recovery is included. Phase 1B is conditionally accepted as an automated engineering baseline at `70b1a0fc514ca9c5ae5cb68a32f2898ed39cda01`. Physical hardware, interactive accessibility, real DPI, French practitioner review and signed installation remain unpassed mandatory release gates.

## Architecture implemented

`FreezeGuardRecorder` owns only the recording lifecycle and bounded worker coordination. Interfaces separate clock, read-only providers, WPF dispatcher probe, boot identity, power transitions and journal/factory. `FreezeGuardRecorderFactory` supplies the Windows providers and `Advanced.FreezeGuardDataPath`; it does not create a UI or start recording. `Enabled` is false by default. The power notification listener is constructed only for an explicitly enabled factory configuration.

The heartbeat loop is independent of WPF and persistence. It schedules one task per provider, enforces one active request per provider key across recorder restarts plus a shared 16-slot ceiling, times out slow providers without assuming cancellation interrupts a Windows API, and reports explicit Unknown/Unavailable/TimedOut/Partial states. A dispatcher probe keeps only one pending dispatcher operation. Recorder health, UI probe state, provider state and power-transition coverage are separate evidence. Power notifications subscribe only while an enabled recording session is active. Recorder instances can begin a fresh session after a clean stop, resetting the per-session sequence and status. The current Monitor UI is not active at the same time as this core because Phase 2 adds no start control; Phase 3 must share or coalesce duplicate CPU/memory/temperature sampling before both pathways can be exposed together.

Windows boot identity deliberately remains `Unknown`: the implementation does not treat a wall-clock/uptime estimate as a stable boot ID. The classifier requires an explicitly stable identity source and monotonic recovery timing before making same-boot or restart inferences. Thus those classifications remain unavailable with the current default Windows boot provider. This is conservative and is an identified follow-up, not a passed hardware capability.

## Segment schema and durability

The version-1 JSON Lines format uses bounded `fg-v1-{UTC}-{session-guid}-{segment-number}.fgs` files below a leaf directory named `FreezeGuard`. Each segment starts with a header that records the previous segment's final sequence, allowing recovery to detect dropped sequence numbers and missing earlier segments. The record model carries schema and record type, session ID, boot ID/source, strictly increasing sequence, UTC timestamp, monotonic ticks/frequency, gap ticks, sample validity, recorder state, provider coverage/states, allowlisted metric values, and bounded event metadata. Record types are `SessionStart`, `Heartbeat`, `TelemetrySample`, `EventEvidence`, `Suspend`, `Resume`, `SessionStop`, and `DurabilityCheckpoint`.

Defaults are engineering targets, not measured guarantees: 2-second heartbeat, 5-second resource sample, 5-second durable checkpoint, 24-hour retention, 50 MiB total storage, 1 MiB per segment, at most 64 segment files, 16 KiB per record and a 64-item write queue. Values are constrained by options validation. The dedicated writer uses append-only `CreateNew` segments, `Flush(true)` before the durability marker and again after it. `LastAttemptedSequence`, `LastWrittenSequence` and `LastDurableSequence` are separate status values. Recovery preserves parsed records and reports the durable sequence; the classifier and `LastPersistedSample` only treat records covered by a valid checkpoint as persisted. Unterminated final records recover the valid durable prefix and mark coverage truncated. Malformed or unsupported segments are retained and reported rather than overwritten or silently deleted.

The writer lock is a `FileShare.None` file in the exact recorder directory. Path checks reject unexpected root leaves, reparse points and non-owned deletion paths. Retention only removes valid, complete, expired segments matching the recorder's filename pattern and scans for expired files on startup or when capacity is pressured, not on every append. Recovery reads no more than the configured file and byte caps and selects bounded newest candidate segments; dropped or malformed evidence is reported as limited coverage. Storage/file/record/queue/provider counts and deserialization length are bounded. A capacity or write failure degrades the recorder and stops the writer instead of continuing to append behind possibly partial bytes.

## Windows event evidence inventory

The event provider queries only the System and Application channels for a fixed set of event IDs in a bounded 24-hour window. It parses `EventRecord.ToXml()` through the existing size-limited, DTD-prohibited `Engine.AnalyzeEventXml`; formatted messages and full XML are not persisted. Event classification and metadata retention require the allowlisted provider/channel/ID pair. Unsupported or incomplete candidate schemas mark event coverage Partial. The implementation does not claim one schema applies to all Windows releases.

| Provider and channel | IDs / accepted versions | Persisted classification and structured data | Evidence basis / limit |
|---|---|---|---|
| `Microsoft-Windows-Kernel-Power`, System | 41; structured data accepted for version 9 or 10 | `UnexpectedRestart`; `BugcheckCode`, `SleepInProgress`, and power-button signal only | Versioned parser and fixture; Microsoft's Event 41 guidance explains the event means an unclean restart and is not itself a cause diagnosis: [Event ID 41 guidance](https://learn.microsoft.com/en-us/troubleshoot/windows-client/performance/event-id-41-restart). |
| `Microsoft-Windows-WHEA-Logger`, System | 18 or 19, version 0 | `FatalWhea` / `CorrectedWhea`; numeric `ErrorSource` and `ApicId` only | Existing sanitized Phase 1B version-0 XML fixture and provider/channel/ID matching. Example WHEA Event 19 fields are shown in [Microsoft Q&A](https://learn.microsoft.com/en-us/answers/questions/3916853/warning-in-event-viewer-event-19-whea-logger); field meaning varies and `ErrorType`/raw error payload are not retained. Parity is not inferred from raw localized messages or an unverified numeric mapping. |
| `Windows Error Reporting`, Application | 1001, version 0 | `WindowsErrorReport`; allowlisted `EventName`, `P1`, and `ReportId` are parsed by Engine; recorder stores only WER code when recognized | Existing Phase 1B fixture and exact version/provider/channel check. Other event names/versions are unsupported/incomplete. |
| `BugCheck` or `Microsoft-Windows-WER-SystemErrorReporting`, System | 1001 | `BugcheckReport` | Provider/channel/ID classification only; no raw XML/message or dump path. |
| Display provider (`Microsoft-Windows-Display` / `Display`), System | 4101 | `DisplayDriverTimeout` | Provider/channel/ID only; no hardware fault inferred. |
| NTFS provider (`Microsoft-Windows-Ntfs` / `Ntfs`), System | 55, 98 | `NtfsFileSystemEvent` | Provider/channel/ID only; no repair is attempted. |
| `disk`, System | 7, 51, 153, 157 | `DiskEvent` | Provider/channel/ID only. |
| StorPort / storage-controller allowlist, System | 129 | `StorageControllerTimeout` | Provider/channel/ID only; controller schemas are not decoded. |
| `EventLog` / `Microsoft-Windows-Eventlog`, System | 6008 | `UnexpectedShutdown` | Provider/channel/ID only. |
| Application Hang provider, Application | 1002 | `ApplicationHang` | Provider/channel/ID only; this is not system-wide hang evidence. |

`.NET Framework EventRecord.ToXml()` is used only as a bounded structured source, not saved as a string: [Microsoft API reference](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.eventing.reader.eventrecord.toxml?view=netframework-4.8). UserData schemas, arbitrary provider fields, event messages, user/security identifiers, host/computer fields, file paths and full dumps are not collected. Event IDs and provider names remain invariant codes.

## Resource collection

| Provider | Source and fields | Missing/limit handling |
|---|---|---|
| CPU | `GetSystemTimes`; utilization percentage | First delta is Partial; failed/invalid counters are Unavailable. |
| Physical/commit memory | `GlobalMemoryStatusEx`; used/total byte metrics | Bounds checked; invalid or unavailable values are not zero. |
| Disk | `Win32_PerfFormattedData_PerfDisk_PhysicalDisk` `_Total`; read/write latency, queue, byte rates | WMI query has a 2-second timeout; failures are Unavailable. Aggregate only; not per-device. |
| GPU | `Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine`; maximum utilization percentage | Read-only, at most 256 rows; unavailable where Windows/driver exposes no provider. |
| SSD temperature | `MSFT_StorageReliabilityCounter`; maximum valid temperature | Read-only, at most 64 rows, no more frequent than every 30 seconds; often unavailable. |
| Power | `GetSystemPowerStatus`; AC/battery percentages | Unknown status values remain null. |
| Sleep/resume | `SystemEvents.PowerModeChanged` bounded in-memory queue | Only enabled active recording sessions subscribe. Unavailable transition coverage is persisted as Unavailable and blocks suspected-system-hang inference; missed transitions remain a limitation. |

No process-name or process-memory provider exists. WMI/EventLog calls run outside the heartbeat worker; cancellation may not interrupt every native provider call, so a timed-out call holds its bounded execution slot until it completes.

## Incident classifications

Stable machine codes are defined in `FreezeGuardCodes`; presentation labels come from the English/French `ResourceManager` catalogs. The classifier reports normal termination, interrupted/unknown cause, possible UI or provider stall, fatal/corrected WHEA evidence, resource-pressure evidence, graphics timeout evidence, storage-latency evidence, bugcheck evidence, unexpected restart evidence, or suspected system-wide responsiveness loss. It never emits a confirmed-freeze/root-cause classification. A heartbeat gap alone, Event 41 alone, a WHEA event alone, or a correlated event timestamp alone cannot establish a freeze or hardware failure. WHEA is surfaced only as fatal/corrected event evidence; no processor-parity, component, or hardware-failure inference is made from an unverified mapping. Same-boot suspected-system-hang inference requires all core telemetry, UI, event-log and suspend/resume coverage, stable boot identity, consistent wall/monotonic time and no competing classified evidence. Sleep/resume markers, incomplete/corrupt data, provider/UI timeouts, UTC/monotonic discontinuity and unknown boot identity block or qualify inferences. Results retain last durable sequence/time, provider coverage, missing evidence and alternate explanations.

## Privacy and security impact

- Recording is disabled by default; only an explicit enabled configuration can start it. The data root is the existing preview/edition-specific `Advanced.FreezeGuardDataPath`; no migration, production history/preference rewrite or automatic export is added.
- Local-only file I/O; no telemetry, network calls, paid dependency, background service, startup registration, task scheduler, driver, registry write or Windows security change.
- Persisted event fields are allowlisted provider/channel/ID/version/record ID/time, invariant event code, and selected numeric/canonical codes. No full event XML, formatted message, username, command line, file path, device serial or memory dump is added to the recorder schema.
- Storage files use the current user's local application data permissions. Segment bounds, allowlists, reparse-point/path checks and single-writer locking protect the writer path. No separate encryption-at-rest feature was added.
- Retention may delete only complete and valid expired recorder-owned segment files in the exact target directory. Corrupt files consume the storage cap until explicitly handled by a future UI; the recorder stops rather than deleting them to make room.

## Changed files

This inventory covers the Phase 2 implementation and its validation/documentation follow-ups through the final report commit:

- `src/FreezeGuardCore.cs`, `src/FreezeGuardStorage.cs`, `src/FreezeGuardProviders.cs`, `src/FreezeGuardAnalysis.cs`, `src/FreezeGuardRegressionTests.cs`
- `src/Advanced.cs` (preview path override used for isolated tests)
- `src/Resources/Strings.resx`, `src/Resources/Strings.fr.resx`
- `src/IntegrationTests.cs`, `src/App.cs`, `src/Engine.cs`, `src/SysHealthPro.csproj`, `packaging/New-Msix.ps1`
- `.github/workflows/windows-build.yml`, `.github/workflows/store-package.yml`, `.github/workflows/v32-preview.yml`
- `development/v3.2/PLAN.md`, `development/v3.2/FREEZEGUARD.md`, `development/v3.2/LOCALIZATION.md`, `development/v3.2/PHASE2-VALIDATION.md`

No FreezeGuard external fixture files were needed: tests create synthetic records and fault/corrupt segment files beneath workflow-created temporary directories. Existing Phase 1/1B fixture files and regression modes are retained.

The `freezeguard-core` mode adds checks for disabled-by-default recording; clean start/stop/restart and per-session sequence reset; pre-cancelled starts; injected monotonic heartbeat intervals and late scheduling; power-transition markers; duplicate starts; storage append/flush failures; UI/provider timeout, non-overlap and missing-value behavior; truncated tails, malformed evidence and sequence gaps; segment rotation, storage/file caps and retention; privacy allowlists; preview/edition path isolation; WHEA/display/storage/restart evidence and classification false positives; sleep/resume and stable-boot cases; four-culture canonical consistency; cross-process lock rejection; and abruptly terminated child-process recovery. Existing structured-event fixtures continue to cover versioned XML input; Windows Event Log APIs, real WMI counters and physical devices are not invoked by the synthetic recorder tests.

## Validation results

| Check | Result | Evidence |
|---|---|---|
| English/French catalog XML and key/placeholder parity | Passed locally: 450 shared keys and 19 Professional-only keys match | PowerShell XML/resource parity check on this working tree; no missing/extra keys or placeholder mismatches. |
| PowerShell packaging script syntax | Passed locally | `New-Msix.ps1` parsed with zero PowerShell AST errors. |
| `git diff --check` | Passed locally | Exit code 0; only expected LF-to-CRLF working-copy notices. |
| Local .NET Framework build | Skipped / unavailable | `dotnet --info` reports no installed SDK; searched Visual Studio locations and found no MSBuild. No dependencies were installed. |
| Phase 2 source compilation and resource generation | Passed | All Community/Professional builds completed with 0 compilation errors and 0 compiler warnings. Both `fr/SysHealthPro.resources.dll` satellites were generated and checked. |
| FreezeGuard regression mode in Community and Professional | Passed | `freezeguard-core` passed in the Community and Professional suites; 10 FreezeGuard assertions/checkpoints were reported per edition, including storage, recovery, privacy, culture, concurrency and interruption scenarios. |
| Existing Phase 1/1B regressions | Passed with one hosted-layout skip per suite | Windows build/Professional: 27 passed, 1 skipped (`layout-simulated`), 0 failed. Community package workflow: 25 passed, 1 skipped, 0 failed. Combined preview: the same Community 25-pass and Professional 27-pass mode sets passed; each skipped only `layout-simulated`. Professional `ai-unavailable` and `ai-protocol` both passed. |
| French resources in Community and Professional build outputs and generated MSIX | Passed | Both preview edition build outputs contained the French satellite; `New-Msix.ps1` inspected the actual MSIX archive and found `fr/SysHealthPro.resources.dll`. |
| Community AI exclusion, standard-user manifest, preview identity/version and package validation | Passed | Community edition-boundary test found no Professional resource or AI markers. Packager verified identity `MaigaTechLab.SysHealthPro.Preview`, package version `3.2.2.0`, `asInvoker` / `uiAccess=false`, four declared cultures, Experimental/Not-for-Store labeling and French satellite inclusion. The package was generated unsigned and not installed. |
| Physical hardware, WPF interactive accessibility, real DPI, French practitioner review, signed installation | Untested / mandatory release blockers | Not represented by synthetic CI. No preview package is installed. |
| Phase 2 UI screenshot | Not applicable / not produced | Phase 2 adds no dashboard or new visual screen. Existing WPF startup and binding smoke checks passed, but they are not accessibility, DPI or screenshot validation. |

### Final Windows Actions runs and artifacts

The final validated implementation code commit was `c32d2dc38c1f9dac7178344970b3b73176b971eb`. Its three validation runs succeeded:

- [Windows build and parser tests — run 31](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49074757720): Professional preview build succeeded with 0 warnings / 0 errors; 27 integration modes passed, 1 hosted `layout-simulated` mode skipped, 0 failed. Its uploaded Professional artifact had the previous explicit `UNSIGNED-preview` suffix; the workflow artifact label has since been strengthened to include `EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE`.
- [Windows build and parser tests — run 32](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49075306534): follow-up on the documentation and artifact-label commit. It succeeded with 0 compiler warnings / errors, French resources verified, 27 regression modes passed, the hosted `layout-simulated` mode skipped, and 0 failed. Its [Professional artifact](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49075306534/artifacts/16660120996) was named `SysHealthPro-v3.2.0-preview.3-professional-windows-x64-EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE`.
- [Community MSIX build — run 30](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49074757887): Community standard-user build succeeded with 0 warnings / 0 errors; 25 integration modes passed, 1 hosted `layout-simulated` mode skipped, 0 failed. MSIX creation was correctly skipped by the development-branch guard; packaging was exercised in the combined preview workflow.
- [SysHealth Pro 3.2 bilingual preview — run 14](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49074757732): Community and Professional builds both succeeded with 0 warnings / 0 errors; both French satellites were verified. The Community MSIX was generated and inspected. Artifact: [experimental unsigned Community and Professional preview](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49074757732/artifacts/16660030284), labeled `EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE`; the Community MSIX inside is named `SysHealthPro-v3.2.0-preview.3-community-x64-package-3.2.2.0-EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE.msix`.

The combined preview regressions passed for all listed Community and Professional modes. Each edition skipped only `layout-simulated` because the hosted desktop clamped a requested viewport. Synthetic PDF generation passed. The preview packager checked the actual archive for the French satellite, experimental manifest labels, identity/version, declared `en-US`/`en-CA`/`fr-CA`/`fr-FR` cultures, and the embedded Community `asInvoker` / `uiAccess=false` execution level. It also confirmed the Community executable excludes Professional inference markers. No package was installed.

The four Phase 2 Community/Professional edition builds in runs 30, 31 and 14 produced 0 compiler warnings and 0 errors. Follow-up Professional run 32 also produced 0 compiler warnings and 0 errors. GitHub Actions logged Node runtime deprecation notices from the hosted action infrastructure; these were not C# compiler or application regression warnings.

### Corrective CI iterations

Earlier runs failed and were corrected on this branch before the final successful run: commit `5cf6277` exposed compile errors (missing monitor cancellation-token parameter, `System.IO` import and nullable `EventRecord.RecordId` formatting); commit `2e943d8` exposed an asynchronous provider-test timing race; commit `ab2c5fd` exposed an incorrect preview-path test assertion. These were corrected in `2e943d8`, `ab2c5fd` and `c32d2dc`, respectively. The failed intermediate runs are not counted as passed; final runs above report zero failed modes. A workflow pass does not pass the mandatory physical or human acceptance gates.

## Known limitations and risks

- This workstation cannot build locally because no .NET SDK or MSBuild is installed; Windows CI is the authoritative compile/test environment.
- There is no FreezeGuard dashboard or user control yet. Until Phase 3, programmatic opt-in requires a caller to construct the recorder with `Enabled=true`.
- Boot identity on Windows is currently Unknown. Restart/same-boot classifications require a separately validated stable boot source and are intentionally unavailable meanwhile.
- Provider support depends on Windows version, driver, permissions and device hardware. GPU, SSD temperature, WMI and event-log coverage may be absent; timeouts cannot interrupt all providers.
- `SystemEvents` delivery is best effort. Power transitions may be missed during process exit, sleep, or a hard system stop.
- Flight-recorder disk latency itself can block the writer; the heartbeat stays independent, but final records may not reach durable storage. 5-second target and resource impact have not been measured on physical systems.
- Event schemas are version/provider-specific. WHEA version 0 structured fields are limited to the fixture-validated numeric `ErrorSource` and `ApicId`; the fixture also contains `ErrorType`, but no universal numeric-to-parity mapping is claimed. FreezeGuard does not classify processor parity from raw localized messages. The existing general `Assessment` fallback can still recognize the bounded English/French formatted-message pattern and marks it as a message fallback; that legacy report path is separate from FreezeGuard's language-independent recorder. UserData and unvalidated versions remain unsupported/Partial.
- The current WPF Monitor samples some overlapping resources. Phase 3 must coordinate/coalesce sampling before concurrent user-accessible recording is enabled.
- French FreezeGuard labels are resource-backed but have not had practitioner review or real-screen/assistive-technology validation.
- Corrupt evidence is preserved and may exhaust the cap; explicit review/deletion controls are Phase 3 work.

## Recommended Phase 3 sequence

1. Preserve the passing Windows CI baseline and resolve any new demonstrated failures on this branch.
2. Validate stable boot identity and actual provider/event coverage without using a production user's computer for destructive fault simulation; retain Unknown where unsupported.
3. Design a consent-first localized FreezeGuard panel and recording state controls; make opt-in, stop, durability, gap, and coverage states clear. Share/coalesce existing Monitor samples and never duplicate expensive WMI polls.
4. Add recovery-session list/details, evidence and alternative explanations, last durable timestamp, safe retention review and explicit delete confirmation. Keep corrupt evidence visible and do not auto-export.
5. Add localized HTML/TXT/CSV presentation using invariant JSON/canonical codes; extend export/privacy tests before enabling exports.
6. Perform human French terminology review, accessibility/keyboard/screen-reader checks, real DPI and long-label layout on suitable test hardware. Any signed installation validation belongs to a separately approved release cycle; do not install unsigned previews.
