# Roadmap

- [x] Initialize public repository.
- [x] Publish the C# / WPF source, synthetic parser fixture, CI definition and MIT license.
- [x] Compile x64 Release builds for the administrator and Community editions; run the parser and expanded Community regression suite.
- [ ] Review unsigned CI preview on an approved Windows test environment.
- [x] Validate synthetic severity, missing-data, cancellation, export-safety, history, comparison and provider-error cases; complete a standard-user live scan and compare inventory categories with read-only Windows tools.
- [ ] Complete the UAC-dependent administrator runtime check; Windows canceled the elevation request during Phase 2 QA.
- [ ] Analyze an existing real dump in WinDbg after access is available; the installed standard-user WinDbg app could not open a protected Windows minidump.
- [x] Generate and visually inspect the synthetic saved PDF after correcting a split finding card.
- [ ] Test actual Windows display scaling at 125%, 150%, and 200% without changing registry or display settings.
- [ ] Investigate and apply for free trusted signing if eligible; obtain approval and verify signing.
- [ ] Validate signed binaries on Windows 11 with Smart App Control enabled.
- [ ] Publish a versioned, tested release with integrity hashes.
- [ ] Add battery/power, Windows integrity, temperature and richer correlation capabilities.
- [ ] Publish a portfolio case study with measured results and anonymized screenshots.

No paid service is authorized. Signing acceptance and completion dates are not guaranteed.

## Signing and distribution update

SignPath Foundation declined the initial application because the project is new and lacks sufficient independent reputation. Continue with genuine adoption and free Microsoft Store MSIX distribution evaluation. Community standard-user packaging is under development; Partner Center identity, certification and signed Store installation remain outstanding.

## v3.0 and proposed v3.1.0-beta QA

The Community GUI and live read-only scans were exercised on one Windows system. Phase 3 recorded three scan durations, tested keyboard tab navigation, Findings scrolling, maximize/restore, monitor stop, and process exit after closing. Phase 4 rebuilt both editions, passed the 16-mode Community integration suite, generated and visually reviewed the synthetic PDF after fixing a split finding card, and passed simulated layout checks at four scales. The operator reported completing an elevated scan on the earlier build and is rerunning the final Professional binary; independent screen evidence is pending because the desktop inspector cannot enumerate the elevated window. No actual display scale was changed or tested. The installed WinDbg app could not read the protected dump as a standard user, and no Ollama model inference occurred. See [TEST-RESULTS.md](TEST-RESULTS.md) for the current results and limitations. The v3.1.0-beta summary is a proposal only; do not treat it as a release until the remaining scan evidence, actual display validation, distribution-trust, and independent validation work is complete.

### Phase 3 recorded status

- [x] Rebuild both x64 Release editions and pass the Community self-test plus the 14-mode integration suite.
- [x] Complete repeated Community scans and observe monitoring stop and application shutdown behavior.
- [x] Add regression coverage for concurrent history replacement, LocalAI protocol failures/cancellation, and monitor lifecycle.
- [ ] Verify one completed Professional Edition scan and compare elevated coverage with standard-user results.
- [ ] Validate 125%, 150%, and 200% Windows scaling and saved PDF output.
- [ ] Analyze an existing real dump with WinDbg when access is available.
- [ ] Complete a real local Ollama model test if installation and model availability can be established.

### Phase 4 targeted release preparation

- [x] Rebuild both x64 Release editions and rerun the Community self-test and 16-mode regression/integration suite.
- [x] Add simulated WPF layout coverage for 100%, 125%, 150%, and 200%, without changing Windows display configuration.
- [x] Generate a synthetic saved PDF, check its structure, and visually review both pages after correcting a split finding card.
- [x] Label optional WinDbg and Ollama integrations experimental and improve provider reporting, including unavailable SSD temperature/counters and successful counter reads.
- [x] Disable beta publication entirely in the candidate workflow; enable development and PR CI for both editions.
- [ ] Verify the expanded 17-mode CI suite, including lossless concurrent writes and explicit optional skips.
- [ ] Restore release publication only in a separate reviewed change after approval controls are verified.
- [ ] Verify the operator's completed elevated scan from cropped title/status evidence.
- [ ] Run layout checks on actual Windows DPI scales when available.
- [ ] Configure and verify required reviewers for the `beta-release-approval` environment.
- [ ] Complete signing/Smart App Control and broader independent compatibility validation.

### Microsoft Store identity

- [x] Product identity assigned in Partner Center for Maiga Tech Lab.
- [x] Configure registered MSIX identity defaults and packaged-manifest verification.
- [ ] Independently verify the updated CI and MSIX artifact.
- [ ] Complete actual Windows DPI testing, Store listing assets, certification checks and signed installation validation.

- [x] Separate experimental inference from the initial Store Community build at compile time.
- [ ] Verify edition-specific CI and official-identity 3.1.1.0 package artifact, then revise Partner Center declarations and listing.
