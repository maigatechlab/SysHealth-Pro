# Privacy

The diagnostic application is designed for local processing. It does not implement telemetry or network uploads. User-requested report exports may contain computer names, device identifiers, software versions, file paths and Windows event messages. These may disclose sensitive information; inspect and redact them before sharing.

Public fixtures are synthetic. Do not commit raw machine reports, minidumps, credentials, certificates or personal screenshots. Scan history remains in memory by default; explicit save or opt-in automatic summary history stores up to 50 aggregate snapshots without raw evidence. Exports persist only at a path the user chooses.

## Optional v3.0 features

Core scan remains offline. Explicit save or opt-in automatic summary history stores up to 50 snapshots under LocalAppData/MaigaTechLab/SysHealthPro; no raw logs are stored by this feature. Delete via History. Explicit exports may contain sensitive evidence; privacy-minimized share uses only allowlisted aggregate counts and known bugcheck codes, not raw log text. Optional Windows Update search contacts the configured service only after consent. Professional Edition only: optional Ollama integration sends the minimized summary to the fixed loopback endpoint 127.0.0.1:11434 after consent, no redirects or proxy; users must configure a local-only model and assess their Ollama privacy settings. No API key or model download is managed by SysHealth Pro. Vendor support links open in the browser. WinDbg is external and may contact its configured symbol server.

### Phase 2 QA clarification

Automatic summary saving is opt-in and defaults to off. `preferences.json` stores only the `saveHistoryAutomatically` Boolean; it does not contain diagnostic data. History uses a separate file and a cross-process mutex. The local AI request uses a fixed loopback address with proxying and HTTP redirects disabled. In this QA run, Ollama was absent and no model prompt or diagnostic summary reached an AI service. A future report export can still contain raw event messages, paths, device details or identifiers; the HTML raw-evidence section is collapsed by default but is not redacted or encrypted. Review any export before sharing it. Tracked QA documents and fixtures contain no machine-specific diagnostic values.

### Phase 3 QA clarification

The LocalAI request path now supports cancellation and reports unavailable services, missing models, malformed responses, and timeouts. Its test handler used only synthetic prompt data and verified the fixed loopback destination. The user approved running the official Ollama installer and accepted its UAC prompt, but the installer did not produce an installed executable or local service during this validation; the stalled installer processes were stopped after separate user approval. No model was downloaded, no real inference occurred, and no diagnostic summary was sent to an AI service. The integration remains optional and experimental until tested with a real local model. Tracked source, test fixtures, and QA notes contain no raw machine diagnostics or credentials. The Community live scan was reviewed in the local UI; no raw report or machine-specific screenshot was committed.

## Microsoft Store Community Edition (package 3.1.1.0 and later, until explicitly changed)

The Store build excludes generative AI and Ollama functionality at compile time, including the inference HTTP client and UI. It does not send diagnostic summaries to an AI service. Optional Windows Update search and external vendor/help links remain user-initiated; externally installed WinDbg may use its configured symbol service. The earlier local AI QA notes describe historical builds and the Professional edition, not the current Store candidate. Core diagnostics and optional locally saved summary history remain unchanged.
