# Changelog

## Community v3.1.2 — certified private Store update

- Align the Community application version to 3.1.2 and its MSIX version to 3.1.2.0; Professional remains the existing development preview.
- Add the official shield artwork as a seven-size Windows icon, embedded in the executable and loaded by the WPF main window.
- Use the same official branded shield for Community and Professional executable and MSIX assets.
- Remove the stale certification-pending notice from the Community app while retaining its standard-user and protected-provider limitations.
- Add executable-icon/WPF resource regression coverage to both edition test workflows and guard the Community limitations page against stale certification-pending text.
- Preserve the Community compile-time exclusion of Ollama and the existing security and privacy boundaries.

Both editions build with zero warnings and errors; Community passed 17 integration modes and the Professional QA copy passed 19. The Professional QA copy used an `asInvoker` manifest to avoid repeating elevation prompts; the production Professional build keeps its administrator manifest. MSIX logo generation is configured to use the official icon, but packaging could not be run because Windows SDK `MakeAppx.exe` is unavailable. See [TEST-RESULTS.md](TEST-RESULTS.md). Subsequent GitHub CI generated the official-identity MSIX 3.1.2.0; Microsoft certification passed and the update was published to the configured private audience. The maintainer confirmed the corrected title bar. No GitHub release tag or public worldwide Store launch has been made.

## Proposed v3.1.0-beta — unreleased

This is an unreleased development candidate. Source commits are preserved on the development branch; no beta tag or public beta release has been created.

### Candidate changes

- Correct physical-disk severity mapping so Windows `Warning` remains Warning, `Unhealthy` is High, and unknown provider values remain Unknown.
- Report WER distinct IDs as Unknown when every captured record lacks a usable report ID, rather than presenting zero deduplicated incidents.
- Keep missing or invalid live CPU, RAM, and SSD temperature data explicit as unavailable.
- Persist the opt-in history preference and serialize atomic history and preference writes across application processes.
- Retry transient history-file replacement conflicts while the cross-process mutex is held; add a two-process race regression test.
- Preserve historical-event wording and avoid stating potential hardware or graphics causes as confirmed diagnoses.
- Cancel live monitoring and LocalAI requests when stopped or when the owning window closes; report timeouts, unavailable models, and malformed responses clearly.
- Show immediate scan progress and an explicit completed status that identifies whether the report came from an elevated or standard-user process.
- Label optional WinDbg and Ollama panels experimental, explain their dependency requirements, and keep the core app usable when either dependency is missing.
- Replace raw provider exception messages with safe diagnostic errors; explicitly show unavailable SSD temperature, missing/partial reliability counters, and Unknown provider state.
- Treat a missing optional SSD `CounterError` field as the normal success case and cover it with a regression check.
- Keep LocalAI fixed to the loopback endpoint with proxying and redirects disabled; exercise request behavior with a synthetic protocol handler.
- Add WPF layout simulation at 100%, 125%, 150%, and 200% plus a synthetic Edge PDF save check. Simulated scaling does not alter or measure Windows display DPI.
- Automatically build and test both editions on development pushes and pull requests. CI reports passed and skipped modes separately; the added lossless race test verifies every expected write below the retention limit.
- Disable beta publication in the candidate workflow until a separate reviewed change restores it with verified approval controls. Workflows only produce development artifacts.
- Add regression checks for WHEA/APIC grouping, WER deduplication, storage severity, missing providers, cancellation checkpoints, HTML encoding, CSV formula injection, local AI unavailability, corrupted history, and concurrent history writes.

### QA disposition

Both x64 Release editions compile with zero warnings and errors. The Community self-test and all 16 integration modes pass on one Windows system. The suite generated a synthetic PDF, and both pages were visually reviewed after a split-card pagination defect was fixed. WPF layout tests passed at four simulated scales, but actual Windows DPI rendering was not tested. The operator reports completing an elevated Professional scan on the earlier build and is rerunning the final binary; independent UI evidence is pending because the desktop inspection surface cannot enumerate the elevated window. WinDbg has not analyzed a real dump and Ollama model generation was not tested. See [TEST-RESULTS.md](TEST-RESULTS.md).

The candidate is not ready for public beta recommendation until the elevated scan is independently verified, actual Windows scaling is checked, and distribution trust and independent validation work are resolved. Ollama and real-dump WinDbg remain optional experimental integrations and have not passed physical-device runtime validation.

### Previous Store Community 3.1.1.0 (certified, superseded)

- Exclude the experimental Ollama client, UI and AI-specific tests at compile time in the Store build; keep Professional functionality unchanged.
- Add an edition-boundary regression in both editions and inspect the packaged Store executable for excluded inference markers.
- Used a distinct Store package version 3.1.1.0; assembly/product candidate remained 3.1.0-beta. Superseded by the 3.1.2.0 maintenance candidate; no tag or release created.
