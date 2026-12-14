# Phase 4B validation: private Store preview and acceptance toolkit

## Status

This work prepares a separate private Store Community package path and corrects the acceptance measurement toolkit. It adds no diagnostic application feature and does not change production installation behavior.

| Item | Current result |
|---|---|
| Branch and starting commit | develop/v3.2-freezeguard-i18n at 5f956ec028666f3b7bd4e96204fdd63383102d2a |
| Validated application baseline | 24b3eb54495aa02923dbeeb358958fd181f6767b |
| Partner Center product mapping | Verified against the owner-provided screenshot |
| Proposed MSIX version and architecture | 3.2.6.0, x64 |
| Local PowerShell 5.1 packaging guard tests | Passed; no MSIX generated |
| Local PowerShell 5.1 measurement toolkit tests | Passed with synthetic data and helper processes |
| Windows Community build and full regression CI | Pending push of this change |
| Official private Store environment | Blocked; not configured |
| Private candidate MSIX and checksum | Not generated; SHA-256 unavailable |
| Store submission, certification or signing | Not performed |
| Physical acceptance profiles | Not run |

## Identity mapping

The official mapping is documented in STORE-PRIVATE-PREVIEW.md:

- Product: SysHealth Pro Preview
- Package identity: MaigaTechLab.SysHealthProPreview
- Publisher: CN=D373EB93-8F4C-4B1A-9507-24B8241828F7
- Publisher display name: Maiga Tech Lab
- Package family name: MaigaTechLab.SysHealthProPreview_391jwzggqn0tm
- Store ID and URL: 9NZLFVNSQ192, https://apps.microsoft.com/detail/9NZLFVNSQ192
- Proposed package version: 3.2.6.0; proposed architecture: x64
- Edition: Community only
- Private audience configuration: not yet verified

The publisher hash derived from the supplied package identity and publisher matches the supplied family name. The official candidate manifest has the exact product/display name and private-beta description. It does not reuse the experimental NOT-FOR-STORE description.

## Packaging and application changes

A third, independent mode now exists alongside certified production Community and the unsigned experimental .Preview package. Official private preview packaging requires the exact approved identity, publisher, publisher display name and package version, plus StoreBuild=true and PreviewBuild=true. The project fails closed if either build property is missing. Existing production and experimental identity checks are retained.

The official manifest declares x64, app ID SysHealthPro, en-US/en-CA/fr-CA/fr-FR, Windows.Desktop minimum version 10.0.19041.0, and the existing runFullTrust capability. The package inspection code verifies the standard-user executable manifest asInvoker with uiAccess=false, French satellite assembly, language declarations, logos, Community resource boundary, package family and metadata.

Community remains excluded from Ollama and Professional resources. Preview data is isolated under %LOCALAPPDATA%\\MaigaTechLab\\SysHealthPro\\Preview-3.2\\Community. Production preferences and history are not migrated or modified. FreezeGuard remains opt-in; recording defaults off and requires explicit consent.

Application and diagnostic/report version metadata remains 3.2.0-preview.6. The executable file/assembly version and proposed MSIX package version are 3.2.6.0. This intentional distinction is enforced by package metadata checks and is documented in STORE-PRIVATE-PREVIEW.md.

## Guarded GitHub workflow and approval state

The new workflow is limited to pushes to develop/v3.2-freezeguard-i18n that modify development/v3.2/private-store-preview/REQUEST.yml. It does not use workflow_dispatch, tags, schedules, pull requests or general development paths. Its repository token is read-only.

The preflight uses the GitHub environments API to confirm that private-store-preview exists and has a required-reviewer protection rule. It also validates the request marker. Only a passing preflight exposes the package job, which is itself attached to private-store-preview and therefore waits for environment approval. The workflow builds, tests, inspects and uploads an artifact only. It has no signing, Partner Center, installation or release-publication operation.

A read-only environment listing showed github-pages only. private-store-preview does not exist, so its approval protection cannot be verified. No environment, owner attestation variable or marker file was created. The new workflow was not triggered and no official Store candidate was generated. This is the blocking approval prerequisite. The owner must configure the environment with an owner-approved required reviewer, prevent self-review, disable administrator bypass, verify the protection and set the owner attestation variable before adding the request marker. This fail-closed limitation is intentional.

## Local validation results

Windows PowerShell 5.1 syntax parsing passed for the packaging script, packaging tests, acceptance toolkit, null-safe helper and runtime tests.

The validation-only packaging matrix passed these cases:

- Exact official private identity, publisher, display name, version and manifest accepted.
- Incorrect identity, publisher, publisher display name and version rejected.
- Missing PreviewBuild rejected.
- Certified production Community configuration remains valid.
- Experimental .Preview configuration remains valid and distinct.
- ValidateOnly creates no output directory or MSIX.

The PowerShell 5.1 runtime tests used only a temporary synthetic recorder segment and short-lived PowerShell helper processes:

- Null, invalid, numeric zero and valid numeric CIM values handled correctly; unavailable values remain null rather than becoming zero.
- Completed session recorded with an elapsed-zero baseline, logical processor count, one-logical-processor CPU percentage, total-machine CPU percentage and synthetic recorder provider coverage.
- Early target process exit recorded as Interrupted.
- Missing target process recorded as Failed and returned an error.
- Test-only shortened duration cannot be used with physical acceptance profiles.

Observed synthetic durations were about 11.0 seconds for a completed session and 10.5 seconds for an interrupted session. Test files and processes were temporary and cleaned up. No physical acceptance profile was run.

## Windows compilation and regression results

Pending the commit-triggered Windows CI runs. The v3.2 preview workflow is configured to build both Community and Professional and run the existing regression suites. It now also runs the packaging guard matrix and PowerShell 5.1 synthetic toolkit tests. The private Store workflow is not triggered because no request marker exists.

After the push, this section must be updated with actual Windows run links, build warnings/errors, regression mode counts, French-resource checks and any failures. A successful existing preview workflow does not itself prove the official private package was generated or inspected.

## Package inspection and artifact

No official private Store MSIX was generated because the required environment protection is absent. Therefore there is no package manifest extracted from an actual candidate, no package hash, and no claim that the candidate passed a full MSIX inspection. The identity, manifest template, executable-version guard and package inspection checks were validated in validation-only mode and by code review only.

Expected artifact name when the protected workflow is later approved and run:

SysHealthPro-3.2.6.0-Community-x64-PRIVATE-STORE-CANDIDATE-UNSIGNED-NOT-SUBMITTED

Artifact SHA-256: not available; artifact not generated.

WACK was not available locally. It is not invoked in CI because its package testing may install the unsigned candidate. No package was installed and no SDK, WACK component or certificate was added.

## Remaining Partner Center and acceptance gates

- Verify private audience configuration and approved tester group in Partner Center.
- Configure and verify the private-store-preview GitHub environment with an owner-approved required reviewer.
- Review the unsigned candidate and checksum after the guarded workflow runs.
- Separately approve any Store submission, complete certification, and obtain the Store-signed package. No submission has occurred.
- Run physical performance profiles and device-provider checks.
- Complete human French review, interactive accessibility, actual DPI and installation/removal validation.
- Obtain owner acceptance of results before release disposition.

## Files changed

- .github/workflows/private-store-preview.yml — narrow, protected, read-only candidate workflow.
- .github/workflows/v32-preview.yml — adds toolkit and packaging guard tests to existing Windows CI.
- packaging/New-Msix.ps1 — exact private identity guards, manifest selection and package inspection.
- packaging/AppxManifest.PrivateStorePreview.template.xml — official private candidate manifest.
- packaging/Test-New-Msix.ps1 — validation-only configuration regression tests.
- src/SysHealthPro.csproj — guarded version and build-mode properties.
- development/v3.2/tools/Measure-SysHealthAcceptance.ps1 — CPU scales, zero-time baseline and session outcomes.
- development/v3.2/tools/Measure-SysHealthAcceptance.Core.ps1 — null-safe CIM counter conversion.
- development/v3.2/tools/Test-Measure-SysHealthAcceptance.ps1 — isolated PowerShell 5.1 synthetic runtime tests.
- development/v3.2/STORE-PRIVATE-PREVIEW.md — verified identity mapping, workflow controls and release gates.