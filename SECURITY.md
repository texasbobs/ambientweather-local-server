# Security policy

## Supported versions

Security fixes are developed on the current `develop` branch. A public release support window has not yet been established. Do not assume older upstream container images receive modernization security fixes.

## Reporting a vulnerability

Do not file exploitable details, credentials, personal data, raw captures or infrastructure identifiers in a public issue. Use GitHub private vulnerability reporting if enabled. If unavailable, contact maintainers through a private channel listed on the project GitHub profile and request a confidential route. Include affected revision, impact and a minimal sanitized reproduction. Never attach live tokens or unredacted configuration.

Maintainers should acknowledge privately, assess scope and impact, coordinate a fix and disclosure, and rotate exposed credentials with their owner. A source correction does not revoke an exposed credential. Avoid publishing proof-of-concept details before coordinated resolution.

## Container acceptance

Evaluate the application/runtime and SDK build stage separately on Linux AMD64 and ARM64. All four must pass. Scan all severities and secrets. Retain every vulnerability, including accepted risks.

- Block secrets, failed scans or SBOM generation, missing or malformed evidence, unavailable advisory data, unknown severity and indeterminate remediation status. Exceptions cannot override these failures.
- Remediate applicable available fixes at every severity. A published package version triggers a block pending remediation, documented evidence that the fix is unavailable for the affected image, or a specific maintainer exception.
- Require explicit maintainer approval for every unresolved high or critical finding, even when no applicable fix exists.
- Permit medium and low findings without an available fix subject to documented release disclosure.

Record exceptions in `tools/container_policy.json` with the exact CVE, package, installed version, affected image and architecture, rationale, maintainer approval reference and expiration date. See [dependency maintenance](project-docs/DEPENDENCY_MAINTENANCE.md) for the full scope and [release review](project-docs/RELEASE_REVIEW.md) for verification. Functional qualification grants no vulnerability approvals.


### Temporary SDK tooling exception

The maintainer approved a temporary exception for CVE-2026-128145 in Microsoft.Bcl.Cryptography 10.0.2, bundled with the SDK's unused dotnet-user-jwts tooling. It applies only to the pinned .NET SDK 10.0.405 Noble image on AMD64 and ARM64, expires January 7, 2027, and accepts residual build-environment risk. The vulnerable tooling is not distributed with ALS. Reassess before public preview publication and remove the exception when a corrected compatible SDK image becomes available. The finding remains in all scanner reports and SBOM evidence.

## CodeQL analysis

Use the advanced CodeQL workflow in `.github/workflows/codeql.yml` for pushes and pull requests targeting `main` and `develop`, weekly analysis, and manual runs. Analyze C#, Python and GitHub Actions. The C# job must restore and Release-build the complete locked .NET 10 solution so CodeQL observes all modernized application projects; do not narrow it to legacy paths. Keep every action pinned to a reviewed full commit SHA and grant only read access plus `security-events: write` for result upload. The workflow must not gain package publishing, deployment, environment or identity-token permissions. Treat failed or missing language analyses and result uploads as incomplete security qualification; maintainers must review actual hosted analysis coverage before claiming the modernized code is covered.
