# SysHealth Pro 3.2 — Release Acceptance Checklist

## Current decision

Phase 3B and Phase 3C are accepted as **automated engineering baselines only**. Phase 3C Windows automation and preview package inspection passed on code commit `24b3eb54495aa02923dbeeb358958fd181f6767b`; Phase 4 prepares the remaining release gates, which are **not yet complete**. A green hosted workflow is necessary, but does not pass physical-device, interactive, practitioner, DPI, signing or release-owner gates. No production release or Store submission is authorized by this preparation.

Current experimental preview target: application `3.2.0-preview.6`, package `3.2.5.0`, identity `MaigaTechLab.SysHealthPro.Preview`, artifact names containing `EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE`. Certified Community Store package remains `3.1.2.0` with its production identity. Never package the certified identity/version as the 3.2 preview.

## Required gates

### 1. Build, regression and package integrity

- [x] All three relevant workflows completed successfully on `develop/v3.2-freezeguard-i18n`: [Windows build](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352614), [Community regression workflow](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352577), and [combined bilingual preview](https://github.com/maigatechlab/SysHealth-Pro/actions/runs/49146352621), all at code commit `24b3eb54495aa02923dbeeb358958fd181f6767b`. Community reported 0 warnings / 0 errors, 28 passed, 0 failed and one layout skip; Professional reported 0 warnings / 0 errors, 30 passed, 0 failed and one layout skip. See `PHASE3C-VALIDATION.md` for mode lists and artifact evidence.
- [x] Community and Professional compile. All retained regression modes passed; Professional-only `ai-unavailable` and `ai-protocol` modes ran and passed only in Professional.
- [x] New post-reboot association, rolling retention/expiry, storage corruption, protected-evidence limit, dashboard refresh, export and performance regressions passed in hosted Windows automation.
- [x] Both outputs contain the French satellite (`fr/SysHealthPro.resources.dll`); the actual generated preview MSIX was inspected and its French satellite entry was verified.
- [x] Community excludes Professional-only localization resources and Ollama functionality and retains standard-user `asInvoker` / `uiAccess=false` privileges as verified by edition tests and the packaging check.
- [x] The preview MSIX retains the separate Preview identity, version `3.2.5.0`, and explicit experimental/not-approved-for-Store labeling. The unsigned package was not installed.
- [x] `git diff --check` passed on the final staged documentation diff; tracked Phase 3C files were scanned for credential/private-key patterns and build/log/temp artifact paths, with no findings.

### 2. Physical device and performance

- [ ] Execute the isolated 30-minute, 2-hour, 8-hour and 24-hour recording procedure in `PHYSICAL-TEST-PROCEDURE.md` on supported Windows hardware, including a low-resource device and at least one device where optional GPU/SSD providers are expected to exist.
- [ ] Run idle, recording-only, dashboard-refresh and Monitor+FreezeGuard profiles. Capture process CPU time, private bytes, working set, process read/write bytes, recorder directory growth/file count, sampled disk metrics, provider counts, UI dispatcher pulse and test wall time.
- [ ] Verify storage never exceeds configured bytes/files, rollover reports expired sequence ranges, protected/corrupt evidence is retained, and protected-budget exhaustion is visible. Verify a 24-hour retention target is not presented as guaranteed capacity.
- [ ] Exercise ordinary restart, sleep/resume, hibernation and Fast Startup when supported; a clean recorder stop followed by a normal reboot must remain a normal termination.
- [ ] Record OS build, device model, storage type, power profile, edition, culture, preview hashes, sampling configuration, start/end times and provider coverage. Keep the raw reports local and redact before sharing.
- [ ] Performance acceptance thresholds must be agreed and recorded before judging the measurements; current short/hosted values are not hardware limits.

#### Proposed performance gates for owner review

These are measurable candidate limits to ratify **before** physical testing; they are not yet approved or passed:

- Average incremental recorder CPU time no more than 1.0% of one logical processor over a 30-minute recording-only run after a 5-minute warm-up, measured against an idle run on the same device.
- At the 30-minute point, private-memory increase attributable to the active recorder/dashboard no more than 16 MiB over the same-device idle application; from the 2-hour to 24-hour point, net private-memory growth no more than 5 MiB after accounting for sample noise.
- With the dashboard visible and the 100 ms UI pulse running under the test workload, pulse p95 no more than 250 ms and max no more than 1,000 ms, with no repeated >250 ms gaps attributable to history refresh.
- Storage and ownership are hard invariants: recorder bytes ≤ configured 50 MiB, owned segments ≤64, no writes outside the preview data root, no silent eviction, and every expired range represented in the valid retention ledger.
- No claimed durable checkpoint may exceed the last successful `Flush(true)` acknowledgement; stop is reported clean only after its durable stop marker is confirmed. Dropped records, stale samples, timeouts and unavailable providers remain visible rather than silently treated as complete.

If these values are not representative for target hardware, the owner should set alternative numeric limits and document the reason before running the acceptance series. Hosted Windows CI is a code/regression signal and cannot pass these proposed device budgets.

### 3. Bilingual, usability and accessibility

- [ ] A French-speaking Windows diagnostics practitioner reviews every FreezeGuard label, consent text, failure state, warning, recovery instruction and export in `fr-CA` and `fr-FR`.
- [ ] Test both editions under `en-US`, `en-CA`, `fr-CA` and `fr-FR`; verify locale-specific dates/numbers in presentation and invariant JSON codes/data.
- [ ] At 100%, 125%, 150% and 200% Windows scaling, confirm long French labels do not obscure status, consent choices, storage warnings or destructive-delete confirmation.
- [ ] Complete keyboard-only navigation and focus-order checks; verify automation names and status announcements using an actual screen reader. Record the reader/version and observed outcomes.
- [ ] Confirm reports in HTML/TXT/CSV are readable in both languages and JSON identifiers remain stable. Verify no formula execution, HTML injection, accidental internal-file overwrite or false export success.

### 4. Signed installation and security

- [ ] Choose an approved signed-testing route and retain signer/chain, timestamp, package hash and Windows trust-validation evidence.
- [ ] Test installation/launch/uninstall only in a disposable Windows VM or approved test device, separately from the certified Store installation. Verify package identity, standard-user Community behavior, preferences/data isolation and clean removal.
- [ ] Do not bypass Smart App Control, Defender, SmartScreen, signature validation, Store policies or device security. Do not trust a self-signed certificate on a production or personal endpoint for this gate.

## Signed-testing route investigation

- **Microsoft Store signing:** Microsoft signs a package after Store submission and certification, which is outside this phase and requires explicit release approval. No submission is permitted here. See [Microsoft Store signing FAQ](https://learn.microsoft.com/en-us/windows/apps/publish/faq/get-started-with-the-microsoft-store).
- **Self-signed test certificate:** Windows can use a self-signed certificate for controlled development, but the certificate must be trusted on the test device. That changes endpoint trust state and does not establish public trust; no certificate was created or installed. See [Sign an MSIX package](https://learn.microsoft.com/en-us/windows/msix/package/sign-msix-package-guide).
- **Commercial CA / managed artifact signing:** A trusted signing certificate or managed signing service can support out-of-Store distribution but can incur cost and requires an organization-approved identity/process. Current Microsoft materials describe Azure Artifact Signing as a paid option; no service or certificate was purchased or configured. See [Windows app code-signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options).
- **Acceptance disposition:** signed installation remains blocked until the owner approves a funded/authorized signing route or a separate Store release cycle. Do not install the current unsigned preview.

## Release blockers (must all be closed)

1. No physical-device 30-minute/2-hour/8-hour/24-hour test is represented as passed.
2. No representative-device performance budget or measurement has been approved/passed.
3. French practitioner review is pending.
4. Keyboard, focus, automation-name, screen-reader and real DPI/scaling validation are pending.
5. Signed installation validation is pending an approved route; unsigned package installation is prohibited.
6. No release-owner approval to merge, tag, publish, submit to Store or alter production identity/version has been given.

Only automated branch validation and package-inspection checks supported by the cited workflow evidence are checked. Physical, performance-acceptance, practitioner, interactive accessibility, DPI, signed installation and release-owner gates remain unchecked until their evidence is attached and reviewed.
