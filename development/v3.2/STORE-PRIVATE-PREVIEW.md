# SysHealth Pro Preview: private Microsoft Store packaging

## Verified Partner Center mapping

The owner verified these product identity values against a Partner Center screenshot.

| Field | Value | Status |
|---|---|---|
| Product name | SysHealth Pro Preview | Verified |
| Package Identity Name | MaigaTechLab.SysHealthProPreview | Verified |
| Publisher | CN=D373EB93-8F4C-4B1A-9507-24B8241828F7 | Verified |
| Publisher Display Name | Maiga Tech Lab | Verified |
| Package Family Name | MaigaTechLab.SysHealthProPreview_391jwzggqn0tm | Verified |
| Store ID | 9NZLFVNSQ192 | Verified |
| Store URL | https://apps.microsoft.com/detail/9NZLFVNSQ192 | Verified |
| Proposed package version | 3.2.6.0 | Packaging choice; not a Partner Center assignment |
| Architecture | x64 | Proposed packaging choice |
| Edition | Community only | Requested configuration |
| Intended audience | Free, private beta | Private audience and tester group not yet verified |
| Application ID | SysHealthPro | Stable ID retained in the manifest |

A computed publisher hash resolves the identity and publisher to the supplied package family name. The manifest display name is SysHealth Pro Preview. The private-beta description is “Private beta preview for authorized testers”; it does not reuse the experimental NOT-FOR-STORE description.

The candidate has not been generated, submitted, certified, Store-signed, or installed. The private audience configuration remains unverified. No Microsoft Store or Partner Center submission was made.

## Three separate package configurations

| Mode | Identity | Version | Purpose |
|---|---|---|---|
| Certified production Community | MaigaTechLab.SysHealthPro | Production version maintained by the certified package workflow | Existing production identity |
| Unsigned experimental development preview | MaigaTechLab.SysHealthPro.Preview | 3.2.5.0 | Engineering preview with explicit experimental and not-for-Store labeling |
| Official private Store preview | MaigaTechLab.SysHealthProPreview | Proposed 3.2.6.0 | Separate Community-only private beta candidate |

The private packaging mode is opt-in and guarded by the exact approved identity, publisher, publisher display name, package family and version. It requires StoreBuild=true and PreviewBuild=true. The project build fails if either property is absent. Existing certified production and experimental preview identity guards remain in place.

## Community execution and data isolation

The preview compile path selects this root:

%LOCALAPPDATA%\MaigaTechLab\SysHealthPro\Preview-3.2\Community

The production root remains:

%LOCALAPPDATA%\MaigaTechLab\SysHealthPro

No migration, overwrite or deletion of production preferences or history is performed. The Community package retains standard-user asInvoker execution with uiAccess=false, excludes Professional resources and Ollama integration, includes French resources and the four declared cultures en-US, en-CA, fr-CA and fr-FR. FreezeGuard functionality remains present, recording remains disabled by default, and explicit consent is required before recording.

The private manifest retains the stable application ID SysHealthPro, x64 architecture, Windows.Desktop minimum version 10.0.19041.0, and the existing runFullTrust capability used by this WPF full-trust package.

## Application and package version metadata

The application and diagnostic/report version remains 3.2.0-preview.6. The private preview build sets the executable file/assembly version and proposed MSIX version to 3.2.6.0. This is an intentional distinction: the application metadata identifies the preview source line, while the four-part MSIX version identifies the package update sequence. The packaging checks reject output whose metadata does not match both values.

## Guarded workflow and current blocker

The separate workflow is .github/workflows/private-store-preview.yml. It is restricted to a push on develop/v3.2-freezeguard-i18n that changes only development/v3.2/private-store-preview/REQUEST.yml. It has read-only repository permissions and does not expose a manual dispatch route.

Before the protected package job can start, a read-only preflight checks that the private-store-preview environment exists, has at least one configured required reviewer with self-review prevented, requires the owner attestation variable PRIVATE_STORE_PREVIEW_ENVIRONMENT_APPROVAL_VERIFIED=true (after the owner confirms administrator bypass is disabled), and the request file contains the fixed identity and package settings. The package job itself references that environment, so GitHub must release the job after its configured environment approval. The workflow never creates an environment or assumes protection exists. It builds, tests, inspects and uploads an artifact only; it has no submission, signing, installation or release step.

At the latest read-only GitHub check, the repository had only the github-pages environment. The required private-store-preview environment and its reviewer protection were absent. The request file is not present, so this workflow has not been triggered. This is a release blocker: no official private Store candidate will be generated until the owner creates the environment, configures an appropriate required reviewer, and verifies the protection. The workflow preflight will fail closed if the environment is missing, has no required reviewer, permits self-review, or lacks the owner attestation. The environment API does not expose the administrator-bypass UI setting; the attestation makes the owner verify it instead of assuming it is disabled.

When the owner is ready to request the package, the marker file must contain these exact fields (and no tester accounts or secrets):

request: private-store-preview
package_identity: MaigaTechLab.SysHealthProPreview
publisher: CN=D373EB93-8F4C-4B1A-9507-24B8241828F7
version: 3.2.6.0
architecture: x64
edition: Community
not_submitted: true

The existing experimental preview workflow remains separate and continues to produce its clearly labeled unsigned experimental artifact when its existing triggers run. That artifact is not the official private Store preview.

The environment API read check uses the repository Actions read permission documented by GitHub: https://docs.github.com/en/rest/deployments/environments

## Candidate inspection and publication status

When the owner has verified the environment and submits the explicit request, the protected workflow builds Community with StoreBuild=true, PreviewBuild=true and PrivateStorePreview=true. It runs the Community parser and integration suite, the packaging guard tests, and the PowerShell 5.1 synthetic toolkit tests.

The packaging script checks the generated MSIX identity, publisher, publisher display, package version, x64 architecture, expected package family, stable application ID, four language declarations, French satellite assembly, standard-user executable manifest, minimum Windows version, capability set, private-beta labels and branded logo dimensions. It also checks the executable’s file and assembly version plus AssemblyInformationalVersion metadata and rejects Professional resources. It writes a SHA-256 checksum and uploads an artifact named:

SysHealthPro-3.2.6.0-Community-x64-PRIVATE-STORE-CANDIDATE-UNSIGNED-NOT-SUBMITTED

This name explicitly states that the artifact is unsigned and not submitted. A generated CI artifact would not be Microsoft Store-signed or certified.

Windows App Certification Kit was not available locally. It is not invoked by the workflow because its package tests can install the unsigned package; installation is prohibited for this candidate. No SDK or additional tool was installed to obtain WACK.

## Remaining owner and Store steps

1. Create the private-store-preview GitHub environment and configure an appropriate required reviewer. Verify the environment protection in repository settings and through the read-only preflight.
2. Confirm the private audience and approved tester group in Partner Center. The audience configuration has not been verified.
3. Add the explicit request file only after the environment protection is confirmed. The workflow approval must complete before any candidate build or generation.
4. Review the uploaded unsigned artifact, package manifest, Community boundary, language resources, data isolation checks and checksum.
5. Separately approve any Partner Center submission. This preparation does not authorize or perform submission.
6. Complete Store certification and obtain the Store-signed package through Partner Center before considering installation. Verify identity, signature, package family, language support and standard-user execution on an approved test device.
7. Complete the outstanding physical performance, device-provider, French human review, accessibility, DPI, package installation/removal and owner release-acceptance gates.

## References

- Microsoft Store visibility options: https://learn.microsoft.com/windows/apps/publish/publish-your-app/msix/visibility-options
- Microsoft Store readiness checklist: https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist
- GitHub REST API for deployment environments: https://docs.github.com/en/rest/deployments/environments