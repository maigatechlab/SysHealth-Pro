# Separate Microsoft Store Private Preview

## Goal and current status

The requested outcome is a Community test application that Windows installs with Microsoft Store signing while the certified SysHealth Pro 3.1.2 installation remains a separate product. A Store-signed private preview requires a distinct product/app identity and a Partner Center submission that passes the Store's validation and certification path. The Store signs packages for Store distribution; this preparation does not submit or install any package.

Microsoft's [MSIX visibility guidance](https://learn.microsoft.com/windows/apps/publish/publish-your-app/msix/visibility-options) describes a private audience as listing/acquisition restricted to selected people, commonly for beta tests. The audience is chosen during submission; Microsoft notes that a product submitted with a public audience cannot later be switched to private. Private audience members sign in with the personal Microsoft account associated with the address in the known-user group. A private link is required. Private audience access does not prevent invited testers from sharing screenshots or information outside the group, so use only approved testers and do not treat the Store audience as a confidentiality control. The release owner must review current Partner Center behavior before submission.

Microsoft's [MSIX Store readiness checklist](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist) requires package identity values to match the Product identity page. It states that Microsoft Store distribution does not require the publisher's own code-signing certificate because the Store signs the package. The checklist also calls out a privacy policy URL for WPF/Desktop Bridge apps even where personal information is not collected, plus listing assets and age-rating requirements. App identity reservation and values must be obtained in Partner Center; none are invented here.

## Identity mapping for the separate product

The tentative listing title is **SysHealth Pro Preview**. This display title is not a package identity. The exact values below must be copied from Partner Center after the separate product/name reservation exists.

| Manifest or Store field | Source / required action | Current value |
|---|---|---|
| Listing display name | Reserve a separate name for a new Partner Center product; verify localized names and listing visibility | `SysHealth Pro Preview` is tentative only |
| `Package/Identity/@Name` | Partner Center Product identity page for the new product | **TBD — do not guess** |
| `Package/Identity/@Publisher` | Partner Center assigned publisher identity for this product | **TBD — do not copy from the certified product without verification** |
| `Package/Properties/PublisherDisplayName` | Exact Partner Center publisher display name | **TBD** |
| Four-part package version | Owner-selected, valid update version for this separate package; check Store package version rules and prior private submissions | **TBD — not `3.1.2.0`** |
| `Package/Identity/@ProcessorArchitecture` | Confirm supported Store target; current candidate is x64 | `x64` candidate |
| Application ID | Keep stable within this product after confirming the final manifest | Current template uses `App`; review before first submission |
| Store product ID / URL | Created by Partner Center after product reservation | **TBD** |
| Package family name | Derived by Windows from the reserved identity and publisher; verify after Store acquisition | **TBD** |
| Audience / known-user group | Create a private audience and add approved tester accounts in Partner Center; do not store email addresses in this repository | **TBD — owner controlled** |
| Store signing evidence | Download the package returned by the private Store flow after certification; preserve package hash and Store signature evidence | **Not available until a future approved submission** |

The existing experimental build uses `MaigaTechLab.SysHealthPro.Preview`, publisher `CN=D373EB93-8F4C-4B1A-9507-24B8241828F7`, and package version `3.2.5.0`. These hardcoded values identify the unsigned engineering artifact and do **not** establish a reserved Partner Center identity or a Store-approved package. The package name says experimental/unsigned/not for Store. A future private Store build must validate against Partner Center values, not assume these experimental values are reserved.

## Data isolation design

The current preview compile path sets `PREVIEW_BUILD`; `Advanced.DataRoot` then uses:

```text
%LOCALAPPDATA%\MaigaTechLab\SysHealthPro\Preview-3.2\Community
```

The existing production default remains:

```text
%LOCALAPPDATA%\MaigaTechLab\SysHealthPro
```

Community preferences, history and `FreezeGuard` are beneath the selected root. The preview source path is selected by the preview build constant and edition, not by replacing the production defaults. Before packaging a Store private preview, require both `StoreBuild=true` and `PreviewBuild=true`; inspect the built assembly's compile-time preview boundary and manifest; and test that preview preferences/history and recorder files are confined to the preview root. Preserve production file hashes and directory inventory before and after any approved test. Do not migrate, merge, overwrite or delete production data. A unique Store package family adds package identity separation, but does not replace verification of this application-level data path.

## Fail-closed workflow design (not implemented)

Use a separate workflow and packaging entry point after Partner Center fields are known. Do not change production defaults in `packaging/New-Msix.ps1` or the existing certified workflow.

1. Trigger only by manual dispatch on `develop/v3.2-freezeguard-i18n`; pin the workflow to that ref and require an environment approval before packaging. No pull-request, tag, schedule or general `develop` trigger.
2. Read the four identity/version values from protected environment configuration populated from the new Partner Center product. Do not put tester email addresses, account tokens or private group membership in the repository or artifact.
3. Fail closed if any identity field is empty, matches the production `MaigaTechLab.SysHealthPro` identity, equals the certified `3.1.2.0` version, or differs from the approved Partner Center mapping. Require Community, `StoreBuild=true`, `PreviewBuild=true`, x64, standard-user `asInvoker`/`uiAccess=false`, no Professional resources/Ollama code, all four language resources, and the preview data root.
4. Build and inspect only. Name the artifact with the exact reserved private-preview identity/version and `PRIVATE-STORE-PREVIEW-NOT-SUBMITTED`. Never call a Partner Center submission or release API, publish an artifact as a release, or overwrite the production package artifact.
5. Require review of manifest values, French satellite, app-data path, package contents and SHA-256 before the release owner handles any upload. A CI artifact before certification is **not** Store-signed and must not be installed under this route.
6. After a separately authorized private submission passes certification, obtain the signed package through Partner Center/Store acquisition. Verify package identity, version, architecture, signature/trust and Community privileges before test installation on an isolated device.

The existing preview workflow currently creates an experimental unsigned package. It is not a private Store workflow and does not satisfy step 6. No new workflow was added because the required Partner Center mapping is unavailable and the owner explicitly prohibited package submission.

## Future read-only verification commands

Run these only after the owner obtains an approved Store-signed package. Replace placeholders with Partner Center values. These commands inspect; they do not install the package or modify trust settings.

```powershell
$packagePath = 'C:\ApprovedTestArtifacts\SysHealthPro-Preview.msix'
$identityName = '<Partner-Center Identity Name>'
$expectedPublisher = '<Partner-Center Publisher>'
$expectedVersion = '<approved four-part version>'

Get-FileHash -LiteralPath $packagePath -Algorithm SHA256
Get-AuthenticodeSignature -LiteralPath $packagePath |
  Select-Object Status, StatusMessage, SignatureType,
    @{Name='SignerThumbprint';Expression={$_.SignerCertificate.Thumbprint}}

# Use Windows SDK SignTool for MSIX package-signature verification.
& 'C:\Program Files (x86)\Windows Kits\10\bin\<sdk-version>\x64\signtool.exe' verify /pa /v $packagePath
if ($LASTEXITCODE -ne 0) { throw 'MSIX signature verification failed.' }

$app = Get-AppxPackage -Name $identityName
$app | Select-Object Name, Publisher, Version, Architecture, PackageFamilyName, SignatureKind, Status
if ($app.Name -ne $identityName -or $app.Publisher -ne $expectedPublisher -or
    [string]$app.Version -ne $expectedVersion -or $app.SignatureKind -ne 'Store' -or
    [string]$app.Status -ne 'Ok') { throw 'Installed package identity or Store trust evidence differs from the approved mapping.' }

$manifest = Get-AppxPackageManifest -Package $app
$manifest.Package.Identity
$manifest.Package.Resources.Resource | Select-Object Language
```

For pre-install manifest review, inspect the MSIX read-only as a ZIP and parse `AppxManifest.xml`; do not extract it into the production application or install it. Compare the package family name with the production app and verify that the preview root is `Preview-3.2\Community`. Capture pre-test and post-test SHA-256 inventories for production preference/history files. Do not use `Add-AppxPackage`, create certificates, or change Defender, Smart App Control, SmartScreen, or Windows trust settings as part of this preparation.

## Release owner actions required

1. In Partner Center, reserve the tentative display name and create a separate product. Set the audience to private before its first submission; Microsoft documents that a product first submitted to a public audience cannot later be switched to private.
2. Copy the assigned identity name, publisher, publisher display name, product ID/URL and approved version mapping into the separately protected workflow configuration after reviewing the exact manifest mapping.
3. Create the private tester group from approved accounts and provide testers the private listing link using the approved channel.
4. Review the product listing, privacy policy URL, age rating and real package screenshots; approve the package submission and complete Microsoft's certification process. This is the step that allows a Store-signed test package to be returned; no submission occurred in this phase.
5. Download the Store-signed Community package and verify it with the commands above before installing on a disposable or approved test device.
6. Run standard-user, isolation, English/French, performance, accessibility, DPI and safe removal checks. Preserve package hash, device and test evidence in the acceptance record.

## References

- [Choose visibility options for MSIX apps](https://learn.microsoft.com/windows/apps/publish/publish-your-app/msix/visibility-options)
- [Microsoft Store readiness checklist for MSIX apps](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist)
- [Microsoft Store signing FAQ](https://learn.microsoft.com/en-us/windows/apps/publish/faq/get-started-with-the-microsoft-store)
- [MSIX troubleshooting and package-family data paths](https://learn.microsoft.com/en-us/windows/msix/msix-troubleshooting-guide)
