# Phase 3B — Bilingual FreezeGuard Dashboard Validation

## Status

This report describes Phase 3B on `develop/v3.2-freezeguard-i18n`. The automated Windows gate passed on commit `83c30f42ef610a030992eda38e1c4672ba995ad1`; this is not a release approval. The Phase 3A automated baseline passed at `f29b6c750209deac4696b2f1be6100d2fbd8f062`. Phase 3B uses application version `3.2.0-preview.5`, package version `3.2.4.0`, and independent `MaigaTechLab.SysHealthPro.Preview` identity. The generated artifact is unsigned and explicitly labeled experimental and not approved for Store submission.

Actual runs:

- [SysHealth Pro 3.2 bilingual preview, run #29](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49094434066), commit `83c30f4`: passed Community and Professional builds, combined regression modes, French satellite/package checks, and preview MSIX inspection. Both builds reported 0 warnings and 0 errors.
- [Windows build and parser tests, run #46](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49094196321), commit `2a4f55e`: passed build and regression workflow; one `layout-simulated` skip. The application sources are unchanged between this commit and `83c30f4`; the latter changes only the preview workflow's PASS-line result expression.
- [Community MSIX build, run #44](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49094196260), commit `2a4f55e`: passed Community build/regression workflow; one `layout-simulated` skip. The actual experimental Community MSIX was produced and inspected by run #29.

Physical-device, representative-performance, interactive accessibility, real-DPI, French practitioner and signed-installation checks remain unpassed release gates.

## Architecture and behavior

- `FreezeGuardPanel` adds a localized WPF tab in both editions. It uses the existing `ResourceManager` catalogs and `Advanced.FreezeGuardDataPath`; all data refresh and export file writes run off the dispatcher. A two-second dispatcher timer does not start overlapping refreshes and is active only while recording.
- Recording remains disabled until the user presses Start and approves a localized consent dialog. It discloses the preview-local path, CPU/memory/disk/GPU/SSD/power/UI-probe/event metadata, exclusions, retention/cap, resource use, limitations, local-only handling and stop-on-close behavior. No service, task, startup registration or network submission is added.
- The panel presents recording state/duration, last durable sample, provider state and sample age, unavailable or partial values, metrics, history, correlated and historical event details, missing evidence, alternatives, data coverage, storage inventory and safety guidance. Active sessions are labeled as active with classification pending; incident export is disabled until a session ends.
- A structured manual observation form stores an optional date/time and eight Yes/No/Unknown/Not tried responses. It does not collect free text, application names or document contents. Observations are kept separately from recorder telemetry and are not automatically transmitted.
- Explicit deletion requires confirmation, refuses a busy recorder writer lock, verifies the recorder leaf and rejects reparse points. It deletes only recorder-owned segment/observation files; corrupt files are included only after explicit confirmation. Retention remains the recorder's configured target (24 h) and maximum (50 MiB), not a user-adjustable setting in this build.
- HTML output encodes report text and sets a restrictive content-security policy. CSV uses the existing formula-injection-safe quoting helper. TXT and CSV presentation is localized; JSON carries invariant codes and bounded allowlisted metrics/event fields. Exports are initiated by the user.
- `App.OnClosing` waits asynchronously for a recorder start operation and bounded stop/disposal; it does not synchronously wait on the WPF dispatcher. The dashboard only reports a clean stop when the recorder confirms a durable stop marker; otherwise it reports an unconfirmed stop.

## Data and privacy

Persistent records continue to use the Phase 2/3A version-1 append-only `.fgs` segment format and recorder writer lock. New user observations use `manual-observations-v1.json`, an atomic bounded local file with at most 50 records and a 1 MiB limit. The observation data contains schema/version, GUID, UTC creation timestamp, optional approximate local date/time, and only the eight fixed response codes. Values are normalized on read; malformed content is rejected and preserved. Temp files are uniquely named and bounded by the containing leaf.

No raw event XML or formatted event messages are exported by the dashboard. Report event metadata is drawn from the recorder allowlist and capped/deduplicated. No username, document content, process name, command line, file path from event records, device serial or memory dump is collected. No encryption-at-rest claim is made. Files use the current user's preview-specific local application data directory. Existing production history/preferences are neither migrated nor overwritten. Manual and incident exports are never automatic.

The code paths explicitly reject an unexpected recorder root, child directories and reparse points. A writer lock coordinates recorder-owned deletion with recording processes. Observation writes also use a named mutex and atomic replacement. Concurrent observation saving versus explicit deletion, disk failure during export, and non-cooperating filesystem filters remain engineering limits to verify on Windows.

## Changed files

Changed files from the Phase 3A baseline through the validated Phase 3B head:

- `.github/workflows/store-package.yml`, `.github/workflows/v32-preview.yml`, `.github/workflows/windows-build.yml` — regression modes, preview artifact/package checks, branch filters and current GitHub Actions action majors.
- `packaging/New-Msix.ps1` — experimental Community preview filename/labels and embedded `asInvoker`/`uiAccess=false` assertion.
- `src/App.cs`, `src/Engine.cs`, `src/SysHealthPro.csproj` — edition tab construction, async close coordination, preview/report version and preview build metadata.
- `src/FreezeGuardCore.cs`, `src/FreezeGuardPanel.cs` — durable stop status and the localized dashboard, consent, incident/history, observations, storage and report UI.
- `src/FreezeGuardDashboardData.cs` — bounded observation storage, malformed-data handling, storage inventory/deletion and localized report builders.
- `src/FreezeGuardDashboardTests.cs`, `src/FreezeGuardRegressionTests.cs`, `src/IntegrationTests.cs` — dashboard, resource, lock, lifecycle, provider, performance, report and edition regressions.
- `src/Resources/Strings.resx`, `src/Resources/Strings.fr.resx` — English and French dashboard catalogs.
- `development/v3.2/PLAN.md`, `development/v3.2/FREEZEGUARD.md`, `development/v3.2/LOCALIZATION.md`, and this report — current status, validation evidence and remaining gates.

## Tests and results

### Locally completed checks

| Check | Result | Evidence |
|---|---|---|
| English/French shared resource key parity | Passed | Local XML check: 635 keys per catalog; 0 key differences and 0 duplicate keys. CI localization regression passed placeholder parity. |
| Dashboard/report resource references and culture behavior | Passed | CI localization and dashboard modes passed in Community and Professional for English/French, including four supported cultures and localized reports. |
| Whitespace/error check | Passed | Final `git diff --check` returned 0 after documentation updates. |
| Local .NET Framework/WPF build | Skipped / unavailable | This machine has no .NET SDK or Visual Studio MSBuild. The installed .NET Framework compiler is C# 5 and cannot compile this C# 7.3 project. No dependencies were installed. |

### Windows CI — actual results

| Check | Result | Evidence |
|---|---|---|
| Community/Professional compilation | Passed | Run #29 rebuilt both editions; each reported 0 warnings and 0 errors. |
| Community regressions | Passed with skip | 28 modes passed, 0 failed; `layout-simulated` skipped because the hosted desktop clamped a requested viewport. |
| Professional regressions | Passed with skip | 30 modes passed, 0 failed, including both Ollama regression modes; `layout-simulated` skipped for the same hosted-desktop limitation. |
| FreezeGuard core/dashboard/provider coverage | Passed | Both editions passed core lifecycle, heartbeat, provider smoke, dashboard consent/storage/deletion/observation/export and performance modes. Provider smoke returned CPU Partial, memory Confirmed, disk Partial, GPU Confirmed, SSD Unavailable, power Partial and events Confirmed; unavailable data was not treated as a test failure. |
| Localization and diagnostic consistency | Passed | Both editions passed resource/placeholder, en-US/en-CA/fr-CA/fr-FR, CHKDSK, structured-event, diagnostic-parity and localized-report modes. |
| Preview storage isolation and Community edition boundary | Passed | Preview path isolation passed; Community had no inference methods/HTTP reference or Professional resources in its executable/French satellite. Professional retained its expected tab set and experimental AI functionality. |
| French build/package resources | Passed | CI verified `fr/SysHealthPro.resources.dll` in both build outputs and in the generated preview MSIX. The package declares `en-US`, `en-CA`, `fr-CA`, and `fr-FR`. |
| Preview package identity and privilege | Passed | Community MSIX `SysHealthPro-v3.2.0-preview.5-community-x64-package-3.2.4.0-EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE.msix`: identity `MaigaTechLab.SysHealthPro.Preview`, version `3.2.4.0`, x64. Packaging extracted and checked the Community executable manifest (`asInvoker`, `uiAccess=false`); package inspection confirmed experimental display/description and a not-for-Store filename. No package was signed or installed. |
| Synthetic screenshot | Generated and uploaded | Dashboard test emitted `freeze-guard-dashboard-synthetic.png`; run #29's artifact `SysHealthPro-v3.2.0-preview.5-community-and-professional-EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE` is [available here](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49094434066/artifacts/16667877536) with Community/Professional preview outputs. Synthetic WPF render only; no accessibility or real-DPI validation. |
| GitHub Actions result validation | Passed after workflow fix | Run #29 includes the fix that correctly accepts a regression mode emitting both `MEASURED:` and `PASS:` lines. |

### Hosted-runner performance measurements

`freezeguard-perf` recorded for 12.11 seconds in each edition. Community reported 0.156 s process CPU (1.29 core-equivalent %), 6,266,880-byte private-memory delta, 18,104,320-byte working-set delta, 1 segment, 15,095 persisted bytes (1,246.8 B/s) and 7 telemetry records. Professional reported 0.156 s CPU (1.29 core-equivalent %), 6,311,936-byte private-memory delta, 18,239,488-byte working-set delta, 1 segment, 15,095 bytes (1,246.2 B/s) and 7 telemetry records. These are hosted-runner measurements for a short synthetic session, not representative-device performance guarantees or physical-hardware acceptance.

### Resolved CI findings

Earlier Phase 3B runs failed and were corrected before the final pass: missing WPF test namespace (and an unawaited close-path dispatcher operation), an unshown synthetic WPF owner, a same-thread reentrant mutex fixture, an HTML assertion searching entity-encoded French, malformed observation JSON throwing `ArgumentException`, stale preview report-version defaults, a heartbeat test synchronized on unrelated clock timeouts, and workflow PASS detection rejecting mixed measurement/result output. Final run #29 had 0 failing modes. Earlier failed attempts are not reported as final passes.

## Workflow maintenance

The Store/package workflow's `checkout`, `setup-msbuild` and `upload-artifact` actions were advanced to the majors already used by the 3.2 Windows workflows (`checkout@v7`, `setup-msbuild@v3`, `upload-artifact@v6`). This is a targeted runner compatibility update for the GitHub Actions Node 20 retirement, not an application dependency change. The Store package version default and certified identity remain the existing 3.1.2 values; the development branch guard skips Store-style MSIX creation. The separate preview workflow emits only the explicitly labeled preview identity/artifact.

## Known limitations and release gates

- Hosted Windows tests do not establish physical-hardware reliability, sampling overhead on representative devices, sleep/hibernation/Fast Startup behavior or real storage saturation.
- No interactive screen-reader, keyboard-only, real DPI/scaling, human French practitioner or signed installation validation is claimed here.
- Some Windows event logs and GPU/SSD telemetry may be unavailable. A last-durable sample can be stale, partial or absent. A user-mode recorder cannot guarantee the final sample during a hard OS/device hang.
- Clean stop means a durable stop marker was acknowledged, not that prior measurements are complete. An unconfirmed stop can leave the session classified as interrupted.
- WPF's synthetic screenshot test at a fixed 96-DPI render target is a layout artifact only, not a system DPI or accessibility test.
- The retention period and storage cap are displayed but not user-configurable. Corrupt evidence remains until explicitly deleted; there is no individual-file deletion or automatic report export.
- FreezeGuard classifications remain cautious evidence classifications, not root-cause or hardware-failure diagnoses. Current best-effort boot identity does not establish a unique boot and cannot support strong same-boot freeze inference.

## Recommended next implementation stage

The automated Phase 3B gate has passed. Do not add automated recovery. Complete the physical-device, representative-performance, interactive accessibility, real DPI, French practitioner and signed-installation acceptance gates on approved, representative systems. Then consider a separately scoped Phase 4 focused on evidence review and diagnostics quality (including user-adjustable retention and additional verified event/provider schemas), with independent privacy and compatibility review. Any future recovery action or background watchdog requires separate explicit approval and design.
