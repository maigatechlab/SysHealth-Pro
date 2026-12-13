# French Practitioner Review Inventory

## Review status

No human French practitioner review is claimed. The English and French resource catalogs have passed automated resource-key and placeholder checks, but automated checks cannot approve terminology, tone, regional usage, long-label clarity or diagnostic meaning.

The full current resource inventory is [`FRENCH-REVIEW-INVENTORY.csv`](FRENCH-REVIEW-INVENTORY.csv) with **679 rows**: 660 shared Community/application strings and 19 Professional-only strings. It includes exact English and French text, a context category, a reviewer-suggestion field, approval status, reviewer and review date. All entries are marked **Pending human practitioner review**. Most suggested-correction cells are blank; eight high-risk entries contain draft editorial suggestions for the practitioner to accept, reject or replace. Those suggestions are not approved translations.

## High-risk FreezeGuard terminology

The table highlights context and review questions. Proposed wording is a discussion aid only and must not be copied into the catalogs without practitioner review and regression updates.

| Resource key | Current English | Current French | Reviewer check / tentative suggestion | Status |
|---|---|---|---|---|
| `FreezeGuardConsentTitle` | Allow local FreezeGuard recording? | Autoriser l’enregistrement local FreezeGuard? | Confirm whether French Canadian and European wording should include “de FreezeGuard” and French question-mark spacing. Draft: « Autoriser l’enregistrement local de FreezeGuard ? » | Pending |
| `FreezeGuardStateDegraded` | Recording with limited data | Enregistrement avec données limitées | Confirm whether “état dégradé” is suitable to practitioners and distinguish it from partial provider coverage. Draft: « Enregistrement dégradé — données limitées » | Pending |
| `FreezeGuardLastDurable` | Last durable sample | Dernier échantillon enregistré durablement | Verify that “durable” communicates confirmed persistence to disk rather than an attempted write. Consider “Dernier échantillon écrit de façon durable.” | Pending |
| `FreezeGuardRetentionPolicy` | Retention target; storage cap; valid expired segments may be removed; corrupt evidence is retained | Objectif de conservation; limite de stockage; les segments valides expirés peuvent être supprimés; les données corrompues sont conservées | Confirm “conservation,” “expiration” and “données corrompues” remain distinct and accurately describe intentional removal. | Pending |
| `FreezeGuardStorageRecyclePolicy` | Validated routine telemetry may expire early; significant evidence is protected; corrupt segments are preserved; recording may stop at capacity | La télémétrie courante validée peut expirer plus tôt; les indices importants sont protégés; les segments corrompus sont conservés; l’enregistrement peut s’arrêter | Confirm “indices importants” is the right technical term. Possible alternative: “éléments probants importants” or “indices d’incident importants”; verify wording does not imply every event is retained. | Pending |
| `FreezeGuardIncidentInterrupted` | Recording ended unexpectedly; cause unknown | Enregistrement terminé de façon inattendue; cause inconnue | Confirm distinction between recorder interruption and an unexpected Windows restart. Draft: « Enregistrement interrompu; cause inconnue. » | Pending |
| `FreezeGuardIncidentUiStall` | Possible application interface stall | Possible blocage de l’interface de l’application | Draft for grammar/clarity: « Blocage possible de l’interface de l’application. » Confirm it remains explicitly suspected and application-scoped. | Pending |
| `FreezeGuardIncidentSystemHang` | Possible system-wide responsiveness loss | Possible perte de réactivité du système | Draft: « Perte possible de réactivité à l’échelle du système. » Confirm this does not imply a confirmed system freeze. | Pending |
| `FreezeGuardIncidentUnexpectedRestart` | Unexpected restart evidence | Indices de redémarrage inattendu | Confirm this describes evidence only and not a proven cause or freeze. | Pending |
| `FreezeGuardReportLimitations` | Evidence is incomplete and correlational; suspicion does not confirm a freeze, hardware fault or root cause | Les éléments sont incomplets et corrélationnels; une suspicion ne confirme pas un blocage, une panne matérielle ni une cause première | Review technical naturalness of “corrélationnels” and whether “éléments probants” is clearer. Suggested draft: « Les éléments probants sont incomplets et reposent sur des corrélations… » | Pending |
| `FreezeGuardSafetyGraphics` | Windows graphics recovery shortcut (Windows+Ctrl+Shift+B) | raccourci de récupération graphique de Windows (Windows+Ctrl+Maj+B) | Confirm the localized key name “Maj” and whether “récupération de l’affichage” is preferred. | Pending |
| `FreezeGuardSafetyForced` | Forced shutdown is a last resort; can lose unsaved work; no automated recovery | L’arrêt forcé est un dernier recours; peut faire perdre le travail non enregistré; aucune reprise automatisée | Confirm clarity and consistency with the product's non-automated guidance. | Pending |
| `FreezeGuardReportTitle` | FreezeGuard incident report | Rapport d’incident FreezeGuard | Confirm product-name placement and capitalization in both French locales. | Pending |

## Required reviewer checklist

1. Review every row of the CSV, not only the highlighted strings. Enter corrections in the reviewer-suggestion column; retain the existing English/French source text unchanged during review.
2. Use a Windows diagnostics practitioner fluent in French, with explicit review for both `fr-CA` and `fr-FR`. Record reviewer, date, locale and rationale for each accepted change.
3. Confirm technical terms for CHKDSK, event evidence, retention, boot evidence, provider coverage, durability checkpoints, stale/unavailable/timed-out data, incident classification, uncertainty and alternative explanations.
4. Review consent disclosure and storage path, all recorder states/failures, consent and deletion dialogs, recovery guidance, manual observations and HTML/TXT/CSV reports.
5. Check placeholders and plural/number/date formatting after any approved copy change. Keep diagnostic identifiers, severity values, event IDs, timestamps and JSON codes invariant.
6. Preview long strings in both French locale choices; document wrapping, truncation and any accessibility-name changes. The CSV does not show WPF rendering.

## Current catalog facts

- Catalog files: `src/Resources/Strings.resx` / `Strings.fr.resx`, and `src/Resources/Professional/Strings.resx` / `Strings.fr.resx`.
- Automated parity: 660 shared catalog keys and 19 Professional-only keys matched English/French key sets at generation; workflow placeholder-parity tests passed on code commit `24b3eb5`.
- The one French catalog is used with `fr-CA` and `fr-FR`; display formatting follows the selected UI culture. Regional practitioner wording and layout remain untested.
- Technical labels, Windows event/provider names, product names, metric identifiers and raw operating-system messages may remain invariant/English by design. See `LOCALIZATION.md` for the raw-evidence boundary.
- No human practitioner approval is inferred from catalog parity, automated tests or this proposed wording.
