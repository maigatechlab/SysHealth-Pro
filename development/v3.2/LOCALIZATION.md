# English / Français localization

Status: Phase 1 implementation in progress; runtime and packaging acceptance is pending. Scope remains the complete bilingual application in both editions, not only translated tabs. See `PHASE1-VALIDATION.md` for changed files, actual checks, blockers, and remaining coverage. Public website French translation and Store localized listing are separate launch-track decisions.

## Phase 1 implementation note (2026-12-12)

The branch now has 393-entry shared English and French `.resx` catalogs, a `ResourceManager` presentation layer, `System default` / `English` / `Français` selection, and a merged `language` preference that preserves existing preference keys. Professional-only local-AI UI, prompt, and error text has a separate 19-entry English/French catalog, excluded from `StoreBuild=true`. `en-US` and `en-CA` use the neutral English catalog; `fr-CA` and `fr-FR` use the French satellite through culture fallback. The main dashboard, advanced tabs, known diagnostic labels and finding templates, report presentation, comparison, monitor, update text, and Professional local-AI prompt are wired to localized resources. The canonical diagnostic model and JSON remain English/stable; raw Windows event text is unchanged.

The shared catalogs have 393 matching entries; the Professional-only catalogs have 19 matching entries. The four catalogs pass local XML, placeholder, mapping-reference, packaging-script syntax, and diff checks. The local workspace has no .NET SDK or usable MSBuild, so neither edition has been built or run here. The Windows workflows are configured to compile both editions, run the regression modes, and verify the French satellite in build and preview package outputs. That workflow evidence is still pending.

Coverage is not yet complete: CHKDSK still parses English output only; some operating-system error details, provider-specific strings, third-party update titles, and raw Windows event messages remain in their source language. French practitioner review and real WPF/DPI/accessibility testing remain outstanding. Do not treat this implementation note as completion of the acceptance criteria below.

## UX
Settings or header language selector: System default / Langue du système, English, Français. Detect supported Windows UI culture initially (fr-* -> French; others -> English); explicit selection persisted and overrides it. Proposal: apply on app restart with clear bilingual instruction, avoid discarding scan/history or interrupting a running recorder. No network translation service. French terminology should be reviewed by a bilingual IT practitioner. English remains fallback for unknown locale; missing required translations fail CI rather than silently shipping incomplete bilingual UI.

## Architecture
Existing WPF UI is built in C# (App.cs, AdvancedPanel.cs); use .NET Framework ResourceManager with neutral English .resx and French .resx (or equivalent embedded resource catalogs). Set UI culture before constructing WPF window. Keep numeric/date formatting explicit and locale-aware for presentation, invariant for machine storage. If satellite assemblies are used, adjust both packaging scripts/workflows to include fr resources and verify the actual archive, not just the build directory. Add French to MSIX Resources only when actual localization is complete. Package identity and privilege manifests remain unchanged.

Separate stable diagnostic keys from localized labels: severity codes, metric/section IDs, assessment/priority IDs, event provider/channel/ID, bugcheck codes, comparison keys, scan state and raw evidence. Do not translate identifiers used in parsers, comparisons, tests or machine-readable export. Localize only at display/export layer; update model carefully to migrate legacy history (old English labels) with versioned compatibility. Keep raw Windows event text original; may be in OS language. Existing CHKDSK message parser expects English; French support requires structured evidence or separately tested French fixtures; disclose limitation until supported. Do not claim translation of raw event messages or improved parser coverage automatically.

Coverage: header, buttons, lookback, tabs, accessibility automation names, grid columns, progress/cancellation, findings, severity/unknown labels, diagnostics and recommendations, alerts, dialogs, confirmation/safety/privacy, history and comparison, monitor, update search, manual WinDbg, Professional experimental AI controls, FreezeGuard, HTML report headings and localized TXT/CSV presentation where appropriate. JSON and underlying diagnostic IDs remain stable. Raw event messages remain unmodified and clearly marked. Reports identify language, edition and version; use UTF-8, correct html lang, escaping, safe numeric/date formats.

## Initial glossary
| English | Français |
|---|---|
| Overview | Vue d'ensemble |
| Findings | Constats |
| Evidence and modules | Données et modules |
| History | Historique |
| Troubleshoot | Dépannage |
| Monitor | Surveillance |
| WinDbg (experimental) | WinDbg (expérimental) |
| Updates | Mises à jour |
| Safety and limitations | Sécurité et limites |
| FreezeGuard / System freezes | FreezeGuard / Blocages système |
| Run full diagnostics | Lancer le diagnostic complet |
| Export report | Exporter le rapport |
| High / Warning / Unknown | Élevé / Avertissement / Inconnu |
| Not tested | Non testé |
| Read-only diagnostics | Diagnostic en lecture seule |

## Acceptance
- Key parity and placeholder validation; no untranslated user-facing strings except documented technical names/raw evidence.
- Both editions run in en-US, en-CA, fr-CA, fr-FR; unsupported locale fallback and persisted selection across restarts.
- Same synthetic inputs yield identical severity codes, counts and machine-readable comparison results in both languages; validate decimal separators, UTC storage, HTML language and escaping, CSV safety.
- French layout at real Windows scaling 100/125/150/200%; long labels, keyboard navigation, screen reader names, dialogs and print.
- French CHKDSK fixtures separately tested or explicitly mark unsupported; no false healthy result.
- Package contains language resources, standard-user manifest and no AI in Community. Verify installed French UI and exports after approved signed deployment.

References:
https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/globalization-for-wpf
https://learn.microsoft.com/en-us/dotnet/framework/resources/packaging-and-deploying-resources-in-desktop-apps
