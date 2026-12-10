# Security policy

SysHealth Pro is an unsigned development preview. Do not disable Smart App Control, Defender, AppLocker or other application policies to execute it. A trusted digital signature and Windows validation are prerequisites for a production release.

The intended application behavior is local, read-only diagnostics and user-initiated report exports. Administrator privileges are requested for access to Windows diagnostic providers.

Please report potential security issues privately to the maintainer through GitHub private vulnerability reporting if enabled, or contact the maintainer via their GitHub profile. Do not include personal identifiers, raw logs, credentials, dumps, or exploit material in public issues. If no private channel is available, request one without revealing sensitive details.

No signing keys or certificates belong in this repository. CI has read-only repository token permissions and uses no signing secrets.
