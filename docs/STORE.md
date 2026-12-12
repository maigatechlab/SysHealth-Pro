# Microsoft Store distribution

The Community edition uses an asInvoker manifest and shares the diagnostic engine with the administrator edition. Protected providers may return unknown. It uses the restricted runFullTrust capability for its Win32/WPF desktop process, not administrator elevation. Store approval of this capability is required.

The Community MSIX workflow builds and packages an unsigned MSIX. The default package identity is the registered Partner Center product identity. The unsigned development artifact is not a Store-certified or signed package. Do not install it by disabling security controls or treating it as a signed product.

## Submission checklist

1. Product identity is assigned in Microsoft Partner Center for SysHealth Pro (publisher: Maiga Tech Lab).
2. Registered package identity defaults:
   - Name: `MaigaTechLab.SysHealthPro`
   - Publisher: `CN=D373EB93-8F4C-4B1A-9507-24B8241828F7`
   - PublisherDisplayName: `Maiga Tech Lab`
   - Store ID: `9N4P266F8CQC`
   - Package family name: `MaigaTechLab.SysHealthPro_391jwzggqn0tm`
3. Run Community MSIX CI with those exact values and a version ending in .0 (3.1.2.0 is the certified private-audience Store update). The script verifies the generated MSIX manifest. Do not upload an artifact if its identity or version differs from Partner Center.
4. Download the MSIX artifact. Complete the Store listing, privacy policy, support details, age rating, and justification for runFullTrust (WPF desktop app using local read-only Windows diagnostic APIs; no elevation or automatic repairs).
5. Test on a suitable Windows environment and run Windows App Certification Kit as applicable. Verify standard-user behavior, protected-provider access errors, report exports, and no telemetry.
6. Submit for certification. Microsoft signs accepted Store MSIX packages. Both 3.1.1.0 and 3.1.2.0 passed Store certification according to the Partner Center status shown by the operator. The operator reported enabling Smart App Control and successfully scanning with 3.1.1.0, and confirmed the corrected icon and version in 3.1.2. Independent installed-package signature output and broader hardware/DPI validation are still outstanding.

Privacy: https://github.com/maigatechlab/SysHealth-Pro/blob/develop/v3.1-beta/docs/PRIVACY.md

References:
- https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist
- https://learn.microsoft.com/en-us/windows/apps/publish/faq/get-started-with-the-microsoft-store
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations

## Store feature boundary and listing

The 3.1.2.0 candidate excludes generative AI at compile time. Do not advertise Ollama or generated interpretations in the Community Store listing. Update the Partner Center generative-AI declaration and IARC answers to match the actual package; optional Windows Update catalog results and external links remain, so evaluate the online-content question separately. Professional retains experimental local AI. CI runs an edition-specific tab and assembly-boundary regression and checks the packaged executable for the excluded inference endpoint/UI markers. Store certification and private distribution have occurred; the GitHub MSIX artifact remains unsigned and is not the Store-distributed package. The app window presents standard-user diagnostic limitations without embedding a certification-pending status in its product UI.

The package icons are derived from the shared `store-assets/branding/Store-Icon-300.png` asset. The desktop executable embeds `store-assets/branding/SysHealthPro.ico` and loads the same seven-frame icon for its WPF window.

## Website and distribution status

The project website is prepared under `docs/` and awaits GitHub Pages activation. Keep the restricted Store link and private audience until the owner explicitly approves a public launch. Do not change Store visibility, merge, tag or publish an application release as part of website deployment.
