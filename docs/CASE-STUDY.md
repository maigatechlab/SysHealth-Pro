# Case study: AI-assisted Windows diagnostics

## Problem
A Windows startup repair incident exposed the friction of manually executing storage, file-system and event-log queries. Earlier system stability concerns motivated broader checks. The objective was a single repeatable diagnostic workflow.

## Approach
The project combines IT troubleshooting experience with AI-assisted requirements definition, source generation, review, testing and documentation. The first PowerShell-based prototype encountered Smart App Control blocking. The next source preview moved to C# and WPF with direct Windows diagnostic APIs. The team chose not to bypass Windows security protections.

## Design decisions
- Keep diagnostics non-destructive, separate evidence from recommendations, and make missing data explicit.
- Interpret historical CHKDSK reports without claiming that they prove current drive health or file integrity.
- Use version-controlled source, synthetic fixtures and reproducible Windows CI.
- Pursue a no-cost open-source signing option after the project is ready for review.

## Evidence and limitations
The project has reached the public source and build-workflow stage. Automated build status can be verified in GitHub Actions. Passing parser tests will not establish live hardware support, driver behavior or application-control acceptance. There is no verified reduction in troubleshooting time yet. Those outcomes will be measured during later Windows validation.

## Portfolio relevance
The project demonstrates the process of translating an operational support problem into requirements, architecture, an iterative implementation and a security-conscious deployment plan. AI-assisted development is disclosed; runtime recommendations use deterministic rules.
