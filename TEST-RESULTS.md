# Test Results

**Run date:** 2026-12-10
**Source:** `main` at `c2ed201` plus the uncommitted changes in this workspace.

This report records checks actually run on a Windows laptop. Machine identifiers, hardware values, event contents, counts, paths, and raw diagnostic data are intentionally omitted.

## Build and dependencies

- Confirmed the project targets .NET Framework 4.8, WPF, x64, and C# 7.3.
- The machine had no usable installed MSBuild/Visual Studio toolchain. A portable .NET SDK was used from a temporary directory; NuGet restore used an explicit package source because the per-user NuGet configuration had no package sources. No SDK was installed system-wide.
- Release builds succeeded for both the administrator and standard-user editions: **0 warnings, 0 errors** each.
- The standard-user edition was run. The administrator edition was compiled but not launched because its manifest requests elevation.

## Automated checks

- Parser, assessment, HTML/privacy, debugger-parser, comparison-guard, and new battery mapping self-tests: **passed**.
- Separate-process integration modes `write`, `read`, `ui`, and `scan`: **passed**.
- History checks covered empty history, save/replace, retention at 50 summaries, cross-process reload, deduplication, comparison deltas, and guards that suppress incomparable deltas.
- WPF startup and synthetic report binding: **passed**.
- Live read-only scan and export generation: **passed**; 13 sections were produced on this run. Provider availability varies by machine and privilege level.
- HTML checks verified disclosure markup, a restrictive local content-security policy, no script element, collapsed raw-evidence disclosure, and file persistence. A full browser-rendering/print check was not completed.
- Privacy-minimized text export was generated from the GUI and checked for identifying paths, IDs, exact dates, host information, and raw evidence; none were found in that export.

## Hardware and Windows cross-checks

- The standard-user GUI scan completed and its hardware inventory was cross-checked with read-only Windows CIM, Storage, Volume, and Event Viewer queries. The inventory categories matched the user-supplied device profile; detailed values and event data are omitted.
- Windows reported the physical disk as healthy, while reliability counters and some temperature data were unavailable. The app retained missing values as unknown. A healthy provider status is not a full SSD health or data-integrity test.
- The battery display regression was reproduced and fixed: the provider's oversized no-estimate runtime sentinel is now shown as unavailable with an explanation. Battery status code 2 is labeled as unknown while noting that the system has AC and the battery is not discharging; it is not presented as charging. The documented field units and status meaning are in [Microsoft's Win32_Battery reference](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-battery).
- CPU, GPU, RAM, BIOS, and battery inventory were observed. No CPU/GPU stress, memory test, firmware operation, driver operation, registry edit, or security-setting change was performed.
- WHEA/BSOD and other event evidence is historical and heuristic. Event counts and messages are omitted; no root cause is asserted. No real minidump was analyzed.

## GUI features exercised

- All ten tabs were visited. Scan, cancel, report export, history reload and comparison, troubleshooting checklist, monitor start/stop, synthetic debugger-output import, Windows Update search, local AI preview, and the safety/limitations view were exercised.
- Cancellation completed and retained the prior report. The before/after comparison correctly suppressed numerical deltas when coverage was capped.
- The Windows Update search completed after consent; no update was installed.
- Local AI preview produced a minimized summary. Ollama was not available locally, so model generation was not tested.
- WinDbg workflow and parsing were tested with synthetic debugger text only. No actual dump analysis was performed.
- Live CPU/RAM sampling worked. Optional storage temperature retrieval returned a provider error, and CPU/GPU temperatures were not measured.

## Scope limits and disposition

This was a standard-user run on one machine, not a signed-release validation or a broad hardware compatibility test. Some protected crash-dump and storage telemetry can require additional access or provider support. No privileged launch was performed. Changes remain local and uncommitted; nothing was pushed to GitHub.

## Phase 2 addendum — 2026-12-10

### Builds and automated regression suite

- Rebuilt x64 Release administrator and Community editions from the final Phase 2 source: **0 warnings, 0 errors** for each.
- The Community self-test and all 13 integration modes passed: history write/read, corrupt history, preference enable/reload/disable across processes, concurrent writers, synthetic HTML, deterministic early/late cancellation, unavailable Ollama, WPF binding/auto-save behavior, and a live read-only scan/export.
- The suite verified 50-entry history retention, no lost entries in a two-process write race, malformed/oversized history preservation, and Unknown status for unavailable diagnostic data.
- The administrator edition was not launched. Windows canceled the UAC elevation request; no elevated scan was performed.

### Runtime and browser checks

- The Community GUI completed three repeated read-only scans in the earlier session and a final live scan on the rebuilt binary; it remained responsive enough to navigate between tabs. Automatic history saving was off during these live scans, so they did not persist machine summaries. Synthetic UI integration checks separately verified that enabling auto-save persists summaries and the preference across process restarts, and that disabling it prevents later saves.
- The first Phase 2 Cancel click raced a scan that had already completed, so it did not verify cancellation through the live button. The new deterministic early and late engine cancellation integration modes both passed. The prior successful GUI cancellation result from the earlier phase is preserved above.
- Working-set observations were spot checks across different app states, not a controlled peak-memory or leak study; device-specific values are omitted.
- Edge rendered the synthetic interactive HTML report. The injected script was displayed as escaped text, not executed. The Edge print preview rendered two pages with Save as PDF selected. Edge headless produced a synthetic two-page PDF (PDF signature and two page objects confirmed); the native Save As dialog could not be completed through the automation surface, and the saved pages were not visually reviewed. Thus the print layout preview was checked, while end-to-end printing through the interactive dialog remains incomplete.
- At 100% display scale, all ten tabs remained visible and readable; maximize and restore worked. Drag-resizing the window was inconclusive. No Windows display or registry setting was changed; 125%, 150%, and 200% scaling were not tested. Accessibility was reviewed only through visual navigation and the automated WPF binding smoke test; no screen-reader or keyboard-only audit was run.

### Optional integrations and privacy

- WinDbg is installed and opened. Selecting an existing real Windows minidump in the standard-user WinDbg app returned an access-denied message. The dump was not loaded or analyzed, and WinDbg was not elevated.
- Ollama was not installed and its loopback port was not listening. The synthetic unavailable-service regression passed; no actual model generation occurred.
- Synthetic tests passed for storage-health severity, WHEA severity/APIC grouping, WER GUID deduplication, unavailable WER identifiers, HTML encoding, CSV formula-injection defense, and monitor missing/invalid values.
- The physical-disk Warning severity was corrected from High to Warning. If every captured WER record lacks a usable report ID, the distinct-ID metric now reads Unknown.
- No personal diagnostic values, credentials, raw dump data, or hardware identifiers were added to tracked files. All changes remain local; no commit or push was made.

### Disposition

The proposed v3.1.0-beta is **not release-ready**. Remaining gates include the canceled administrator runtime check, access-appropriate real dump analysis, visual review of saved PDF pages, high-DPI layout checks, trusted signing/Smart App Control validation, and broader independent testing. These limitations are not failures of the Community automated suite, but they prevent a beta-readiness claim.

## Phase 3 addendum — 2026-12-10

### Builds and regression suite

- Rebuilt the x64 Release administrator and Community editions after the final code changes: **0 warnings, 0 errors** for each.
- The Community self-test and all 14 integration modes passed: history write/read, corrupted history, preference write/reload/off, concurrent writers, synthetic HTML, early/late cancellation, unavailable Ollama, LocalAI protocol validation, monitor UI lifecycle, and live scan/export.
- The concurrent history regression initially reproduced a transient `File.Replace` failure. A bounded retry while holding the existing cross-process mutex was added; the complete rerun passed, including the two-process writer race.
- A later sandboxed rerun was blocked by `UnauthorizedAccessException` on `File.Replace`; a direct PowerShell replacement probe hit the same sandbox denial. The complete 14-mode suite was rerun outside the sandbox using synthetic data and passed.
- LocalAI protocol tests exercised the fixed loopback destination, minimized synthetic payload, malformed and missing responses, unavailable model, timeout, and cancellation. No external AI endpoint was used.

### Physical-device runtime checks

- The Community edition completed three consecutive standard-user diagnostic scans and remained responsive. Working-set observations were not a controlled peak-memory or long-duration leak study; device-specific timings and values are omitted.
- Live monitoring produced CPU/RAM samples. After Stop, the sample count did not increase during a further six-second observation. The Community process exited after the window was closed; the already-running elevated Professional window remained open.
- Storage temperature sampling returned a provider `ManagementException`; SSD temperature remained Unknown/unavailable. CPU/GPU temperatures were not measured, and no stress test was run.
- The live Findings view distinguished Unknown fields from provider-reported health and showed historical-event wording. Protected crash-dump inventory access was denied in the standard-user run. No raw live report or machine-specific values were added to tracked files.

### Administrator, scaling, and UI status

- The Professional Edition process was running with its administrator title, but the visible window still showed “Ready — no scan performed.” The user reported clicking Run full diagnostics and seeing completion, but that report could not be verified against the window or a generated result. Elevated-versus-standard coverage, protected event-log access, reliability counters, and dump access therefore remain **unverified**; no successful elevated scan is claimed.
- Windows Settings and Control Panel did not expose targetable windows through the UI helper, so the approved 125%, 150%, and 200% scaling pass could not be performed. No display setting was changed. An earlier read-only WMI query returned 144 DPI (nominally 150%), but a repeat query returned no rows; the current scale is therefore unverified and conflicts with the earlier Phase 2 note of 100%.
- At the available desktop size, keyboard Tab navigation reached the main controls and tab strip, Right Arrow selected Findings, the Findings table scrolled, and maximize/restore worked. The report layout remained usable at restored and maximized sizes. This was not a screen-reader audit or a test at the requested scale factors.

### Optional integrations and privacy

- The official Ollama installer was Authenticode-valid, launched with the user's approval, and its UAC prompt was accepted by the user. It remained active without a visible window and produced no Ollama executable, service, or listener on port 11434. After separate user approval, both stalled installer processes were stopped. No model was downloaded, no actual inference was performed, and no diagnostic summary was sent to an AI service.
- WinDbg is installed, but the existing protected dump remained inaccessible to the standard-user debugger. No elevated WinDbg launch was approved in this phase; real dump, bugcheck, module, and failure-bucket analysis remain untested. Synthetic parser coverage passed.
- HTML encoding, CSV formula-injection, minimized export, missing-data, WHEA/APIC grouping, WER deduplication, and severity regression checks remain covered by the passing synthetic suite. Phase 3 did not complete a new native Edge print-to-PDF save or visually inspect saved PDF pages.
- No commit or push was made. All changes remain local.

### Release disposition

No new release-blocking Community scan defect was reproduced. The history replacement race was a confirmed defect and is fixed with a regression test. The LocalAI cancellation and monitor shutdown paths are also covered by regression tests. Actual Ollama inference and real-dump WinDbg analysis are optional integrations whose runtime behavior remains unvalidated; they must stay clearly identified as optional/experimental.

The proposed v3.1.0-beta is **not ready for public beta recommendation**. The main open validation gates are a verifiable elevated Professional scan, the requested scaling checks, end-to-end PDF save and visual review, and the intended unsigned/signed distribution and Smart App Control posture. This recommendation reflects incomplete release validation, not a failed Community regression suite.

## Phase 4 targeted release preparation — 2026-12-10

### Final builds and automated checks

- Downloaded the official portable .NET SDK 10.0.405 after the user approved the toolchain download. It remained in a temporary workspace directory; no system-wide SDK installation was performed. Restore used only the .NET Framework 4.8 reference package needed for the existing project.
- Rebuilt the final x64 Release Community and Professional editions after the SSD-provider and PDF-pagination corrections: **0 warnings, 0 errors** each.
- The Community self-test (`--self-test tests/chkdsk-fixture.txt`) exited successfully. All 16 Community integration modes passed after the final source change: history, corrupted-data handling, preferences, concurrent writes, synthetic HTML/PDF, simulated layout, cancellation, unavailable Ollama, LocalAI protocol errors, WPF lifecycle, and a live read-only scan/export.
- The final synthetic PDF passed signature, EOF, and two-page-object checks. Both rendered pages were visually reviewed after fixing a finding card that previously split across pages. The final pages showed complete, unclipped cards and readable text; the sparse synthetic fixture leaves unused space on page two. No machine data was used for the PDF.
- Simulated WPF viewport checks passed at 100%, 125%, 150%, and 200% using a fixed 1600×1080 device-pixel viewport mapped to 1600×1080, 1280×864, 1067×720, and 800×540 DIPs. All ten tabs and primary controls remained within the client bounds. These are layout simulations, not actual Windows DPI scaling tests. No Windows display configuration was changed.

### Provider handling, optional integrations, and release workflow

- Provider failures now produce safe, specific status text without copying exception messages that could contain paths. Missing SSD temperature is explicitly Unavailable; missing, duplicate, errored, or partial reliability counters are Unknown/Unavailable rather than zero or healthy. Synthetic regression checks cover those cases.
- Final diff review found that the successful single-counter path dereferenced an optional `CounterError` key and could mark the whole disk section unavailable. The read now handles a missing key as success; a regression check for that path passed in the final rerun.
- The WinDbg and Ollama panels are labeled experimental. Missing dependencies leave the rest of the app available; the app does not install WinDbg/Ollama or download a model. No Ollama model was installed or run, and no real dump was analyzed.
- Development pushes still build unsigned artifacts but no longer create beta releases. Beta publication requires a manual workflow dispatch on a tag matching `vX.Y.Z-beta[.N]`, the `publish_beta` input, and the `beta-release-approval` environment. The environment's required-reviewer settings are repository configuration and could not be verified from the local workspace.
- A targeted scan of this report found no personal file paths, UNC paths, email addresses, GUIDs, credentials, raw event entries, crash-dump output, or machine identifiers. Live scan reports were kept only in temporary test data and are not included here or tracked.

### Professional scan diagnosis and edition readiness

- The earlier “Ready — no scan performed” state was not evidence of a diagnostic provider failure. The previous desktop automation attempt failed with `GetCursorPos: Access is denied`, and the elevated window could not be enumerated for inspection. Source behavior sets “Scanning: preparing read-only providers…” immediately when the Run action enters the handler, then shows “Scan complete — Elevated” only after `Engine.Scan` returns. This points to an automation/input execution limitation; without a captured result, the earlier run cannot establish that a scan reached the app.
- The operator reported a completed elevated scan on the earlier build and confirmed they are rerunning the final rebuilt Professional binary. The desktop inspector still cannot see the elevated window; cropped title/status evidence for the final binary is pending, so elevated runtime coverage is not yet independently verified.
- **Community readiness:** build, self-test, 16-mode integration suite, live standard-user scan/export, synthetic PDF generation and visual review, and simulated layout checks pass. This is suitable for continued internal QA, not public release. Actual Windows DPI coverage, trusted signing/Smart App Control validation, and broader independent hardware testing remain open.
- **Professional readiness:** build and the shared automated suite pass. The operator reported a completed scan on the earlier build and is rerunning the final binary; final elevated completion evidence remains pending. Signing/trust and broader compatibility checks also remain open.

### Release disposition

No commit, tag, or push was created. The beta candidate remains unreleased and is **not ready for public release recommendation** while elevated-scan evidence, actual Windows DPI validation, trusted distribution validation, and broader independent testing remain open. The synthetic PDF pagination defect was confirmed and corrected in the candidate source.

## GitHub review follow-up — candidate CI (not a new local test run)

The preceding phase entries describe historical local runs before the development branch was pushed. The candidate is now preserved on GitHub. The new lossless two-writer regression checks all 40 expected records below the 50-entry cap; the existing capped test now checks expected membership, mandatory recent entries and per-writer order. Both workflows run 17 modes and distinguish optional skips from passes. These changes have not yet been executed in this review. Beta publication is disabled in the candidate workflow because the environment reviewer configuration could not be independently verified; re-enabling publication requires a separate reviewed change. No merge or beta release is authorized by this follow-up.

## Store identity and CI follow-up

The previous GitHub candidate runs compiled both editions and passed the strengthened 40-write and capped history races, but failed the simulated layout mode because the runner desktop clamped the requested 100% viewport. The remaining modes and MSIX packaging did not run. The follow-up distinguishes a clamped viewport from an actual layout assertion failure: completed viewports still run their original assertions, and the overall simulated mode is explicitly skipped if any requested viewport cannot be reached. No actual Windows DPI test is claimed. Both workflows recognize this skip. Registered Partner Center package identity defaults are now used, and the packaging script checks the generated MSIX manifest against the requested identity, publisher, display name, version and architecture. These changes await CI execution; signing and Store certification remain pending.

## Store-only feature separation (pending new CI)

The preceding official-identity 3.1.0.0 Community CI build passed 16 modes, skipped the clamped simulated layout mode, and generated an unsigned MSIX. The 3.1.1.0 follow-up removes the inference UI, HTTP methods and AI-specific tests from the Store build at compile time; Professional retains them. The Community workflow now runs 16 modes (including the edition boundary), Professional runs 18. New checks assert exact tab headers, compiled method presence/absence, no Store HTTP assembly reference, and no excluded endpoint/UI markers in the packaged executable. These changes await execution; prior results do not establish that the new binary passes. No merge, tag, signing or Store submission is authorized.

The first edition-separated CI run passed both Professional workflows but failed Community compilation (CS0103) because the shared synthetic history fixture was accidentally inside the Professional-only preprocessor block. The follow-up moves only that shared fixture outside the guard; the inference client and its tests remain excluded. New CI execution is required before using the Store package.

## Version 3.1.2 branding maintenance — 2026-12-12

### Builds and regression results

- Built the production Community and Professional x64 Release editions after the final source change: **0 warnings and 0 errors** each. Community assembly/product version is 3.1.2.0 and the UI/report version is 3.1.2. Professional remains the 3.1.0-beta development preview with its administrator manifest.
- Community parser self-test passed; all **17/17** Community integration modes passed with no skips. This includes assertions for the 3.1.2 title/report version, nine-tab edition boundary, Ollama exclusion, removal of the stale Store certification-pending message, native executable icon, WPF icon load, synthetic PDF save, simulated layout, and read-only scan/export.
- Professional parser self-test passed; all **19/19** Professional integration modes passed with no skips using a temporary test-only copy of the same source and an `asInvoker` manifest. Its production binary still requires administrator rights. The test copy covered the ten-tab boundary, experimental Ollama-unavailable/protocol paths, icon checks, synthetic PDF/layout, and a standard-user live scan/export; it does not establish elevated Professional scan behavior.
- The icon regression extracted an icon from each built executable and loaded the WPF window icon at 256x256. It decoded all seven embedded resource frames: 16, 24, 32, 48, 64, 128, and 256 pixels.
- WPF layout simulation passed at 100%, 125%, 150%, and 200% by mapping a fixed 1600x1080 device-pixel viewport to DIPs. These remain simulated layout checks; actual Windows DPI scaling was not measured and no display setting was changed.
- The saved-PDF integration check rendered synthetic-only report data and verified the PDF signature, EOF marker, and page objects. It passed in both editions; visual page review was not repeated in this branding-only pass.

### Packaging, screenshots, and privacy

- The MSIX staging script now derives the Store logos from the official `Store-Icon-300.png`, and both executable builds use the same shield branding. The approved portable .NET SDK and net48 reference pack were downloaded only for local validation; no system-wide SDK install was made. Package creation was not run because Windows SDK `MakeAppx.exe` is unavailable, so package-level logos and manifest were not validated in an MSIX. No packaging dependency was installed, and no MSIX was submitted or installed.
- Actual local app-window screenshots are saved under `store-assets/screenshots`: Community overview (1280x689), Community limitations (759x503), and Professional QA-only preview (1280x689). The Professional image is from the non-elevated test copy and is not evidence of an elevated scan. The screenshots show the new window icon and contain no diagnostic results.
- This entry contains summary counts only. It includes no machine identifiers, usernames, personal file paths, raw event logs, credentials, or crash dump contents. Live scan outputs and generated test reports stayed in the temporary QA directory, which was removed after validation; none were added to tracked documentation.

### Readiness

- **Community:** build, parser test, integration suite, icon verification, and version metadata pass. The current MSIX candidate remains unreleased; package-level logo/manifest verification, trusted distribution/Store certification, actual Windows DPI checks, and broader independent device testing remain open.
- **Professional:** production build and Professional-code regression suite pass. The Professional suite used an `asInvoker` test copy because repeated UAC prompts interrupted process automation; the production elevated flow and an elevated scan on this build remain unverified. Signing/trust and broader compatibility checks remain open.

No commit, push, merge, tag, Store installation, or publication was made in this maintenance pass.
