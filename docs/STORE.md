# Microsoft Store distribution

The Community edition uses an asInvoker manifest and shares the diagnostic engine with the administrator edition. Protected providers may return unknown. It uses the restricted runFullTrust capability for its Win32/WPF desktop process, not administrator elevation. Store approval of this capability is required.

The Community MSIX workflow builds and packages an unsigned MSIX. The default development identity is a placeholder, not a registered Store identity. Do not install it by disabling security controls or treating it as a signed product.

## Submission checklist

1. Register an individual Windows developer account in Microsoft Partner Center (verify applicable registration terms). Reserve the product name.
2. Copy package Identity/Name, Identity/Publisher and PublisherDisplayName from Product identity.
3. Run the Community MSIX workflow manually with those exact values and a new version number ending in .0.
4. Download the MSIX artifact. Complete the Store listing, privacy policy, support details, age rating, and justification for runFullTrust (WPF desktop app using local read-only Windows diagnostic APIs; no elevation or automatic repairs).
5. Test on a suitable Windows environment and run Windows App Certification Kit as applicable. Verify standard-user behavior, protected-provider access errors, report exports, and no telemetry.
6. Submit for certification. Microsoft signs accepted Store MSIX packages. Store certification and actual Smart App Control behavior remain unverified until tested.

Privacy: https://github.com/maigatechlab/SysHealth-Pro/blob/main/docs/PRIVACY.md

References:
- https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist
- https://learn.microsoft.com/en-us/windows/apps/publish/faq/get-started-with-the-microsoft-store
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations
