# SysHealth Pro 3.2 Acceptance Test Matrix

## Status meanings

- **Passed — automated:** a named hosted Windows workflow passed the listed automated check. This does not imply physical, human, interactive, signed-installation or Store approval.
- **Failed:** a required test was run and failed. No current final-baseline automated check is recorded as failed.
- **Skipped:** a test was intentionally or environmentally not run; the reason is recorded.
- **Untested:** acceptance evidence has not been produced.

Performance limits in `RELEASE-ACCEPTANCE.md` remain proposed and require release-owner approval before being used as pass/fail criteria. A run is not a pass until an owner-approved criterion and actual evidence are both recorded.

## Existing automated evidence

| Test group | Result | Evidence / scope |
|---|---|---|
| Community build and regressions | Passed — automated | Run [49146352621](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352621); 0 warnings, 0 errors, 28 passed, 0 failed. Professional run also executed Community loop. |
| Professional build and regressions | Passed — automated | Run [49146352621](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352621); 0 warnings, 0 errors, 30 passed, 0 failed, including two Professional-only Ollama modes. |
| Parser and Windows build workflow | Passed — automated | Run [49146352614](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352614). |
| Community workflow branch compatibility | Passed — regressions only | Run [49146352577](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352577); packaging step intentionally skipped for the v3.2 branch. |
| French resources | Passed — automated package inspection | French satellite in both build outputs and actual experimental MSIX. The MSIX was unsigned and not installed. |
| Preview identity and privilege guard | Passed — automated package inspection | Separate Preview identity/version; Community `asInvoker`, `uiAccess=false`; experimental labels. This is not Partner Center identity validation. |
| Hosted WPF layout simulation | Skipped | Requested viewport was clamped by the hosted desktop; no actual DPI or interactive layout claim. |
| Physical, accessibility, French human review, signed installation | Untested | Required release gates; see the linked procedures below. |

## Physical performance profiles

Use the same device, OS build, power mode, edition, sampling settings, app window state and sample interval for each paired comparison. Run the idle baseline immediately before/after its paired recording profile where practical. Keep FreezeGuard off during the idle baseline. Use a new `TestId` for each run and enter the matching idle `ReferenceTestId` for the recording run. Record clock changes, sleep, hibernation and pauses separately.

| Profile | Target duration | Test ID | Same-device idle reference | Candidate threshold status | Actual result | Outcome | Evidence / notes |
|---|---:|---|---|---|---|---|---|
| Idle baseline | 30 min | TBD | N/A | Proposed criteria only | Not measured | Untested | |
| Recording only | 30 min | TBD | TBD | Proposed criteria only | Not measured | Untested | |
| Dashboard active | 30 min | TBD | TBD | Proposed criteria only | Not measured | Untested | |
| Monitor + FreezeGuard | 2 h | TBD | TBD | Proposed criteria only | Not measured | Untested | |
| Repeated sessions | 5 × 30 min | TBD | TBD | Proposed criteria only | Not measured | Untested | |
| Long recording | 2 h | TBD | TBD | Proposed criteria only | Not measured | Untested | |
| Long recording | 8 h | TBD | TBD | Proposed criteria only | Not measured | Untested | |
| Long recording | 24 h | TBD | TBD | Proposed criteria only | Not measured | Untested | |
| Near-capacity controlled observation | At least 30 min or approved duration | TBD | TBD | Proposed criteria only | Not measured | Untested | Never force physical disk exhaustion; use synthetic regression for cap pressure. |

Capture at least process CPU time/delta, private bytes, working set, process read/write transfer bytes, elapsed time, recorder directory bytes/segment count, last observed checkpoint and durable sample timestamps, provider coverage, dropped-record/status evidence and UI pulse values when available. Process I/O is not physical disk throughput. Note provider-process work outside the application process.

### Per-run outcome form

| Field | Value |
|---|---|
| Test ID / reference test ID | TBD |
| Edition / UI culture / profile | TBD |
| Device class / CPU / RAM / storage type / GPU | TBD |
| Windows edition / version / build | TBD |
| Package identity / four-part version / SHA-256 | TBD |
| Signature kind / trust validation | TBD |
| Start and end UTC / actual duration | TBD |
| Power mode / AC or battery / sleep intervals | TBD |
| Provider states and unavailable metrics | TBD |
| Recorder bytes / segment count / expiration ranges | TBD |
| Process CPU / memory / process I/O deltas | TBD |
| UI responsiveness summary, if measured | TBD |
| Candidate limit / approved limit | Proposed / not approved |
| Outcome | Untested |
| Evidence file / reviewer | TBD |

## Interactive and data-safety matrix

| Area | Acceptance check | Status | Evidence required |
|---|---|---|---|
| Narrator | Follow `ACCESSIBILITY-CHECKLIST.md` in both English and French; record spoken labels and live state changes | Untested | Windows build, Narrator version, steps and results |
| Keyboard-only | Traverse every tab/control, dialogs, list/history and report actions without mouse | Untested | Focus sequence, operation and any trap/missing focus |
| Focus behavior | Start/stop/refresh, consent decline/accept, incident selection and delete-confirmation focus/return | Untested | Control sequence and screenshots without private data |
| Automation names | Inspect button, status, list, date/time and dialog names using an actual UI Automation client/screen reader | Untested | Exact control and observed accessible name |
| Display scale | Actual Windows display scales 100%, 125%, 150%, 200%, both English and French | Untested | Device, monitor, resolution, scale, screenshots and clipping notes |
| Consent | Confirm recording begins disabled, disclosure contains location/data/limits, decline leaves it off, accept shows active state | Untested | Edition, culture, outcome and screenshot |
| Deletion | Confirm, cancel, active writer lock, corrupt evidence and unrelated file protection | Untested | Before/after recorder-owned file inventory |
| Community privileges | Use standard-user account; verify no elevation prompt and manifest `asInvoker`/`uiAccess=false` | Automated manifest check passed; physical standard-user test untested | Signed-package/device record |
| Data isolation | Compare preview and production preferences/history roots and file hashes before/after; verify no migration | Automated path-isolation regression passed; real signed install untested | Redacted path class and before/after hashes |
| Safe installation/removal | Install only approved Store-signed package in disposable test environment; verify launch/data and remove cleanly | Untested | Package hash, Store signature, identity, OS result and post-removal inventory |

## Localization and report matrix

| Check | en-US | en-CA | fr-CA | fr-FR | Status |
|---|---|---|---|---|---|
| Dashboard labels, warnings, status and long French text | Automated localization coverage; human review pending | Automated localization coverage; human review pending | Automated tests; practitioner review pending | Automated tests; practitioner review pending | Human acceptance untested |
| Date/number/unit formatting | Automated culture parity | Automated culture parity | Automated culture parity | Automated culture parity | Interactive physical presentation untested |
| HTML/TXT/CSV presentation and injection safety | Automated regressions | Automated regressions | Automated regressions | Automated regressions | Practitioner readability review untested |
| JSON stable invariant codes | Automated regressions | Automated regressions | Automated regressions | Automated regressions | Passed automatically; human inspection optional |
| Full French resource catalog | English/French key and placeholder parity passed | Shared French catalog | CSV inventory prepared | CSV inventory prepared | Every human review row pending |

## Security and package matrix

| Check | Required method | Status |
|---|---|---|
| Intended Partner Center identity | Compare `Identity/Name`, `Identity/Publisher`, publisher display name, version and architecture with the new product's Partner Center identity page | Untested — values not yet assigned |
| Community standard-user privileges | Inspect embedded manifest and packaged manifest; confirm `asInvoker`, `uiAccess=false`, no elevation declarations | Automated preview check passed; Store-signed package untested |
| French resource inclusion | Inspect build output and package contents for French satellite/resources | Experimental preview passed; future Store package untested |
| Community edition boundary | Verify no Professional resources, Ollama methods or Ollama HTTP reference | Automated preview passed; future Store package untested |
| Preview data isolation | Inspect preview build flag and test root; hash production data before/after | Automated synthetic path regression passed; actual signed install untested |
| Signature and trust | `signtool verify /pa /v <approved.msix>`; `Get-AppxPackage` reports expected `SignatureKind=Store` and `Status=Ok` after approved installation | Untested; no signed package available |
| Package hash and evidence | `Get-FileHash -Algorithm SHA256`; record Store product identity, architecture and package version | Experimental unsigned artifact hash recorded; Store package untested |
| Installation/removal | Disposable VM/test device only; never the certified Store installation | Untested |

## Outcome rules

Record `Passed`, `Failed`, `Skipped` or `Untested` for each row. For a measured profile, record both the actual observed values and the owner-approved candidate limit; if the limit has not been approved, retain **Untested** for acceptance even if raw measurements exist. A hosted result, synthetic fixture, static manifest check or screenshot does not close a physical or interactive gate.
