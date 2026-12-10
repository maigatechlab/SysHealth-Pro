# SysHealth Pro

[![Windows build and parser tests](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/windows-build.yml/badge.svg)](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/windows-build.yml)

**A security-conscious Windows diagnostic and troubleshooting application by MaigaTechLab.**

SysHealth Pro is an AI-assisted engineering portfolio project inspired by a real Windows file-system repair incident. Its goal is to consolidate repetitive IT support checks into one evidence-based, read-only workflow.

## Status

**Development preview — not production-ready.** The code is intended for Windows 10/11 x64 with .NET Framework 4.8 or compatible in-place runtime. The GitHub Actions workflow compiles the executable and runs synthetic CHKDSK parser checks. A passing workflow is not proof of live hardware compatibility, full UI behavior, data integrity, or Smart App Control acceptance. A trusted publisher signature is not yet available.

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

No automatic repair, driver changes, registry changes, telemetry, or external AI inference is implemented. Analysis uses deterministic rules; AI assisted the development process, not the local diagnostic runtime.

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

A standard-user edition and unsigned MSIX packaging workflow are available for development validation. See [Store preparation](docs/STORE.md) and [Community MSIX builds](https://github.com/maigatechlab/SysHealth-Pro/actions/workflows/store-package.yml). The default MSIX identity is a placeholder; the application is not yet available from the Microsoft Store. The existing administrator edition remains an unsigned preview.

## v2.1 Advanced diagnostic dashboard

The Overview tab presents a rule-based system assessment, evidence coverage, investigation priorities, firmware version, WHEA APIC and daily distributions, bugcheck labels and WER Report ID deduplication. Counts are captured records, not independent incidents. No health percentage, automatic repair, cloud AI or telemetry. Synthetic regression tests cover repeated parity records, duplicate WER identifiers, missing IDs and missing evidence. The unsigned preview still requires a suitable testing environment; Store certification is pending.

## v3.0 advanced tools preview

Adds opt-in persistent summary history (up to 50), baseline comparison, interactive offline HTML, allowlisted privacy-minimized sharing, session troubleshooting checklist, live CPU/RAM/available SSD temperature sampling, guided WinDbg import, optional Windows Update catalog query and optional loopback Ollama interpretation. Manufacturer latest BIOS/driver/SSD checks remain manual via vendor support links. WinDbg and Ollama require separate installation. No automatic repairs, updates or model downloads. See privacy policy for network and history details. Runtime tests and Store signing remain pending.
