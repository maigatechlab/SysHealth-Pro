# FreezeGuard Physical Device Test Procedure

## Purpose and safety boundaries

This procedure measures normal opt-in FreezeGuard recording and dashboard behavior on isolated Windows hardware. It does not intentionally freeze, crash, bugcheck, exhaust storage, corrupt a physical disk, terminate user applications, force a restart or disable a protection. Do not run it on a production workstation with irreplaceable data. Do not install an unsigned MSIX. Use only a signed build approved for the isolated test environment; otherwise this procedure remains unexecuted.

The 2-second heartbeat, 5-second sampling/checkpoint targets, 24-hour retention target and 50 MiB recorder cap are engineering defaults, not performance guarantees. A 1,246.8 B/s short hosted result implies about 11.68 hours to fill 50 MiB only by extrapolation; it is not evidence of actual long-run write rate. The capacity UI is an estimate. Validate rollover and explicitly expired sequence ranges rather than expecting a guaranteed 24 hours of unexpired telemetry.

## Required equipment and setup

- Disposable Windows 11 VM or dedicated non-production PC with a snapshot/backup and no unsaved user work.
- At least one low-resource test profile and one representative current PC; record CPU model/core count, RAM, storage device/model/type, GPU, Windows edition/build, firmware/power profile and available free space. A physical test must not treat a VM result as hardware evidence.
- Approved signed package/hash, Community and Professional edition, test account with standard-user privileges for Community, isolated preview profile/data directory and a local test log location outside the application's recorder root.
- Stopwatch/UTC clock source, Windows Performance Monitor or equivalent read-only observation for process CPU, private bytes, working set and disk/process I/O. Capture only approved aggregate counters; no process-name telemetry is added to FreezeGuard.
- `en-US`, `en-CA`, `fr-CA` and `fr-FR` UI profiles; actual 100%, 125%, 150% and 200% Windows display scales for interface checks. French practitioner and assistive-technology reviewer for the separate language/accessibility checklist.

Before every run, verify the preview identity/version and SHA-256, confirm it is not the Store package, confirm `Advanced.FreezeGuardDataPath` points to the isolated preview directory, confirm the directory is empty or contains only a recorded pre-test inventory, and verify Defender/SmartScreen/SAC and other protections remain enabled. Never point the preview at production preferences/history. Recording must be off until the operator explicitly approves the consent dialog.

## Profiles

Run each profile in each edition where applicable, and repeat in English and French for the dashboard/localized-report checks.

1. **Idle baseline — 30 minutes.** Launch the app, leave FreezeGuard off, keep the same main window open, and collect the measurements below. This provides the comparison baseline.
2. **Recording only — 30 minutes.** Explicitly opt in; leave the dashboard open without manual refresh. Stop normally and confirm the durable stop marker.
3. **Dashboard refresh — 30 minutes.** Record while periodically viewing live status. Let the two-second live display run; do not hammer the manual history refresh button. Record UI dispatcher delay and ensure selected incident remains stable after manual refresh.
4. **Monitor + FreezeGuard — 30 minutes.** Run the existing Monitor tab and FreezeGuard together. Start/stop Monitor first, then FreezeGuard, then reverse the order. Confirm neither silently starts/stops the other and that shared CPU/memory/SSD providers do not duplicate collection unexpectedly.
5. **Repeated sessions — five 30-minute sessions.** Between sessions, stop normally, review status and confirm one writer lock is released. Reopen the app between at least two sessions; do not clear data between sessions.
6. **Duration series — 2 hours, 8 hours and 24 hours.** Repeat recording-only and dashboard-enabled runs. At each checkpoint (30m, 2h, 8h, 24h) record current storage, retained sequence ranges, last durable timestamp, provider coverage, dropped count, process CPU/memory and UI timing. Run this series on AC power, and separately on battery where device/policy permits.
7. **Sleep/resume and ordinary boot.** In a separate recording, use normal Windows Sleep and Resume controls; test hibernation/Fast Startup only if supported by the test device. Stop cleanly before a planned restart. A normal reboot after a durable stop must display normal termination. For an interrupted session, only recorded event/boot evidence may produce a conservative evidence classification.

## Per-run measurements

The repository includes `tools/Measure-SysHealthAcceptance.ps1`, a PowerShell 5.1-compatible helper for collecting process and recorder measurements into CSV. It observes an already-running process and the explicit recorder directory; it does not launch or control the application. Use one 30-minute `IdleBaseline` with FreezeGuard off, then the paired recording profile and set `ReferenceTestId` to the baseline run ID. For the long profiles choose `Recording2h`, `Recording8h` or `Recording24h` and the matching duration. See `ACCEPTANCE-TEST-MATRIX.md` for all profile rows and outcome fields.

Example, after an operator has launched the approved signed candidate and located its process ID:

```powershell
.\tools\Measure-SysHealthAcceptance.ps1 -Profile IdleBaseline -DurationMinutes 30 `
  -ProcessId 1234 -RecorderPath "$env:LOCALAPPDATA\MaigaTechLab\SysHealthPro\Preview-3.2\Community\FreezeGuard" `
  -CsvPath 'D:\AcceptanceEvidence\deviceA-idle.csv' -TestId 'deviceA-idle-01'

.\tools\Measure-SysHealthAcceptance.ps1 -Profile Recording30m -DurationMinutes 30 `
  -ProcessId 1234 -RecorderPath "$env:LOCALAPPDATA\MaigaTechLab\SysHealthPro\Preview-3.2\Community\FreezeGuard" `
  -CsvPath 'D:\AcceptanceEvidence\deviceA-record-30m.csv' -TestId 'deviceA-rec-30m-01' `
  -ReferenceTestId 'deviceA-idle-01' -PackageIdentityName '<Partner-Center identity>' `
  -PackagePath 'D:\ApprovedTestArtifacts\SysHealthPro-Preview.msix'
```

The CSV records aggregate package metadata and signature status only, not the package path or signer subject. Its latest-segment scan is limited to 64 KiB and may report provider coverage or checkpoint timestamps as unknown. `Win32_Process` CIM provides read-only process I/O counters; WMI provider, Event Log, DWM, kernel and other Windows process work is not attributed to SysHealth Pro, and process counters do not equal physical disk throughput. The CIM query and directory scans add observer overhead. Per-provider invocation counts are not exposed to this external script and remain unavailable on physical runs unless a separate approved instrumentation method is selected. A recorded checkpoint timestamp is an observation from the journal, not independent hardware verification of durable media. Do not treat a blank/unknown field as zero. The helper does not approve a candidate threshold or calculate a pass/fail result.

Record a CSV or worksheet with one row per profile and checkpoints. Use local secure storage and do not attach raw system event XML or personal paths to public issues.

| Measure | Method |
|---|---|
| Wall time | Stopwatch plus UTC start/stop; note pauses/sleep separately |
| Process CPU time | Difference in `Process.TotalProcessorTime`; report CPU seconds and average core-equivalent percent over wall time |
| Private memory | Private bytes at baseline, warm-up, each checkpoint and end; record delta and whether it stabilizes |
| Working set | Same checkpoints; record delta and transient peaks |
| Process I/O | Read/write transfer bytes for the application process; describe as process I/O, not physical device throughput |
| Disk telemetry | Average valid `disk.read.bytes_per_second` and `disk.write.bytes_per_second` samples; also note unavailable/partial count and queue/latency coverage |
| Provider execution | Hosted regression instrumentation records invocation counts; external physical toolkit does not expose per-provider invocation counts. Record provider coverage/timeouts and note any separately approved counter source. |
| Recorder growth | Total bytes and owned file count in the isolated recorder directory; compare with configured 50 MiB/64-segment caps |
| Durability | Last successful durable checkpoint/sample timestamp, latest attempt, dropped records and stop confirmation |
| UI responsiveness | Dispatcher pulse p50/p95/max at 100 ms probe interval while viewing dashboard; record visible stale sample states |
| Data integrity | Recovered session count, clean/interrupted status, explicit expiry ledger ranges, corrupt evidence count and export validation |

Calculate recording overhead against the same-device idle baseline. Do not combine process I/O with physical disk counters or compare unlike devices. Report unavailable providers as unavailable, not as zero. Do not infer that a hosted runner or synthetic near-capacity simulation proves physical performance.

## Retention, storage and interrupted-session checks

- Observe capacity estimate only after enough valid time/byte samples exist; compare its estimate with observed rate at the next checkpoint and record forecast error.
- Verify that routine validated segments can roll under the cap, the retention index identifies intentionally expired sequence ranges, session coverage becomes Partial, and sequence discontinuities are not hidden.
- Verify protected event/transition/timeout/high-pressure evidence is retained within its disclosed budget. If protected evidence or corrupt segments prevent capacity reclamation, confirm a visible Degraded/Interrupted state and failure; do not force disk exhaustion to test this.
- Preserve a copy of one synthetic corrupted fixture in a separate test directory for parser tests. Do not corrupt a live device journal. Corrupt recorder files must remain untouched until explicit user deletion.
- Verify the 24-hour retention target using the simulated regression suite and only observe the physical 24-hour session; do not assume any fixed capacity duration.
- Stop recording normally, close the app, reopen it, verify history and last durable timestamps, then delete only the isolated recorder data using the explicit confirmation. Confirm production preference/history paths and the Store app were not touched.

## Human localization/accessibility checklist

- French-speaking practitioner reviews: FreezeGuard/System freezes term; recording consent and data exclusions; Starting/Recording/Stopping/Degraded/Interrupted/Off; last durable vs attempted write; provider timeout/unavailable/stale labels; retention/capacity/recycling/protected budget; incident classifications and alternatives; manual observation questions; safety guidance; HTML/TXT/CSV report output.
- Review both Canadian and European French conventions in `fr-CA` and `fr-FR`: dates, times, numbers, units, punctuation, apostrophes and long labels.
- At each actual scaling factor, inspect long strings, line wrapping, scroll behavior and visibility of recording state, failure warnings, consent buttons and delete confirmation.
- Navigate every control by keyboard; record tab sequence, focus indication, default/cancel behavior, inability to trigger consent/deletion unintentionally and focus restoration after dialogs.
- Inspect AutomationProperties names and live status with an actual screen reader. Record Windows version, screen reader/version, control and spoken output. A static synthetic screenshot cannot pass this check.
- Generate HTML/TXT/CSV/JSON in each UI language; verify localized presentation, escaping/formula defenses and stable invariant JSON identifiers.

## Stop conditions and acceptance evidence

Stop the test and preserve logs if the app reports storage/provider failure, the journal exceeds caps, data appears outside the preview root, an unexpected reparse point appears, system security warnings occur, the app becomes unstable, or any test risks user data. Do not attempt a forced restart/recovery action for this test; use the normal OS shutdown path when responsive.

Attach device/profile metadata, measurement tables, observed coverage, package hash/signature status, screenshot only when it does not expose personal information, test operator/reviewer and limitations to the internal acceptance record. Before release, the owner must approve explicit performance budgets. No result is passed until its procedure was run on the named hardware and reviewed against those budgets.
