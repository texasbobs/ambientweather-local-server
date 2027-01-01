# Public release privacy review

## Distribution, startup and compatibility

The ALS release lifecycle is download, deploy and start. An application upgrade is stop the existing application, deploy the new version and start it; concurrent old and new ALS versions are not required. Administrators select deployment architecture and manage service registration, backups and rollback. ALS does not mandate a service manager, directory layout, symlink, atomic switching procedure or deployment orchestration.

For each claimed release target, verify that the exact release artifact can be downloaded, deployed and started and that the existing supported configuration remains compatible. Preserve external configuration, credentials and persistent safety state. Invalid or incompatible safety state must continue to fail unsafe; no automatic configuration or safety-state migration is introduced. Document every required configuration change and migration instruction in the applicable version's `CHANGELOG.md` release notes. If a release requires a migration, do not infer or perform it from generic deployment steps; follow the version-specific release notes and separately approved migration procedure.

The [installation guide](../user-documentation/installation/index.md) provides concise platform-specific start guidance. Target runtime qualification does not establish service registration or administrator backup/rollback practices. Those remain deployment-owner responsibilities.

The [Phase 9 distribution qualification matrix](PHASE9_DISTRIBUTION_QUALIFICATION.md) records maintainer-confirmed hosted build, package and execution qualification for Windows x64, Linux x64, Linux ARM64, Docker AMD64 and Docker ARM64 after revision `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`. This qualifies application distribution execution in the tested runner environments, not physical Raspberry Pi hardware. Keep the release gate open until the exact tagged release artifact is downloadable and its identity, checksum/provenance, compatibility and current release-candidate image evidence are reviewed.

## Approved qualification scope and deferrals

Physical Raspberry Pi 4/5 qualification, lightning detector field qualification, and external safety-client reconnection/unattended commissioning are deferred until after public preview. Native hosted ARM64 execution does not qualify Pi hardware. Until external clients are commissioned, unattended safety automation is not qualified. SafetyMonitor remains disabled by default. Physical power-loss testing and certification of storage hardware, power supplies and virtualization infrastructure are outside ALS application qualification and are not application release gates. This scope decision does not reduce software requirements for durable safety state, detectable storage failure, restart guards, weather reevaluation or fail-unsafe recovery. The seven-day production endurance acceptance requirement remains unchanged and is still a release gate.

Use [the contributor checks](https://github.com/philosowaffle/ambientweather-local-server/blob/main/CONTRIBUTING.md). Record revision, scope, exceptions, reviewer and decision in a redacted review record. Hold publication while any finding lacks disposition.

1. Verify the exact branch, index, commit and remote refs. Inspect all local refs, reflogs, tags, messages, paths, historical blobs and available unreachable objects in a private workspace. Audit remote-only branches, forks, releases, CI artifacts, logs and published documentation separately. Preserve public attribution and Git authorship.
2. Inventory tracked, staged, untracked and ignored files, including dependency outputs and generated debug data. Look for identities, addresses, site topology, connection details, location clues, secrets and sensitive captures. Compare known credentials locally in memory only, with no shell interpolation, tracing, matched lines or exported secrets. Never supply deployment secrets to CI.
3. Review example settings, scripts, dashboard JSON, fixture headers and payloads, decoded archives, media frames and metadata. Check browser links and generated site output. Inspect binaries and symbols for build paths. Confirm private evidence is preserved outside the repository with restricted access.
4. Build from an isolated reviewed revision. Verify source hashes, restore, build and run the unfiltered suite. Inspect the actual packages and manifests again. Exclude local settings, captures, build caches, reports with private details and unreviewed media. Git archive exclusions alone do not protect clones or other packagers.
5. Resolve historical exposures with the owner. Document rotation status, residual copies and any approved remediation. Require explicit approval before publication, history edits or ref updates.

See the [commissioning audit](PRIVACY_AUDIT.md) for outstanding items.

## Packaging boundary

Use a new empty directory populated from the approved commit with `git archive`, never a working directory or a private backup. Verify the revision, inspect the export and check the packaged bytes before signing. Use a fresh output directory outside the source tree. Keep local configuration and secrets on mounted storage at runtime. Never pass them as build arguments. Verify the reviewed default settings and example against the commit. An edited copy at an allowed path is still sensitive.

The root `.dockerignore` permits exact build inputs only. Update it deliberately for new runtime sources. Build with the repository root as context and `docker/Dockerfile`. The final image copies the published API, public license, entrypoint and example configuration. The SDK/runtime and scanner inputs are digest-pinned; NuGet restore uses committed lockfiles for Windows x64, Linux x64 and Linux ARM64. CI builds each container architecture without publishing, exercises runtime behavior, generates CycloneDX SBOMs and scans the application/runtime image and SDK build stage across every vulnerability severity and for secrets. Review those reports and inspect image layers before distribution. Reject unexpected configuration, credentials, evidence, symbols with private paths and stale outputs. Docker/host volume compatibility remains a release check. Physical Raspberry Pi qualification is deferred until after public preview; physical power-loss and infrastructure certification are outside ALS application qualification.


## Container security release gate

1. Require fresh passing hosted AMD64 and ARM64 runs for the candidate. For each runtime and SDK build stage reconcile digest inputs, regression results, CycloneDX inventory, complete Trivy report, scanner logs, status and policy decisions. Apply [SECURITY.md](../SECURITY.md). Hold release for incomplete evidence or any block.
2. Recheck remediation availability against current compatible images and bundled tools. Verify each exception against the explicit maintainer decision on the referenced PR, exact scope and current UTC expiry. Reject self-asserted or stale approvals. Repeat evaluation after any change.
3. Before publication, record every unresolved finding in the release disclosure, including medium and low findings with no applicable fix. Include CVE, severity, package and installed version, image, architecture, published fix, applicability evidence, residual risk and follow-up. Include approval reference and expiry for exceptions. Reconcile counts against all four reports. Missing disclosure blocks release. Keep raw evidence private.

## Maintainer merge checklist

- Require human maintainer review after the latest pushed commit. The sole-maintainer `main` ruleset currently requires no peer approval; record a self-review and confirm the required checks passed for that exact head. Review the complete diff, including generated files and templates.
- Confirm the change follows the project mission, network-policy neutrality and least privilege. Review public API, configuration defaults, migration, privacy, security, license, optional integrations and observatory safety effects.
- Require tests for functional changes. Read full unfiltered results. Treat failed or skipped tests, changed fixture hashes, warnings and unexplained CI differences as unresolved.
- Review dependency changes and Dependabot updates for purpose, vulnerability status, license, platform support and lockfile changes. Merge updates individually after tests and human approval.
- Verify release content, tags, provenance, container contents and privacy gates separately from merge checks. CI must not publish a release artifact from an untrusted pull request.

## Release notes

`CHANGELOG.md` is the only release-notes source. A maintainer reviews the `Unreleased` entries and places approved text in the version-specific section before candidate qualification. Keep historical notes and attribution in the changelog; do not maintain a parallel release-notes file or synthesize release prose from commits. Qualification extracts the matching section from the exact candidate commit and fails for a missing, duplicate or empty section.

First qualify a candidate using a separately supplied release version and exact full commit SHA. The workflow records the normalized version and resolved SHA in `qualification.json`. Do not assign the final public tag until all candidate checks pass and the source commit is frozen. Then run final-tag mode with the existing final tag and the previously qualified SHA; the workflow fails unless the tag resolves to that exact commit. Both modes run the same package and security checks. The three native packages are built, checksummed, manifested and executed; both native Docker architectures run regression and security policy checks without registry login or push. The x64 jobs run locked transitive NuGet advisory checks and fail if findings or unavailable advisory data are reported. It generates local BuildKit OCI SBOM and SLSA provenance attestations, verifies their predicates and source/version/platform annotations, reuses the container security policy and creates a complete package/evidence inventory. The workflow has read-only repository access and no release, tag, registry or production steps. Its Actions artifacts are internal run evidence with seven-day retention, not GitHub release assets. The release workflow remains hard-disabled and must not be enabled by qualification.

The approved initial preview identity is application version `1.0.0-preview.1`, final Git tag `v1.0.0-preview.1`, and Docker image tag `1.0.0-preview.1`. Release qualification accepts three-part semantic versions with an optional prerelease suffix; build metadata (`+...`) is rejected because Docker tag syntax cannot represent it consistently. Do not add Docker `latest`; subsequent previews increment the preview sequence.

## Application version metadata

`src/Directory.Build.props` is the sole application version declaration. It sets the explicitly non-release development default `0.0.0-dev`; qualification supplies normalized `ALS_VERSION` from the separately approved candidate version or the final tag. The .NET SDK writes that value as assembly informational version for each project, and ALS reads it for startup diagnostics, the Prometheus build and update metrics, OpenTelemetry service resources, and Alpaca application/driver metadata. Docker qualification uses the same property and locally tags the image `ambientweather-local-server:<version>` without registry access or `latest`. Local version metadata tests do not replace hosted candidate and final-tag qualification.

Do not rewrite independent contract versions to the application version: OpenAPI and REST `apiVersion` remain `v1`; Alpaca management API versions and each device `interfaceversion` follow their ASCOM contracts; station `version` values identify weather snapshot sequences. Package, SDK, runtime, dependency and Grafana plugin versions are not ALS application versions.

## Repository configuration

The `main` ruleset requires pull requests, five CI checks, an up-to-date branch and resolved conversations. `develop` blocks deletion and force pushes but temporarily permits direct pushes. Full-SHA action pinning, external contributor workflow approval, read-only default tokens, security features and Pages environment approval are configured. See [contributor governance](https://github.com/philosowaffle/ambientweather-local-server/blob/main/CONTRIBUTING.md) for exact settings and required check names. Docker publication jobs remain statically disabled until a separately approved public-release change.
