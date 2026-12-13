# Phase 3B — Bilingual FreezeGuard Dashboard Validation

## Status

This report describes the Phase 3B dashboard implementation on `develop/v3.2-freezeguard-i18n`. It is not a release approval. The Phase 3A automated baseline passed at `f29b6c750209deac4696b2f1be6100d2fbd8f062`; this Phase 3B change is assigned application version `3.2.0-preview.5` and preview package version `3.2.4.0`, using the independent `MaigaTechLab.SysHealthPro.Preview` identity. It is labeled experimental, unsigned and not for Store submission.

The Phase 3B Windows Actions run has not yet been observed at the time this draft was prepared. Results below deliberately separate local checks, CI-pending checks, skipped checks and release gates. This section must be updated from the actual workflow logs and artifacts after push.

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

Expected Phase 3B implementation and workflow inventory:

- `.github/workflows/store-package.yml`, `.github/workflows/v32-preview.yml`, `.github/workflows/windows-build.yml` — branch validation modes, resource/package checks, experimental artifacts and Node-runtime-compatible action majors.
- `packaging/New-Msix.ps1` — preview MSIX filename and experimental labels.
- `src/App.cs` — edition tab count, dashboard construction and asynchronous close coordination.
- `src/FreezeGuardCore.cs` — dashboard use of the recorder's asynchronous, durable lifecycle result.
- `src/FreezeGuardDashboardData.cs` — bounded manual observations, storage inventory/deletion and localized report builders.
- `src/FreezeGuardDashboardTests.cs` — WPF/dashboard, consent, storage, observation, export and hosted-runner measurement regressions.
- `src/FreezeGuardPanel.cs` — localized dashboard, consent, incident/history/observation/storage/report UI.
- `src/IntegrationTests.cs` — dashboard and performance test modes.
- `src/Resources/Strings.resx`, `src/Resources/Strings.fr.resx` — English and French dashboard catalogs.
- `src/SysHealthPro.csproj` — preview defaults and version metadata.

Documentation follow-up: `PLAN.md`, `FREEZEGUARD.md`, `LOCALIZATION.md`, and this report.

## Tests and results

### Locally completed checks

| Check | Result | Evidence |
|---|---|---|
| English/French shared resource key parity | Passed | PowerShell XML check: 612 keys in each catalog; no missing, extra or duplicate keys; no placeholder-index mismatches. |
| Literal resource references in new dashboard code | Passed | Static check of `FreezeGuardPanel.cs`, `FreezeGuardDashboardData.cs`, and `FreezeGuardDashboardTests.cs`: 186 literal `Get`/`Format` references, zero unresolved catalog keys. |
| Whitespace/error check | Passed | `git diff --check` returned 0 before the final stop-confirmation changes; rerun required for the final tree. |
| Local .NET Framework/WPF build | Skipped / unavailable | This machine has no .NET SDK or Visual Studio MSBuild. The installed .NET Framework compiler is C# 5 and cannot compile this C# 7.3 project. No dependencies were installed. |

### Windows CI — pending observation

| Check | Result | Required evidence |
|---|---|---|
| Community/Professional compilation | Pending | Exact build logs and warning/error counts from the Phase 3B Windows runs. |
| Existing integration modes and edition boundaries | Pending | Per-edition PASS/SKIP/FAIL step summaries. |
| New dashboard lifecycle, consent, deletion, report and observations | Pending | `freezeguard-dashboard` logs, in each edition. |
| Controlled provider/performance run | Pending | `freezeguard-perf` `MEASURED:` lines, duration, CPU/memory/write volume and sample count. Hosted runner is not physical hardware. |
| French satellite and Community AI exclusion | Pending | Both build outputs and MSIX inspection; Professional AI regression modes. |
| Preview MSIX identity, standard-user privilege and experimental markings | Pending | Actual package inspection for `.Preview` identity, package version `3.2.4.0`, `asInvoker`, `uiAccess=false`, French satellite and explicit not-for-Store metadata. |
| Synthetic dashboard screenshots | Pending | If emitted, artifact screenshots are synthetic WPF renders only; no real display/DPI/accessibility claim. |

When CI is complete, replace this pending table with actual run links, counts, logs, artifact identity and measured values. A skipped check is not a pass.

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

After the automated Phase 3B gate passes, do not add automated recovery. Complete the physical-device, performance, interactive accessibility, real DPI, French practitioner and signed-installation acceptance gates on approved, representative systems. Then consider a separately scoped Phase 4 focused on evidence review and diagnostics quality (including user-adjustable retention and additional verified event/provider schemas), with independent privacy and compatibility review. Any future recovery action or background watchdog requires separate explicit approval and design.
