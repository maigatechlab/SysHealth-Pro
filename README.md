# SysHealth Pro

[![Windows build and parser tests](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/windows-build.yml/badge.svg)](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/windows-build.yml)

**A security-conscious Windows diagnostic and troubleshooting application by MaigaTechLab.**

SysHealth Pro is an AI-assisted engineering portfolio project inspired by a real Windows file-system repair incident. Its goal is to consolidate repetitive IT support checks into one evidence-based, read-only workflow.

## Status

**Development preview — not production-ready.** The proposed v3.1.0-beta builds both x64 editions with zero warnings and errors; the Community self-test and 16 integration modes pass on one Windows system. The synthetic saved PDF was visually reviewed after a pagination fix. Simulated WPF layouts passed at 100%, 125%, 150%, and 200%, but those checks do not measure actual Windows DPI rendering. The operator reports a completed elevated scan on the earlier build and is rerunning the final binary; independent UI evidence is pending. These results do not establish broad hardware compatibility, data integrity, signing trust, or Smart App Control acceptance. See [TEST-RESULTS.md](TEST-RESULTS.md) and the proposed, unreleased [v3.1.0-beta summary](CHANGELOG.md).

## Diagnostic modules

| Area | Evidence collected |
| --- | --- |
| Storage | Physical disks, provider health, available SSD reliability counters |
| File system | NTFS dirty bit, historical Wininit / CHKDSK reports and selected parsed findings |
| Hardware | CPU, RAM, OS, device inventory, WHEA events |
| GPU & display | Adapter and driver details; selected display and GPU error events |
| Crashes & stability | System events, WER reports, dump-file inventory |
| App security | Selected Code Integrity and AppLocker events |
| Reporting | Findings, raw evidence, session history, HTML/JSON/TXT/CSV export |

No automatic repair, driver changes, registry changes, telemetry, cloud AI, or external AI inference is implemented. Analysis uses deterministic rules; optional local AI is available in the Professional edition only, after consent and targets the fixed loopback Ollama endpoint. Request protocol and failure handling have synthetic regression coverage, but Ollama installation, model generation, and output quality were not validated in this QA run.

## Preview builds

Visit [Actions](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/windows-build.yml) and open a successful run to find its unsigned preview artifact. GitHub may require sign-in to download artifacts; artifacts expire. They are for development validation only, not trusted-signed public releases. If Windows blocks a preview, do not disable security controls; a trusted-signed build remains a release requirement.

## Build from source

Developers can use Visual Studio or MSBuild with .NET desktop development, .NET Framework 4.8 targeting pack and Windows SDK. From the repository root:

    msbuild src/SysHealthPro.csproj /restore /p:Configuration=Release /p:PlatformTarget=x64

Expected output: `src/bin/Release/net48/SysHealthPro.exe`.

The unattended parser tests return exit code 0 for success and nonzero for failure:

    src/bin/Release/net48/SysHealthPro.exe --self-test tests/chkdsk-fixture.txt

For a Windows GUI executable, use a process-waiting invocation (as in the CI workflow) to capture the exit code. The fixture is synthetic; do not upload personal logs or crash dumps.

## Safe operation

The application requests administrator elevation for diagnostic access. Back up important data independently. A clean NTFS dirty bit or zero reported bad sectors does not establish complete SSD health. Missing counters are unknown. Historical events do not establish root cause. CHKDSK parsing expects English output. Event queries are bounded, and dump files are inventoried, not analyzed.

See [Security](SECURITY.md), [Privacy](docs/PRIVACY.md), [Case study](docs/CASE-STUDY.md), and [Roadmap](ROADMAP.md).

## License

MIT. Maintained by MaigaTechLab. Contributions and reproducible bug reports are welcome.

## Community edition and Microsoft Store

A standard-user edition and unsigned MSIX packaging workflow are available for development validation. See [Store preparation](docs/STORE.md) and [Community MSIX builds](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/store-package.yml). The default MSIX identity is registered to Maiga Tech Lab in Partner Center; the application is not yet available from the Microsoft Store. The existing administrator edition remains an unsigned preview.

## v2.1 Advanced diagnostic dashboard

The Overview tab presents a rule-based system assessment, evidence coverage, investigation priorities, firmware version, WHEA APIC and daily distributions, bugcheck labels and WER Report ID deduplication. Counts are captured records, not independent incidents. No health percentage, automatic repair, cloud AI or telemetry. Synthetic regression tests cover repeated parity records, duplicate WER identifiers, missing IDs and missing evidence. The unsigned preview still requires a suitable testing environment; Store certification is pending.

## v3.0 advanced tools preview

Adds opt-in persistent summary history (up to 50), baseline comparison, interactive offline HTML, allowlisted privacy-minimized sharing, session troubleshooting checklist, live CPU/RAM/available SSD temperature sampling, guided WinDbg import, optional Windows Update catalog query and optional loopback Ollama interpretation (Professional only). Manufacturer latest BIOS/driver/SSD checks remain manual via vendor support links. WinDbg and Ollama are labeled experimental, require separate installation, and fail gracefully when unavailable. No automatic repairs, updates or model downloads. See privacy policy for network and history details. A single-machine runtime test run is documented in [TEST-RESULTS.md](TEST-RESULTS.md); broad hardware validation and Store signing remain pending.

### Candidate CI and release controls

Both edition workflows run on relevant development-branch pushes and pull requests to main. The expanded 17-mode suite adds a lossless concurrent-history test; these new checks await independent CI results. Optional skipped modes are reported separately. Candidate workflows cannot publish a GitHub release; restoring publication requires a separate reviewed change after approval controls are verified.

### Store edition feature boundary

The Microsoft Store Community build (`StoreBuild=true`) compiles out the experimental generative AI integration, its HTTP client, UI, and AI-specific test modes. It retains nine diagnostic tabs, deterministic local assessment, optional Windows Update search, and the experimental manual WinDbg workflow. Professional retains the tenth Ollama tab and its protocol regression tests. Store candidate package version 3.1.1.0 supersedes the earlier 3.1.0.0 candidate. This is a development build, not a certified Store release.
