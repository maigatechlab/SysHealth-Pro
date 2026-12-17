<p align="center"><img src="store-assets/branding/SysHealth-Pro-Horizontal.svg" alt="SysHealth Pro — Windows system diagnostics by Maiga Tech Lab" width="760"></p>

# SysHealth Pro

**Free, open-source Windows diagnostics. Diagnose. Monitor. Understand.**

[![Community CI](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/store-package.yml/badge.svg?branch=develop%2Fv3.1-beta)](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/store-package.yml) [![Windows CI](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/windows-build.yml/badge.svg?branch=develop%2Fv3.1-beta)](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/windows-build.yml)

[Microsoft Store (private beta)](https://apps.microsoft.com/detail/restricted/9N4P266F8CQC) · [Website](https://maigatechlab.github.io/SysHealth-Pro/) · [User guide](https://maigatechlab.github.io/SysHealth-Pro/guide.html) · [Release history](https://maigatechlab.github.io/SysHealth-Pro/changelog.html) · [Privacy](docs/PRIVACY.md) · [Report an issue](https://github.com/maigatechlab/SysHealth-Pro/issues)

## Availability

Community **3.1.2** (MSIX **3.1.2.0**) passed Microsoft Store certification and is distributed to the authorized private audience. The operator reported the updated title bar icon and 3.1.2 version on their laptop. Public worldwide access is not yet enabled. Store ID: `9N4P266F8CQC`.

Professional **3.1.0-beta** remains an unsigned development preview. It requests administrator elevation, retains experimental Ollama functionality, and is not distributed through the Store.

The current implementation is on `develop/v3.1-beta`; the draft PR remains unmerged. GitHub release tags and the default branch are not yet aligned with the Store package. CI artifacts are unsigned development files; never disable Windows security to run them.

## Features

| Area | Evidence and tools |
| --- | --- |
| Hardware | CPU, GPU, RAM, BIOS, battery and device inventory |
| Storage | Physical disk health, available SSD counters, NTFS and historical CHKDSK evidence |
| Stability | WHEA, bugchecks, WER Report ID deduplication, unexpected restarts and selected display events |
| Assessment | Deterministic evidence-based priorities, unknown-data handling and troubleshooting |
| Monitoring | Live CPU/RAM and available SSD temperature |
| History | Opt-in local summaries, retention and baseline comparison |
| Reports | HTML, JSON, text, CSV and privacy-minimized summaries |
| Updates | Optional Windows Update search, manual OEM links |
| WinDbg | Experimental manual debugger workflow; no bundled debugger or automatic dump analysis |

## Edition boundary

Community is a standard-user nine-tab build with no generative AI client or UI. Professional adds an experimental local Ollama tab and administrator-oriented diagnostic access. No real model inference or final elevated scan on physical hardware has been independently verified.

Core processing is local. No telemetry, automatic repairs, driver installation or automatic diagnostic uploads. Historical events are not root-cause diagnoses. Missing counters are unknown; storage health is not proof of integrity. RAM integrity and stress tests are not performed. CHKDSK parsing expects English output.

## Validation

The 3.1.2 candidate commit [c9163f1](https://github.com/maigatechlab/SysHealth-Pro/commit/c9163f1f1199ad0c07caf577ecf1a10ec96c119f) passed all four GitHub Actions workflows. Community: 16 modes passed, one simulated-layout mode skipped, zero failed. Professional: 18 passed, one skipped, zero failed. Both builds compiled with zero warnings and errors. The Store package manifest, edition boundary and embedded seven-size window icon were checked. Actual Windows DPI coverage, broader hardware coverage and independent installed-package signature verification remain open.

See [QA results](TEST-RESULTS.md), [changelog](CHANGELOG.md) and [roadmap](ROADMAP.md).

## Build from source

Use Visual Studio/MSBuild, .NET desktop development, .NET Framework 4.8 targeting pack and Windows SDK.

```powershell
msbuild src/SysHealthPro.csproj /restore /p:Configuration=Release /p:PlatformTarget=x64 /p:StoreBuild=true
```

Omit `StoreBuild=true` for Professional. Build editions separately or clean between builds. Expected executable: `src/bin/Release/net48/SysHealthPro.exe`.

CI runs the self-test and edition-specific integration modes. See [Community workflow](.github/workflows/store-package.yml) and [Professional workflow](.github/workflows/windows-build.yml).

## Support and contribution

See [Security](SECURITY.md), [Privacy](docs/PRIVACY.md), [Store packaging](docs/STORE.md), [case study](docs/CASE-STUDY.md) and [contribution guide](CONTRIBUTING.md). Report reproducible problems using sanitized evidence only. Do not commit raw reports, dumps, credentials or device identifiers.

## License

[MIT](LICENSE) · Maiga Tech Lab. Independent software; not affiliated with Microsoft.
