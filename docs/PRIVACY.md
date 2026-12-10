# Privacy

The diagnostic application is designed for local processing. It does not implement telemetry or network uploads. User-requested report exports may contain computer names, device identifiers, software versions, file paths and Windows event messages. These may disclose sensitive information; inspect and redact them before sharing.

Public fixtures are synthetic. Do not commit raw machine reports, minidumps, credentials, certificates or personal screenshots. Session history is in memory; exports persist at the chosen file path.

## Optional v3.0 features

Core scan remains offline. Explicit save or opt-in automatic summary history stores up to 50 snapshots under LocalAppData/MaigaTechLab/SysHealthPro; no raw logs are stored by this feature. Delete via History. Explicit exports may contain sensitive evidence; privacy-minimized share uses only allowlisted aggregate counts and known bugcheck codes, not raw log text. Optional Windows Update search contacts the configured service only after consent. Optional Ollama integration sends the minimized summary to the fixed loopback endpoint 127.0.0.1:11434 after consent, no redirects or proxy; users must configure a local-only model and assess their Ollama privacy settings. No API key or model download is managed by SysHealth Pro. Vendor support links open in the browser. WinDbg is external and may contact its configured symbol server.
