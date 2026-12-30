# Public release privacy review

Use [the contributor checks](https://github.com/philosowaffle/ambientweather-local-server/blob/main/CONTRIBUTING.md). Record revision, scope, exceptions, reviewer and decision in a redacted review record. Hold publication while any finding lacks disposition.

1. Verify the exact branch, index, commit and remote refs. Inspect all local refs, reflogs, tags, messages, paths, historical blobs and available unreachable objects in a private workspace. Audit remote-only branches, forks, releases, CI artifacts, logs and published documentation separately. Preserve public attribution and Git authorship.
2. Inventory tracked, staged, untracked and ignored files, including dependency outputs and generated debug data. Look for identities, addresses, site topology, connection details, location clues, secrets and sensitive captures. Compare known credentials locally in memory only, with no shell interpolation, tracing, matched lines or exported secrets. Never supply deployment secrets to CI.
3. Review example settings, scripts, dashboard JSON, fixture headers and payloads, decoded archives, media frames and metadata. Check browser links and generated site output. Inspect binaries and symbols for build paths. Confirm private evidence is preserved outside the repository with restricted access.
4. Build from an isolated reviewed revision. Verify source hashes, restore, build and run the unfiltered suite. Inspect the actual packages and manifests again. Exclude local settings, captures, build caches, reports with private details and unreviewed media. Git archive exclusions alone do not protect clones or other packagers.
5. Resolve historical exposures with the owner. Document rotation status, residual copies and any approved remediation. Require explicit approval before publication, history edits or ref updates.

See the [commissioning audit](PRIVACY_AUDIT.md) for outstanding items.

## Packaging boundary

Use a new empty directory populated from the approved commit with `git archive`, never a working directory or a private backup. Verify the revision, inspect the export and check the packaged bytes before signing. Use a fresh output directory outside the source tree. Keep local configuration and secrets on mounted storage at runtime. Never pass them as build arguments. Verify the reviewed default settings and example against the commit. An edited copy at an allowed path is still sensitive.

The root `.dockerignore` permits exact build inputs only. Update it deliberately for new runtime sources. Build with the repository root as context and `docker/Dockerfile`. The final image copies the published API, public license, entrypoint and example configuration. The SDK/runtime and scanner inputs are digest-pinned; NuGet restore uses committed lockfiles for Windows x64, Linux x64 and Linux ARM64. CI builds each container architecture without publishing, exercises runtime behavior, generates CycloneDX SBOMs and scans the application/runtime image and SDK base across every vulnerability severity and for secrets. Review those reports and inspect image layers before distribution. Reject unexpected configuration, credentials, evidence, symbols with private paths and stale outputs. Docker/host volume and native hardware qualification remain separate release gates.


## Maintainer merge checklist

- Require human maintainer review after the latest pushed commit. The sole-maintainer `main` ruleset currently requires no peer approval; record a self-review and confirm the required checks passed for that exact head. Review the complete diff, including generated files and templates.
- Confirm the change follows the project mission, network-policy neutrality and least privilege. Review public API, configuration defaults, migration, privacy, security, license, optional integrations and observatory safety effects.
- Require tests for functional changes. Read full unfiltered results. Treat failed or skipped tests, changed fixture hashes, warnings and unexplained CI differences as unresolved.
- Review dependency changes and Dependabot updates for purpose, vulnerability status, license, platform support and lockfile changes. Merge updates individually after tests and human approval.
- Verify release content, tags, provenance, container contents and privacy gates separately from merge checks. CI must not publish a release artifact from an untrusted pull request.

## Repository configuration

The `main` ruleset requires pull requests, five CI checks, an up-to-date branch and resolved conversations. `develop` blocks deletion and force pushes but temporarily permits direct pushes. Full-SHA action pinning, external contributor workflow approval, read-only default tokens, security features and Pages environment approval are configured. See [contributor governance](https://github.com/philosowaffle/ambientweather-local-server/blob/main/CONTRIBUTING.md) for exact settings and required check names. Docker publication jobs remain statically disabled until a separately approved public-release change.
