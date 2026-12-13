# Phase 3C — FreezeGuard Release Stabilization and Acceptance Preparation

## Status

Phase 3C implementation is on `develop/v3.2-freezeguard-i18n`, based on `8eae7bcfb8944cb868e18c01ff123a34fa11c1aa`; the accepted Phase 3B application baseline is `83c30f42ef610a030992eda38e1c4672ba995ad1`. Phase 3B remains accepted as an automated engineering baseline only. This report is being finalized against the next experimental preview (`3.2.0-preview.6`, package `3.2.5.0`, separate `MaigaTechLab.SysHealthPro.Preview` identity). No Store submission or package installation is part of this phase.

**Automated Windows CI status: pending the Phase 3C branch push.** Do not treat this report as a passed build, release approval, or acceptance of physical-device, human, DPI, accessibility, or signed-installation checks. Actual run links, warning counts, test results, resource checks, package inspection and hosted measurements will be added after GitHub Actions completes. A local .NET SDK or Visual Studio MSBuild is not installed; no additional dependency was installed.

## Changes and architecture

### Recovery context and post-reboot evidence

`FreezeGuardRecoveryContextProvider` implements `IFreezeGuardRecoveryContextProvider`. It collects the current best-effort Kernel-General event 12 boot marker and the existing allowlisted System/Application event evidence asynchronously, off the WPF dispatcher. Each operation has a three-second default timeout, an upper bound of ten seconds, and a process-wide single-worker gate so a provider that never returns cannot create an unbounded worker on each dashboard refresh. Timed-out or inaccessible evidence stays Unknown, Unavailable, Partial or TimedOut.

The dashboard requests this context only when an interrupted session exists. Post-boot Kernel-Power 41 evidence is associated with at most one nearest eligible interrupted session with a changed comparable boot marker and a last durable timestamp before the current boot, within a two-day search window. A five-minute near-tie is left unassociated. Clean stops, corrupted or truncated sessions, unknown boot identity and older unrelated sessions do not receive this post-boot incident association. Expiry-limited but otherwise intact sessions may still be correlated, with incomplete coverage carried through the report. Boot identity changes remain separate from unexpected-shutdown evidence; neither proves a freeze or cause.

### Rolling local recording

The 24-hour value is a retention target. The 50 MiB and 64-segment limits are hard allocation bounds, not a guarantee that 24 hours of telemetry fit. A short Phase 3B Windows run measured 1,246.8 bytes/second; `50 MiB / 1,246.8 B/s ≈ 11.68 hours` is only an extrapolation and is not a long-duration measurement.

`FreezeGuardSegmentJournal` now recycles only complete, validated, recorder-owned routine segments (session-start markers, heartbeats, ordinary telemetry and checkpoints); clean session-stop markers are protected so retention cannot turn a clean stop into a false interrupted session. It writes a durable, atomic `fg-retention-v1.json` expiry ledger before deleting a selected segment. Reports include expired sequence ranges, missing-evidence codes and partial coverage. The ledger is versioned and bounded to 64 KiB/256 ranges; exhaustion is an explicit recorder failure, never silent deletion. Corrupt, truncated or unsupported segments are not eligible for automatic recycling. Event, suspend/resume, clean-stop, provider-error/timeout, delay/drop and configured high-pressure evidence protect their containing segment under a default 10 MiB protected-evidence allocation. If protected or corrupt evidence prevents forward progress, the recorder reports Degraded/Interrupted and a storage/protected-budget failure rather than silently overwriting it.

UTC/monotonic disagreement disables age-based expiration for the open writer session. Capacity-driven recycling remains possible, but every removal is recorded in the bounded ledger. Clock changes that occur while the application is stopped cannot always be detected; old segments may therefore be retained longer than intended. Storage estimates are based on currently measured bytes and elapsed monotonic duration and are labeled estimates, not guarantees.

### Dashboard refresh and health

The two-second timer now updates only live recorder state, elapsed duration, current sample age/metrics and UI probe health from the cached snapshot. Journal deserialization, storage inventory and incident classification run on worker tasks during initial/manual/operation refreshes, not on every timer tick. One full refresh may run at a time; cancellation on window close and generation checks prevent a stale result from replacing newer/closed state. Refresh restores the selected incident by stable session identifier.

Health display separates recorder state, last successful durable checkpoint, latest write attempt, dropped-record count, current failure and unavailable/partial/timed-out provider states. Matching the current session ID alone is not shown as a healthy recording. A sample is labeled stale based on its UTC age; no missing metric is rendered as zero.

### Storage and exports

The expiry ledger and its bounded temp files are included in recorder-owned inventory and explicit deletion. Expired ranges are shown with session IDs in selected-session details and remain visible in the history pane when all segments for that session have expired. Deletion continues to coordinate through the exclusive writer lock and rejects reparse points, unsafe leaf paths and unexpected directories. Corrupt evidence is included only after the existing explicit deletion confirmation.

Incident and manual-observation exports reject destinations inside the recorder directory or at the preferences/history paths. Export writes use a unique sibling temporary file, durable flush, then atomic move/replace; a failure does not display a success message and removes the temporary file when possible. Output is capped at 4 MiB. HTML encoding, CSV formula protection and invariant JSON diagnostic codes remain in effect.

## Data and privacy impact

No new personal data category is collected. Recovery re-reads only the existing allowlisted event provider output and the Kernel-General event 12 marker; reports retain provider/channel/event ID/version/record ID/time and the existing bounded structured allowlist, not full event XML or formatted messages. No raw message, username, path, command line, process name, document content, serial number, dump, telemetry upload, network call, service, task, startup registration, automatic export, repair or recovery action was added. The new retention index contains session IDs, owned segment filenames, sequence/timestamp ranges, byte count and expiry time. It is local and bounded under `Advanced.FreezeGuardDataPath`.

No production path, certified Store package, installed application, `C:\SysHealth-Pro`, public website, `main` or `develop/v3.1-beta` is a target of this work. Community remains standard-user and AI-free; Professional's existing features remain included. The preview package is unsigned, has the distinct Preview identity/version and is labeled experimental/not for Store submission. It is not to be installed in this validation.

## Regression matrix and evidence

| Area | Automated coverage added/retained | Result before CI |
|---|---|---|
| Post-reboot context | Bounded async fake boot/event providers; one-nearest-session selection; clean-stop and unrelated-session separation; Unknown boot; expiry-limited intact session; incident metadata in TXT/JSON | Implemented; Windows execution pending |
| Rolling capacity | Accelerated 240-heartbeat session; 30-hour deterministic simulated session; byte/file caps; explicit expiry ranges; corrupt evidence preservation; protected-evidence budget exhaustion; 3-hour UTC jump; record-plus-header segment bound | Implemented; Windows execution pending |
| Dashboard refresh | Live timer reads current status/cache; history refresh and analysis off-dispatcher; generation/cancellation guard; selected session restore; 90-second dispatcher-pulse profile | Implemented; Windows execution pending |
| Recorder health | State, durable checkpoint, write attempt, drop count, storage failure and provider issues surfaced; stale/partial/unavailable data remains distinct | Implemented; WPF regression pending |
| Storage/export | Atomic export, internal destination refusal, failed-directory replacement cleanup; existing observation mutex/atomic replacement and writer-lock deletion tests | Implemented; Windows execution pending |
| Performance | 20-second idle baseline; 180-second recording; 90-second Monitor+FreezeGuard; 90-second WPF dashboard; five repeated sessions; accelerated near-capacity simulation. Captures process CPU time, private/working-set deltas, process I/O bytes, recorder bytes/files, telemetry/disk provider samples, provider execution counts and UI dispatcher pulse | Implemented; Windows execution pending |
| Localization | English/French catalogs, placeholder/key parity, four-culture reports and localized dashboard flows | Local XML check passed: 657 keys in each catalog, no key or placeholder differences; regression pending |
| CI packaging | Preview `.6`, package `3.2.5.0`, both editions, French satellite verification, Community standard-user/AI boundary, Professional feature/Ollama modes, MSIX identity/experimental labeling | Workflow configuration reviewed; hosted execution pending |
| Existing Community MSIX workflow on preview branch | Community build/regressions only; 600-second mode timeout for bounded performance profile; package output skipped by explicit branch condition | Hosted execution pending; no certified MSIX artifact expected |

The existing workflows retain Phase 1, Phase 1B, Phase 2 and Phase 3A/3B modes. `v32-preview.yml` builds Community and Professional, runs Professional-only Ollama modes only in Professional, verifies French satellites, makes the experimental Community MSIX, and stages the Professional preview files. `windows-build.yml` remains enabled for `develop/**`, builds the Professional preview, and runs its combined regression set. The existing Community MSIX workflow also runs its Community regressions on this branch, but its package-creation and artifact-upload steps are explicitly skipped for the v3.2 development ref; its timeout now accommodates the bounded long performance profile. All workflows are configured to trigger for relevant source, test, packaging and workflow changes on this branch.

### Local checks performed

| Check | Result |
|---|---|
| Branch | `develop/v3.2-freezeguard-i18n` |
| Working baseline before edits | `8eae7bcfb8944cb868e18c01ff123a34fa11c1aa` |
| English/French `.resx` XML, key and placeholder parity | Passed locally: 660/660 keys; 0 missing, extra, duplicate or placeholder mismatches |
| `git diff --check` | Passed before final expiry-history presentation update; rerun required before commit |
| Local C# build | Skipped: no .NET SDK (`dotnet --list-sdks` empty), no Visual Studio/MSBuild command or Visual Studio installation. No tools were installed. |
| WPF runtime, package installation, physical hardware and interactive tests | Untested locally |

### Actual Windows CI results (fill after the run)

| Check | Status / result |
|---|---|
| Community compile warnings/errors | Pending |
| Professional compile warnings/errors | Pending |
| Community regression modes | Pending; list PASS/SKIP/FAIL by name |
| Professional regression modes, including Ollama | Pending; list PASS/SKIP/FAIL by name |
| Localization, storage, dashboard and performance modes | Pending |
| French satellite in both build outputs and actual preview package | Pending |
| Community edition boundary and standard-user manifest | Pending |
| Preview package identity/version/experimental label | Pending |
| Hosted performance figures and test duration | Pending; include runner limitations |
| Synthetic screenshots | Pending; if produced, label as synthetic, not accessibility/DPI evidence |

## Changed files

Final inventory will be generated from the Phase 3C commit diff. Current source/workflow scope includes `.github/workflows/v32-preview.yml`, `.github/workflows/windows-build.yml`, `.github/workflows/store-package.yml`, `packaging/New-Msix.ps1`, `src/App.cs`, `src/SysHealthPro.csproj`, `src/FreezeGuardAnalysis.cs`, `src/FreezeGuardCore.cs`, `src/FreezeGuardDashboardData.cs`, `src/FreezeGuardDashboardTests.cs`, `src/FreezeGuardPanel.cs`, `src/FreezeGuardProviders.cs`, `src/FreezeGuardRegressionTests.cs`, `src/FreezeGuardStorage.cs`, `src/Resources/Strings.resx` and `src/Resources/Strings.fr.resx`; documentation includes this report and the acceptance/procedure/status files listed below.

## Known limitations and open engineering risks

- The Kernel-General event 12 marker is best-effort and can be unavailable, cleared, rolled over or reused. It is not a guaranteed unique boot ID and does not enable confirmed-freeze inference.
- Capacity ledger limits can eventually stop recording under pathological segment churn or a long session with many non-contiguous protected ranges. The stop is explicit; long-run physical behavior is unmeasured.
- The retention clock check cannot detect all clock changes that happen while the application is stopped. Age-based pruning errs toward keeping evidence; capacity recycling is ledgered.
- A hard OS, power or hardware hang can stop all user-mode monitoring and prevent final flush. WMI/Event Log calls may exceed their cancellation ability; global bounded worker budgets prevent unbounded retries but may leave telemetry unavailable.
- Hosted Windows results do not predict disk cache behavior, SSD/WMI availability, GPU counters, sleep/Fast Startup behavior, CPU overhead or WPF responsiveness on target hardware.
- No signed installation test, physical hardware session, practitioner translation review, interactive screen-reader/keyboard validation or real-DPI validation is claimed until performed.

## Recommended next phase

Do not begin Phase 4 from this change. First complete the release acceptance and physical test procedure in `RELEASE-ACCEPTANCE.md` and `PHYSICAL-TEST-PROCEDURE.md`, resolve any observed blockers, obtain practitioner/accessibility review, and perform signed installation validation through an approved route. FreezeGuard must remain informational and opt-in; Phase 3C adds no recovery automation.
