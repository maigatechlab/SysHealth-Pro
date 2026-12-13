# Phase 3A — Core Reliability Hardening Validation

Status: Phase 3A automated engineering validation passed on `develop/v3.2-freezeguard-i18n` at source commit `fddbc6d0bc645a6eb071d6b7f4230fd599968a01`. This report separates automated hosted-runner results from checks that remain untested. Phase 2 remains accepted only as an automated engineering baseline. Physical hardware, performance on representative hardware, accessibility, real DPI, French practitioner review and signed installation remain mandatory unpassed release gates.

## Architecture and decisions

- The recorder still uses an injected clock, read-only provider interfaces, journal interfaces and a dedicated bounded writer. Start and stop coordination now shares startup/stop completion tasks; a stop during startup cancels and awaits the startup path. `DisposeAsync` is the nonblocking lifecycle path for UI callers; `IDisposable.Dispose` initiates asynchronous disposal and does not synchronously wait on the UI thread.
- Windows boot identity is explicitly `KernelGeneralEvent12BestEffort`, built from the exact System-channel `Microsoft-Windows-Kernel-General` event 12 envelope. `EventRecord.RecordId` is the best-effort marker; `TimeCreated` is stored separately as an approximate boot time and is used only for event-window correlation. The start marker and timestamp are persisted in each session record and recovery exposes the start time. This is not a guaranteed globally unique boot ID. Event-log retention/clearing or unsupported evidence yields `Unknown`; best-effort identity is not accepted for suspected-system-hang inference.
- `GetTickCount64` reports elapsed time since system start and includes sleep/hibernation; `QueryUnbiasedInterruptTime` excludes sleep/hibernation and is not subject to wall-clock adjustment. Neither is a unique boot identifier. The implementation does not subtract uptime from wall time or introduce undocumented native APIs. Event-log retention/clearing, Fast Startup, hibernation and clock changes can limit the marker, so physical behavior remains unvalidated.
- Disk sampling now uses `Win32_PerfRawData_PerfDisk_PhysicalDisk` `_Total`. Byte and operation rates use raw counter deltas divided by `Timestamp_PerfTime` delta / `Frequency_PerfTime`. Average read/write latency uses the raw timer numerator delta divided by performance frequency and the matching operation-base delta, converted to fractional milliseconds. Counter reset, absent fields, invalid frequency and no-I/O intervals report Partial/Unavailable; idle latency is `null`, never fabricated as zero. Full provider coverage requires valid interval measurements and observed I/O.
- Physical memory uses `GlobalMemoryStatusEx` physical totals. System commit used/limit use `GetPerformanceInfo` `CommitTotal` / `CommitLimit` page counts multiplied by its `PageSize`; failed reads preserve commit metrics as null and coverage Partial. The legacy `MEMORYSTATUSEX.TotalPageFile` and `AvailablePageFile` fields are not treated as system-wide commit because the documented values can be bounded by the current process.
- CPU, physical/commit memory and SSD temperature providers are shared singleton/coalesced providers used by both the Monitor tab and recorder. Only one request per shared provider runs at once; completed values are reused within the provider interval. Monitor refresh awaits the bounded async API rather than running duplicate WMI CPU/memory/temperature queries. Its display still lists available SSD temperatures separately; recorder persistence keeps only the maximum aggregate temperature and no device identifiers. Starting/stopping Monitor does not change recorder lifecycle.
- Event 41/6008 and other allowlisted event evidence are deduplicated by channel/provider/event ID/record ID (timestamp fallback), independent of parsed classification, so one event cannot add conflicting classifications. Correlated events and historical events are reported separately. For a clean session, a candidate event must fall within the final ten-minute window bounded by its persisted stop marker; events after its clean stop or earlier in the session remain historical. Recovery-time event correlation is reserved for interrupted sessions. Application Hang events remain event evidence and never independently classify a SysHealth Pro UI stall. If either selected event-log channel cannot be queried or the scan is capped/has unsupported candidate schemas, event coverage is Partial; both channels failing is Unavailable.

## Event and provider evidence basis

The existing structured event parser remains authoritative for candidate event XML: provider/channel/ID/version gates run before allowlisted fields are retained; `EventRecord.ToXml()` is parsed with safe XML settings; raw XML and formatted messages are not persisted. The Phase 1B fixture schemas remain version-specific, not universal Windows schemas. FreezeGuard retains bounded provider/channel/event ID/version/record ID/time/code and selected numeric bugcheck/WER/WHEA identifiers only. Application Hang 1002 is kept as its own provider/ID evidence and is not proof of a SysHealth Pro UI stall. Unsupported/malformed structured fields lower coverage rather than invoking localized message matching. See `PHASE2-VALIDATION.md` for the exact fixture allowlist.

### Windows provider contracts reviewed

| Provider | Contract used | Coverage / limitations |
|---|---|---|
| CPU | `GetSystemTimes` cumulative idle/kernel/user FILETIME ticks; utilization derives from deltas and kernel includes idle time. | First sample, zero interval, counter reset or invalid delta is Partial/Unavailable. |
| Physical memory | `GlobalMemoryStatusEx` physical used/total bytes. | Invalid totals remain unavailable. |
| System commit | `GetPerformanceInfo` `CommitTotal`, `CommitLimit`, and `PageSize` (all page counts/sizes per `PERFORMANCE_INFORMATION`). | Failed call, zero page size, overflow, impossible limit or out-of-bounds value yields null commit metrics and Partial coverage. |
| Physical disk | Raw `Win32_PerfRawData_PerfDisk_PhysicalDisk` `_Total`: counter/base deltas, `Timestamp_PerfTime`, `Frequency_PerfTime`, current queue. | Average timer/base formula preserves fractional milliseconds; no-I/O has null average latency and Partial coverage. It is aggregate, driver/counter dependent, and cannot represent per-volume latency. |
| GPU | `Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine` utilization; bounded at 256 returned rows and maximum value retained. | Optional WMI class depends on Windows/driver exposure; maximum engine value is not a GPU-wide aggregate or diagnosis. |
| SSD temperature | `MSFT_StorageReliabilityCounter.Temperature`, up to 64 rows, at least 30 seconds between polls. | Optional storage reliability provider, device/driver/namespace dependent; missing values stay unavailable. |
| Power | `GetSystemPowerStatus` AC-line and battery percentage. | Unknown AC state and sentinel battery values remain null; desktops commonly lack battery data. This snapshot is distinct from in-session suspend/resume notifications. |
| Windows events | System/Application channels; 24-hour lookback; provider/channel/event ID allowlist and versioned `Engine.AnalyzeEventXml`; 1,000 scanned records and 16 stored candidates per channel; 2,048-entry in-memory dedupe queue. | Missing channel, unsupported event schema or cap makes coverage Partial/Unavailable. No full XML or formatted message is retained. |

References: [GetSystemTimes](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getsystemtimes), [GlobalMemoryStatusEx](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-globalmemorystatusex), [MEMORYSTATUSEX](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/ns-sysinfoapi-memorystatusex), [GetPerformanceInfo](https://learn.microsoft.com/en-us/windows/win32/api/psapi/nf-psapi-getperformanceinfo), [PERFORMANCE_INFORMATION](https://learn.microsoft.com/en-us/windows/win32/api/psapi/ns-psapi-performance_information), [raw physical-disk counters](https://learn.microsoft.com/en-us/previous-versions/aa394308(v=vs.85)), and [WMI timer algorithm counters](https://learn.microsoft.com/en-us/windows/win32/wmisdk/timer-algorithm-counter-types). Provider field/version claims are limited to these documented API/counter contracts and the existing sanitized event fixtures; no universal WHEA/GPU/storage event payload schema is claimed.

Windows API references:

- [Windows time functions](https://learn.microsoft.com/en-us/windows/win32/sysinfo/time-functions) describes `GetTickCount64`, interrupt-time counters, and high-resolution counters.
- [QueryUnbiasedInterruptTime](https://learn.microsoft.com/en-us/windows/win32/api/realtimeapiset/nf-realtimeapiset-queryunbiasedinterrupttime) documents exclusion of sleep/hibernation and immunity to system-clock adjustment.
- [EventRecord API (.NET Framework 4.8)](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.eventing.reader.eventrecord?view=netframework-4.8) documents record ID, creation time and event version properties.
- [Microsoft troubleshooting guidance showing System / Kernel-General event 12](https://learn.microsoft.com/en-us/troubleshoot/windows-server/windows-security/active-directory-has-newer-password-value-than-client-device) identifies it as an operating-system-start marker. The event's operational behavior across Fast Startup and hibernation is not specified there and is not treated as guaranteed here.
- [Win32_PerfRawData_PerfDisk_PhysicalDisk](https://learn.microsoft.com/en-us/previous-versions/aa394308(v=vs.85)) and [performance counter calculation](https://learn.microsoft.com/en-us/windows/win32/perfctrs/calculating-counter-values) support raw-counter interpretation; hosted-runner smoke results are not hardware performance validation.
- Existing event references and schemas are cataloged in `PHASE2-VALIDATION.md`, including [Kernel-Power 41 guidance](https://learn.microsoft.com/en-us/troubleshoot/windows-client/performance/event-id-41-restart) and the [EventRecord.ToXml API](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.eventing.reader.eventrecord.toxml?view=netframework-4.8).

## Changed files

- `.github/workflows/windows-build.yml`, `.github/workflows/v32-preview.yml` — run the new bounded Windows provider smoke mode alongside the existing regressions.
- `src/Advanced.cs`, `src/AdvancedPanel.cs` — Monitor now consumes the shared async provider path; removed its duplicate WMI sampling path.
- `src/SysHealthPro.csproj`, `packaging/New-Msix.ps1` — assign the next experimental assembly/package version and distinguish the preview MSIX filename.
- `src/FreezeGuardAnalysis.cs` — separate boot-change evidence from unexpected restart, correlate incident and historical events, constrain clean-session evidence and deduplicate repeated events.
- `src/FreezeGuardCore.cs` — asynchronous boot identity acquisition and startup/stop/disposal coordination.
- `src/FreezeGuardProviders.cs` — best-effort boot event identity, coalesced Monitor/FreezeGuard telemetry, accurate raw disk counter calculations and complete-coverage rules.
- `src/FreezeGuardStorage.cs` — recovered sessions expose persisted boot marker time.
- `src/FreezeGuardRegressionTests.cs`, `src/IntegrationTests.cs` — deterministic regression coverage and safe read-only Windows provider smoke mode.
- `src/Resources/Strings.resx`, `src/Resources/Strings.fr.resx` — localized boot-change finding and coverage states.
- `development/v3.2/PLAN.md`, `FREEZEGUARD.md`, `LOCALIZATION.md`, `PHASE3A-VALIDATION.md` — phase status and implementation limits.

## Regression coverage added or extended

- Best-effort boot marker is stable for equivalent persisted event metadata and remains Unknown when provider, record ID or timestamp evidence is absent.
- Clean session followed by a boot change and post-stop Kernel-Power event remains normal termination; post-stop event is historical, and boot change is its own evidence code.
- Unrelated Application Hang events do not classify a SysHealth Pro UI stall; duplicate event evidence does not add duplicate codes; pre-session WHEA evidence is historical.
- Identical event identity with conflicting decoded WHEA codes is retained once; unavailable event channels or scan truncation produce Partial/Unavailable event coverage. System commit page conversion checks page size, integer overflow and plausibility bounds.
- Same provider wrappers are shared across Monitor/FreezeGuard; a completed sample is coalesced within the sampling interval.
- Raw disk latency/rate arithmetic, fractional milliseconds, no-I/O null latency, incomplete coverage, missing frequency and counter resets are checked with synthetic counters.
- Stop-during-startup checks that storage opening is not synchronously waited on and a stale startup cannot activate a recording after stop.
- Start, stop and async disposal orchestration is scheduled away from the caller thread. A synthetic provider cancellation callback blocks on a test gate while `StopAsync` is verified to return promptly, then shutdown completes after the gate is released.
- Existing lifecycle, four-culture canonical classification, storage, privacy, retention, abrupt child-process recovery and Phase 1/1B tests remain in `freezeguard-core` and combined workflows.
- `freezeguard-provider-smoke` invokes the bounded read-only Windows provider set on hosted CI. `Unavailable` and `TimedOut` are reported as coverage outcomes; invalid contracts, malformed allowlisted fields, or provider exceptions fail the smoke check. It does not establish physical hardware support.

## Validation results

| Check | Result | Evidence / limit |
|---|---|---|
| `git diff --check` | Passed locally on the staged and unstaged diffs | No whitespace errors; Git reports expected LF-to-CRLF checkout notices. |
| English/French resource parity | Passed locally | XML parse, 458 equal resource keys and format-placeholder parity. |
| Preview packaging script syntax | Passed locally | PowerShell parser reports no syntax errors. This does not inspect the generated MSIX. |
| Local SDK-style WPF build | Skipped / unavailable | `dotnet --list-sdks` returned no installed SDKs. PATH and known Visual Studio locations contain no Visual Studio MSBuild; only legacy .NET Framework MSBuild is present and cannot resolve `Microsoft.NET.Sdk`. No dependencies installed. |
| Community Windows build and regressions | Passed | [Community MSIX build workflow #36](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49080864357): build, French satellite inspection, parser regressions, and separate-process integration tests passed. The Store-package workflow correctly skipped MSIX creation on this development branch. |
| Professional Windows build and regressions | Passed | [Windows build and parser tests #38](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49080864359): build and integration tests passed; regression summary was 28 passed, 1 skipped (`layout-simulated`), 0 failed. Professional Ollama modes were included. |
| New deterministic FreezeGuard regressions | Passed | `freezeguard-core` passed in Community and Professional combined preview tests, including lifecycle, nonblocking cancellation, provider coordination, disk/memory math, classification, recovery, privacy and path isolation. |
| Read-only provider smoke | Passed as a hosted-runner contract check | CPU Partial, memory Confirmed, disk Partial, GPU Confirmed, SSD Unavailable, power Partial, events Confirmed. Partial/Unavailable are coverage outcomes on that runner, not failures or physical-hardware evidence. |
| French resource satellites / preview MSIX | Passed | [Bilingual preview workflow #20](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49080864348) built both editions, verified French satellites and packaged the French satellite into the unsigned Community MSIX. Package inspection verified `MaigaTechLab.SysHealthPro.Preview`, version `3.2.3.0`, x64, all four culture declarations, and experimental/not-for-Store labeling. Artifact name includes `3.2.0-preview.4`, `3.2.3.0`, `EXPERIMENTAL`, `UNSIGNED` and `NOT-FOR-STORE`; Community manifest remains `asInvoker`. |
| Production-style Community workflow | Passed with packaging gated off | The extra Community workflow above ran on this `develop/**` branch; build, resources and tests passed. Its branch guard skipped MSIX creation. It emitted the existing Node.js 20 action advisory; action-runtime maintenance remains separate. |
| Monitor/FreezeGuard runtime coordination | Untested interactively | Shared provider references and coalescing are regression-tested; real simultaneous WPF use remains a manual runtime check. |
| Boot identity across physical restarts, sleep, hibernation, Fast Startup, event-log clearing, or clock change | Untested on hardware | The implementation labels the marker best-effort and fails to Unknown when unavailable. Synthetic tests do not validate firmware/OS-specific behavior. |
| CPU/disk overhead, memory bounds under physical load, accessibility, real DPI, French practitioner review, signed installation | Untested / release gates | No physical device, interactive WPF session, human review, or signed package validation was performed in this stage. |

Phase 3A uses artifact label `3.2.0-preview.4` and MSIX package version `3.2.3.0` with the existing `MaigaTechLab.SysHealthPro.Preview` identity, `asInvoker` Community manifest and experimental/not-for-Store labels; the preview workflow inspected the generated package. The two development workflows use Node 24-compatible `actions/checkout@v7`, `microsoft/setup-msbuild@v3` and `actions/upload-artifact@v6`. The legacy `store-package.yml` workflow still uses Node 20-targeting action versions and emitted the deprecation advisory while passing the Community build/regressions; it is scheduled for separate workflow maintenance. No application dependency or Store packaging behavior was changed. See the [checkout action release notes](https://github.com/actions/checkout), [upload-artifact releases](https://github.com/actions/upload-artifact/releases), and [setup-msbuild releases](https://github.com/microsoft/setup-msbuild/releases).

## Privacy and security impact

The recorder remains opt-in and local-only. Boot identity uses only a System event record ID and event timestamp; it does not persist full XML, text, host names or user identity. Provider smoke tests are read-only and bounded; no repairs, package installation, service, scheduled task, startup registration, security changes or network telemetry are introduced. Test modes continue to receive workflow temporary directories. No screenshots are applicable because this stage changes no visual screen.

## Remaining limitations and Phase 3B gate

- Windows Event Log record ID/time are best-effort boot evidence, not a durable globally unique identity. Log clear/retention and Fast Startup behavior require real-device observation. Same-boot/system-hang inference remains disabled for this identity source.
- Hosted CI does not demonstrate physical disk precision, temperature/GPU availability, sleep transitions or performance.
- The coalesced provider cache can return a recent measurement to the other consumer; the Phase 2 record schema stores the recorder observation timestamp, not a separate source-sample timestamp. Phase 3B must preserve/derive sample age before presenting metrics as current and label aged data as stale.
- Provider calls that ignore cancellation remain bounded to one outstanding call per provider and are surfaced as timed out/unavailable.
- No FreezeGuard dashboard, consent flow, manual observations, incident-detail view, retention UI, deletion UI or export UI is included in Phase 3A.
- Phase 3A's Windows gate is now satisfied. Phase 3B can proceed as a separate implementation/commit stage with the opt-in localized dashboard, explicit consent, manual observations, safe reports, recorder-owned deletion, retention controls and controlled hosted performance measurements; release gates remain unchanged.

## Actual workflow summary

| Workflow | Run | Build / tests | Packaging |
|---|---|---|---|
| Windows build and parser tests | [#38](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49080864359) | Passed; 28 regression modes passed, 1 layout mode skipped, 0 failed; 0 compiler warnings, 0 errors. | Unsigned development preview artifact uploaded. |
| SysHealth Pro 3.2 bilingual preview | [#20](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49080864348) | Community and Professional builds, French resource check and combined suites passed; 0 compiler warnings/errors per edition. | Preview MSIX was generated and inspected; French satellite and manifest/version/identity checks passed. |
| Community MSIX build | [#36](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49080864357) | Community build, French satellite, parser and integration regression steps passed. | MSIX step skipped by the development-branch guard, as intended. |

The Community combined suite reported 25 passed, 1 skipped (`layout-simulated`) and 0 failed; the Professional suite included all existing Ollama modes. Provider smoke results are listed above. Hosted runner telemetry was not used as a hardware or performance benchmark. No physical-device screenshots are applicable to this non-visual stage.
