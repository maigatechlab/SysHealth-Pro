# English / Français localization

Status: Phase 1/1B automated Windows validation passed; the owner conditionally accepted Phase 1B as an automated engineering baseline at `70b1a0fc514ca9c5ae5cb68a32f2898ed39cda01`. Phase 2 was accepted as an automated engineering baseline at `dfad02f6ba6b6ca4420499d5951e415edbab575c`; Phase 3A's invariant boot-change and event-history codes plus English/French presentation strings passed Windows CI at `fddbc6d0bc645a6eb071d6b7f4230fd599968a01`. Phase 3B's bilingual dashboard, consent, incident, observation, retention and report resources passed exact key/placeholder and four-culture regression checks on `83c30f42ef610a030992eda38e1c4672ba995ad1`. Phase 3C adds localized recorder health/failure states, protected-evidence and rolling-retention disclosure, recovery evidence state, provider-issue summaries, expired-history presentation and a bounded-segment failure state. A local XML check found 660 English and 660 French keys with no missing, extra, duplicate or placeholder mismatch; the Phase 3C Windows localization regression is pending CI. Stable codes, metrics and JSON remain invariant. This does not pass the mandatory physical-hardware, representative-device performance, interactive accessibility, real-DPI, French practitioner-review or signed-installation release gates. Scope remains both editions, not only translated tabs. Public website French translation and Store localized listing are separate launch-track decisions.

## Phase 1 implementation note (2026-12-12)

The branch has English and French `.resx` catalogs, a `ResourceManager` presentation layer, `System default` / `English` / `Français` selection, and a merged `language` preference that preserves existing preference keys. Professional-only local-AI UI, prompt, and error text is in a separate catalog excluded from `StoreBuild=true`. `en-US` and `en-CA` use neutral English resources; `fr-CA` and `fr-FR` use the French satellite through culture fallback. Phase 1 automated Windows validation passed, including both editions, package resource inclusion, preference persistence, and Community/Professional boundaries. Phase 1B adds bilingual CHKDSK parsing, structured event XML extraction, preview data isolation and localized export/culture regressions; its results are recorded separately.

The Phase 1, Phase 1B, Phase 2, Phase 3A and Phase 3B reports record completed automated Windows results. The English and French catalogs each contain 635 keys with no missing, extra or duplicate keys; the Windows regression also checks placeholder parity. The new `BootIdentityChanged` code is presented as a separate localized finding; provider coverage values (Confirmed, Partial, Unavailable, TimedOut, Error, Delayed and Unknown) also use resource labels. FreezeGuard stores invariant incident, provider, metric, state, event and severity codes; only presentation labels pass through `FreezeGuardLocalization` and the shared `ResourceManager` catalogs. Phase 3B's English/French dashboard labels, consent, observations, recovery guidance, deletion and reports passed the automated culture suite. Raw operating-system messages, technical identifiers and some provider/third-party strings remain in their original language; French practitioner validation is still required. The Phase 3B test report records the Windows runs and unpassed user/device gates.

Coverage remains intentionally bounded: CHKDSK supports tested English and French summary forms, and unknown, incomplete, ambiguous or unsupported reports remain explicit. Event classification prefers provider/channel/event ID/version and an allowlist of structured fields. Raw Windows messages and technical identifiers remain untranslated. Other operating-system error details, provider-specific strings and third-party update titles may remain in their source language. French practitioner review and real WPF/DPI/accessibility testing remain outstanding.

## UX
Settings or header language selector: System default / Langue du système, English, Français. Detect supported Windows UI culture initially (fr-* -> French; others -> English); explicit selection persisted and overrides it. Proposal: apply on app restart with clear bilingual instruction, avoid discarding scan/history or interrupting a running recorder. No network translation service. French terminology should be reviewed by a bilingual IT practitioner. English remains fallback for unknown locale; missing required translations fail CI rather than silently shipping incomplete bilingual UI.

## Architecture
Existing WPF UI is built in C# (App.cs, AdvancedPanel.cs); use .NET Framework ResourceManager with neutral English .resx and French .resx (or equivalent embedded resource catalogs). Set UI culture before constructing WPF window. Keep numeric/date formatting explicit and locale-aware for presentation, invariant for machine storage. If satellite assemblies are used, adjust both packaging scripts/workflows to include fr resources and verify the actual archive, not just the build directory. Add French to MSIX Resources only when actual localization is complete. Package identity and privilege manifests remain unchanged.

Separate stable diagnostic keys from localized labels: severity codes, metric/section IDs, assessment/priority IDs, event provider/channel/ID/version, bugcheck codes, comparison keys, scan state and raw evidence. Do not translate identifiers used in parsers, comparisons, tests or machine-readable export. Localize only at display/export layer; preview history and preferences use edition-specific paths and do not migrate production data. Keep raw Windows event text original; it may be in the OS language. CHKDSK uses separate English/French fixtures and conservative number grouping; unsupported language forms remain unsupported rather than clean. Event XML parsing is size-bounded, DTD-disabled and provider/version-specific; only documented allowlisted fields are retained. If structured evidence is insufficient, a narrowly tested English/French formatted-message fallback is marked incomplete. Do not claim translation of raw event messages.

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

Phase 3C's human review checklist is in `RELEASE-ACCEPTANCE.md`: it covers `fr-CA` and `fr-FR` terminology, date/number formatting, long labels at real DPI scales, keyboard order/focus, automation names/live status, actual screen-reader output and bilingual HTML/TXT/CSV presentation. These checks remain untested until a French-speaking practitioner and assistive-technology reviewer perform them on Windows.

References:
https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/globalization-for-wpf
https://learn.microsoft.com/en-us/dotnet/framework/resources/packaging-and-deploying-resources-in-desktop-apps
