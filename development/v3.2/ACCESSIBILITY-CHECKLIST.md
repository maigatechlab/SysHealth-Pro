# Interactive Accessibility and Display Acceptance Checklist

## Scope and current status

Every check below is **Untested** until performed interactively on the actual approved signed candidate. Hosted synthetic WPF screenshots, source inspection and layout simulation are not screen-reader, keyboard, automation-client or real-DPI validation. Do not mark an item passed based on the screenshot artifact.

Run the checklist with the Community edition as a standard user and repeat relevant checks in Professional. Perform English (`en-US`, `en-CA`) and French (`fr-CA`, `fr-FR`) passes. Use a disposable approved Windows device or VM; use only a Microsoft Store-signed package approved for this test. Never install the unsigned engineering preview.

Record operator, edition, package identity/version/hash, Windows build, screen-reader and version, monitor/resolution, display scale, UI culture, date and outcome. Use screenshots only when they contain no private path, user data or account information.

## A. Windows Narrator

1. Start Narrator using Windows Settings or the Windows shortcut (`Windows+Ctrl+Enter`). Record Windows and Narrator versions.
2. Open the application and move to the FreezeGuard tab. Confirm the tab label is announced in the selected language and edition.
3. Move through Start, Stop, Refresh, report export, incident history, manual observation fields, retention/file list and delete controls using keyboard navigation.
4. Confirm every actionable control has a meaningful spoken name and state. Confirm the active recording state, degraded/interrupted state, provider timeout/unavailable values, last durable write, consent and deletion dialogs are announced.
5. With recording off, activate Start and decline consent. Confirm no session starts and that the decline status is announced. Repeat and accept only in the approved test profile; verify recording state changes are announced politely and do not interrupt repeatedly.
6. Open and close the incident detail and deletion dialogs. Verify focus enters the dialog, cancel is distinguishable from accept/delete, Escape follows the intended safe behavior, and focus returns to the invoking control.
7. Save observations and export a report. Verify field labels and answers are readable. Stop recording normally.
8. Record the exact spoken output for missing/unknown, stale, partial, timed-out and error telemetry. Confirm unavailable values are not announced as zero.

**Result:** Untested. Add test ID, spoken labels, any announcement timing problem and evidence reference.

## B. Keyboard-only and focus order

1. Do not use the mouse after launching. Use Tab, Shift+Tab, arrow keys, Space, Enter, Escape and standard list navigation.
2. Traverse the main tabs and all FreezeGuard controls in visual/logical order. Confirm the focus indicator remains visible and is not clipped by scrolling.
3. Reach consent, decline, then reopen and accept consent. Confirm the dialog has a safe initial focus and that the default key does not silently start recording.
4. Start and stop a test recording; navigate while recording and confirm no control becomes unreachable or overlapped by live updates.
5. Select an incident, refresh history, and verify the selected incident remains selected and focus does not jump unexpectedly.
6. Enter manual observations using only the keyboard; verify each answer supports Yes/No/Unknown/Not tried and no personal information is required.
7. Open delete confirmation, cancel, reopen, and confirm deletion only in the disposable test profile. Ensure a destructive action requires a deliberate choice.
8. Exercise export dialogs, cancel and success flows. Confirm focus returns to the initiating button.

**Result:** Untested. Record focus sequence, traps, missing visible focus and dialog behavior.

## C. Accessible automation names

1. With an actual UI Automation inspection client already approved/available on the test system, inspect FreezeGuard tab, start/stop/refresh/export/delete controls, status text, incident history, observation history, date/time inputs and dialogs.
2. Compare each `Name`, `ControlType`, enabled state and live-region behavior with its visible label and selected language.
3. Verify the English/French language preference does not leave stale automation names after restart.
4. Confirm the recorder status announces critical failure and interrupted states without repeatedly announcing ordinary metric refreshes.
5. Record client/tool version and exact control values. If no inspection client is approved/available, mark this step **Skipped** and report that screen-reader output alone did not verify all UIA properties.

**Result:** Untested.

## D. Actual display scaling and long French text

Perform these four separate actual Windows settings passes: **100%, 125%, 150% and 200%**. Record display resolution and monitor; a VM screenshot at fixed 96 DPI does not count.

For each scale:

1. Record the original Windows scale. In the approved disposable environment, set the requested Scale in Windows Display Settings and sign out/restart only if Windows requires it; do not use a test app to change display settings.
2. Launch the signed candidate as a standard user. Run the English pass, then `fr-CA`, then `fr-FR`; restart the application after changing persisted language preference.
3. Inspect FreezeGuard tab header, consent text/buttons, status/failure messages, coverage/metric labels, storage path/policy, incident details/history, manual observation form, delete confirmation, and report dialogs.
4. Verify text wraps or scrolls without covering Start/Stop, active recording indicator, storage-cap warnings, consent choices, delete/cancel choices or focused control.
5. Verify all critical actions remain visible/reachable at the smallest supported window size and that dialogs fit the work area.
6. Capture redacted screenshots and note clipping, overlapping labels, truncated automation names or unexpected horizontal scrolling.
7. Restore the recorded original display scale after the test and note whether sign-out was required.

| Scale | en-US/en-CA | fr-CA | fr-FR | Consent/delete dialogs | Outcome |
|---|---|---|---|---|---|
| 100% | Untested | Untested | Untested | Untested | Untested |
| 125% | Untested | Untested | Untested | Untested | Untested |
| 150% | Untested | Untested | Untested | Untested | Untested |
| 200% | Untested | Untested | Untested | Untested | Untested |

## E. Standard-user Community operation

1. Use a dedicated standard-user account in the disposable environment; do not elevate the application.
2. Verify package signature/identity before installation. Confirm the package is the approved Store-signed private Community candidate and not the 3.1.2 production identity or unsigned preview.
3. Launch, inspect diagnostics, use Monitor as applicable, open FreezeGuard, decline consent, and confirm recording remains off.
4. In the approved test profile, accept consent and record; verify no elevation prompt, service, task, startup item or security change is requested.
5. Stop normally and verify the durable stop/last checkpoint. Confirm Community has no Ollama tab/resources/functionality.
6. Record any access-denied provider as unavailable/partial evidence; do not elevate to force a provider to pass.

**Result:** Manifest privilege check passed automatically for the unsigned experimental artifact. Actual signed-package standard-user operation is **Untested**.

## F. Safe signed installation and removal

1. Use a disposable VM snapshot or approved non-production test PC. Confirm Defender, Smart App Control, SmartScreen and normal trust policies remain enabled.
2. Record the signed package SHA-256, `signtool verify /pa /v` result, Store signature kind, Partner Center identity, version, architecture and French resources before installation.
3. Record the existing SysHealth Pro 3.1.2 package identity and production preferences/history inventory without opening or changing their contents unnecessarily.
4. Install only the approved Store-signed private candidate through the permitted Store acquisition path. Do not use `Add-AppxPackage` for the unsigned artifact.
5. Launch the Preview and verify `Preview-3.2\Community` data isolation, Community standard-user operation, language selection and opt-in behavior.
6. Close the application normally. Verify no recorder process/service/task/startup registration remains and no production preferences/history hashes changed.
7. Remove the test package through Windows Settings/Start menu or the approved Store-managed path. Verify only Preview package data is removed/retained according to Windows behavior and that the certified 3.1.2 package is still present and unchanged.
8. Record package identities before/after, test results, hashes and any leftover Preview files. Do not clean unrelated or production data as part of this checklist.

**Result:** Untested; no signed private-preview package exists yet.
