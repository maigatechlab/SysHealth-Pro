# Phase 1 — English / French localization validation

- Date: 2026-12-12
- Branch: `develop/v3.2-freezeguard-i18n`
- Status: implementation reviewed; local build/runtime acceptance is blocked, and branch CI results are pending.

## Work completed

- Added a central `ResourceManager` layer backed by shared English and French `.resx` catalogs. Each shared catalog has 393 entries. Professional-only local-AI strings are in a separate 19-entry English/French catalog; the Community build excludes that catalog. The French satellite uses culture fallback for `fr-CA` and `fr-FR`; the neutral English catalog serves `en-US` and `en-CA`.
- Added `System default`, `English`, and `Français` selection in the main toolbar. The choice is saved in the existing `preferences.json` under `language`; saving either language or history consent now merges the property and retains unrelated preferences. The UI explains that a restart applies the new language, in both English and French.
- The selected UI culture is set before constructing the WPF window. Regional formatting uses the selected culture for dates, decimal values, comparison output, and display timestamps. JSON/report model values retain their canonical English labels, stable severity codes, event identifiers, and ISO timestamps.
- Localized the dashboard and advanced tabs, status text, warnings, findings and recommendations covered by the catalogs, evidence field labels, battery states, monitoring text, history comparison, report headings and presentation, update search text, debugger disclosure, and the Professional local-AI prompt and common errors. The raw Windows event message is preserved verbatim.
- Added regression modes for resource key and placeholder parity, culture fallback and selection, numeric formatting, invariant assessment data, French HTML `lang`, selector persistence, preservation of existing preferences, and selection on a new process before creating the WPF window.
- Set the 3.2 development preview version to `3.2.0-preview.1`. Added a branch-specific preview workflow for separate Community and Professional build folders. The Community preview MSIX uses a `.Preview` package identity, package version `3.2.0.0`, four declared package resource languages, a `not approved for Store submission` description, and an explicitly unsigned preview artifact name. Packaging checks for the French satellite in the archive and extracts the executable manifest to verify `asInvoker`. The existing Community package workflow runs the preview build and regression tests on this branch but skips MSIX creation and upload; its 3.1.2 defaults remain unchanged elsewhere.
- Full diff review found a duplicate canonical `Unknown` key in the display map, which would have thrown during `Localization` static initialization. Removed the duplicate; the severity and value translations are identical in both catalogs.
- No FreezeGuard code was added. No Store installation, website, security setting, or external service was changed.

## Architecture and invariant data

`Localization.Get`, `Localization.Format`, `Localization.Present`, and `Localization.PresentTimestamp` are the reusable resource and presentation functions. `Localization.Apply` resolves the persisted choice and supported system culture before WPF startup. The display mapper translates canonical labels and finding templates without mutating the underlying `Report`, `Assessment`, event provider/channel/ID, severity, or parser output. JSON therefore remains culture-independent. HTML, TXT, and CSV use localized presentation; HTML sets `lang` to the selected culture and continues to encode report content.

The existing CHKDSK parser remains English-only. The safety tab now says so in both languages; missing or unrecognized fields still remain unknown. Raw event messages may be in the operating system's language and are intentionally not rewritten.

## Application architecture review

- `App.cs` owns process startup, main-window construction, the dashboard, scan lifecycle, progress and cancellation, and localized presentation of report rows. Localization initializes before the window is created.
- `Engine.cs` collects Windows inventory, event, storage, CHKDSK, and crash-dump evidence through read-only providers. `Report`, `Assessment`, metric and finding values retain canonical identifiers and English machine labels; `Localization.Present` translates known display values at the view/export boundary.
- `AdvancedPanel.cs` assembles the secondary tabs for history, guided troubleshooting, monitoring, WinDbg, updates, safety, and (Professional only) local AI. `Advanced.cs` owns local history and preferences, comparison, report serialization/export, update helpers, and the Professional local loopback AI request path.
- `IntegrationTests.cs` hosts parser, integration, WPF fixture, persistence, edition-boundary, and localization regression modes. The MSBuild project embeds the catalogs and emits French satellite resources; the preview and packaging workflows validate both editions and the French output.
- The shared catalog includes UI, assessment, evidence, report, and diagnostic presentation strings. Professional AI prompt/UI/error strings are isolated in `Resources/Professional` and excluded when `StoreBuild=true`, keeping Community AI-free. No FreezeGuard implementation was introduced.

## User-facing string and parser inventory

The reviewed string-bearing areas are the WPF header and toolbar; tab names and descriptions; scan progress, cancellation and errors; assessment titles, metric names/notes, severity and area labels, findings and actions; evidence section and field labels; history and comparison; monitor samples; troubleshooting checklist; WinDbg and update controls; Professional local-AI controls and prompt; confirmation/privacy text; and HTML, TXT, CSV, and JSON export paths. Most displayed labels and known finding templates now resolve through the resource layer. Technical names such as WMI classes, bugcheck symbols, WinDbg commands, provider names, event channels/IDs, and raw source text remain invariant by design. Some exception details and less common provider strings can still appear in English and need a full runtime audit.

Language-dependent diagnostic parsing remains present in two places:

- `Engine.ParseCheck` recognizes English CHKDSK output such as “Checking file system on”, “Windows has made corrections”, and the English summary lines. No French CHKDSK fixture or parser was added.
- `Assessment.Build` searches formatted event message text for English phrases and patterns including “fatal hardware error”, “corrected hardware error”, “Internal parity error”, “The bugcheck was”, `LiveKernelEvent`, `BlueScreen`, `Report Id`, and `P1`. Provider names and event IDs are invariant, but these message-text heuristics can miss evidence on a non-English Windows installation. Raw message text remains available; a missing match must not be interpreted as proof of absence.

## Actual checks and results

| Check | Result |
|---|---|
| Parse all four `.resx` files as XML; detect duplicate keys | PASS — 393 shared entries per language and 19 Professional-only entries per language; no duplicates |
| Compare English/French shared and Professional resource keys | PASS — exact key parity in both catalog pairs |
| Compare format placeholder indices for every resource | PASS — no mismatches |
| Check literal `Localization.Get` / `Format` references and display-map resource keys against the edition catalogs | PASS — all 379 static references resolve, including generated severity resource keys |
| Check display mapper for duplicate canonical keys | PASS — 216 unique literal mappings; the duplicate `Unknown` mapping found in diff review was removed |
| Verify preference merge and cross-process persistence paths | SOURCE REVIEW PASS — language writes merge into existing JSON properties and separate-process regression modes cover reload; runtime test not executed locally |
| Verify Community AI/resource exclusion | SOURCE REVIEW PASS — Professional resource manager, AI code, and catalog are guarded/excluded for `StoreBuild=true`; binary-level regression is configured but not run locally |
| Verify preview identity/version/artifact separation and package manifest transform | PASS — PowerShell fixture produced `.Preview` / `3.2.0.0`, explicit not-for-Store text, and `en-US`, `en-CA`, `fr-CA`, `fr-FR` resource declarations; actual MSIX not generated |
| Verify Community app manifest execution level | PASS — `src/app.store.manifest` declares `asInvoker` and `uiAccess=false`; packaging script extracts and checks the built executable manifest in CI |
| Verify both existing workflow test lists and development-branch gates | PASS — `windows-build` and `store-package` include the localization modes and `develop/**`; the package workflow builds PreviewBuild on this branch and skips package creation/upload |
| Parse `packaging/New-Msix.ps1` with the PowerShell parser | PASS — no syntax errors |
| `git diff --check` | PASS |
| Professional build | BLOCKED — `dotnet build` reports no .NET SDK. Legacy MSBuild 4.8.9221.0 fails before compilation with MSB4041 because this SDK-style project is not the legacy MSBuild 2003 project format |
| Community standard-user preview build | BLOCKED — same missing SDK; legacy MSBuild produces the same MSB4041 before compiling either edition |
| Existing Visual Studio / supported compiler discovery | NOT FOUND — no `vswhere`, registered Visual Studio instance, SDK directory, or VS MSBuild. The only `csc.exe` supports C# 5; this project requires C# 7.3 |
| C# self-tests and integration modes | NOT RUN — no compatible build tool produced an executable; regression modes are wired into all applicable Windows workflows |
| Satellite assembly in actual build output | NOT VERIFIED locally — build could not run; both Windows workflows check for `fr/SysHealthPro.resources.dll` |
| French resource in actual MSIX archive | NOT VERIFIED locally — no build output was available; the preview packaging script checks the archive entry |
| Real WPF launch, four-culture runtime, screenshots, screen reader, keyboard navigation, and 100/125/150/200% Windows DPI | NOT RUN — no build output was available. No screenshots were captured. |

`dotnet --list-sdks` returned no SDKs. The available `dotnet` host has .NET runtimes 6.0.36 and 8.0.21. A legacy MSBuild exists outside PATH at `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe` (version 4.8.9221.0), but running it against this project returned MSB4041 before compilation. `C:\Program Files (x86)\Microsoft Visual Studio\2019` exists as an empty directory; `vswhere`, Visual Studio setup instances, and VS MSBuild were not found. The available Framework `csc.exe` supports C# 5 only. No dependencies were installed.

## Changed files

- New: `src/Localization.cs`, `src/Resources/Strings.resx`, `src/Resources/Strings.fr.resx`, `src/Resources/Professional/Strings.resx`, `src/Resources/Professional/Strings.fr.resx`
- Updated application: `src/App.cs`, `src/AdvancedPanel.cs`, `src/Advanced.cs`, `src/Engine.cs`, `src/IntegrationTests.cs`, `src/SysHealthPro.csproj`
- Updated preview and packaging: `.github/workflows/v32-preview.yml`, `.github/workflows/windows-build.yml`, `.github/workflows/store-package.yml`, `packaging/New-Msix.ps1`
- Documentation: this report, `development/v3.2/PLAN.md`, and `development/v3.2/LOCALIZATION.md`

## Unresolved work and limits

- Phase 1 is not acceptance-complete until both editions build and run on Windows in `en-US`, `en-CA`, `fr-CA`, and `fr-FR`, including preference reload and actual package inspection.
- A complete string audit remains necessary. Some operating-system exception details, third-party update titles, raw OS event text, and less common provider fields can remain in their source language. The diagnostic display mappings cover the current known labels and templates but have not been exercised against every live provider result.
- French CHKDSK parsing has not been implemented or fixture-tested. The current limitation is explicit; a French scan must not be reported healthy based on English-only parsing.
- French terms have not yet received review by a bilingual IT practitioner. French WPF layout, automation names, screen-reader output, long text, print layout, keyboard navigation, and actual DPI scaling remain unverified.
- The preview MSIX is unsigned and was not generated here. The preview identity is separate from the certified Store identity; no package was installed or submitted.

## Next phase

First run the new Community and Professional Windows preview workflows and close the runtime/package gaps above. After Phase 1 is accepted, Phase 2 is the opt-in FreezeGuard recorder and deterministic incident classifier described in `FREEZEGUARD.md`, using fake providers and a fake clock. FreezeGuard UI, recovery guidance, and real hang simulation remain out of scope for this phase.
