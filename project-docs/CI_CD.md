# CI/CD architecture and operations

This is the canonical workflow inventory and operational reference for ALS. Normative authority remains in the [requirements register](REQUIREMENTS.md), [security policy](../SECURITY.md), [contributor governance](../CONTRIBUTING.md), and [release procedures](RELEASE_REVIEW.md). Test commands and evidence are maintained in [TESTING.md](TESTING.md). This reference does not change requirements, workflow behavior, settings or qualification status.

## Evidence and authority

The reviewed develop revision is `679ef35409594a4787e81d9face53615fabd77ec`; the available local main tracking ref is `6165c05424339e0e827a8158719b796150f8370a`. These are source inspections, not verification of current live settings. Historical maintainer reports are identified below; current settings, workflow enablement and required check contexts still need authenticated verification. Do not interpret the presence of a workflow or successful local tests as hosted qualification.

## Architecture and controls

Routine push and PR checks validate source, native packages, container execution, privacy, dependency security and documentation. CodeQL uploads security analyses. Release qualification is separately invoked and produces evidence without publication. Pages publication builds and validates its own artifact before a protected deployment job.

ALS-GOV-013 requires every external action reference to use a full commit SHA. Inspect composite actions recursively: a pinned wrapper containing a tagged nested action still violates policy. Pages uses upload-pages-artifact v4.0.0 at `7b1f4a764d45c48632c6b24a0339c27f5614fb0b`, which pins upload-artifact v4.6.2 at `ea165f8d65b6e75b540449e92b4886f43607fa02`. Earlier v3.0.1 called upload-artifact by tag and failed hosted setup. Maintain this review when updating pins; passing a source regression does not independently inspect future upstream metadata.

Default workflow permissions are intended to remain read-only. Retained workflows explicitly grant contents read; only CodeQL analysis adds security-events write, and only Pages deployment adds pages write and id-token write. External contributor workflow approval, secret protection and full-SHA enforcement remain required repository controls. ALS-GOV-028 applies to workflow and regression harness changes.

Root global.json selects the approved .NET 10 SDK feature band. NuGet lockfiles, the Pages Gemfile.lock and the separate Ruby audit tool lockfile supply reproducible application/build dependencies. Action pins do not pin all downloaded tools: CodeQL bundles, SDK/Ruby downloads, advisory databases, Buildx/BuildKit and QEMU images have separate maintenance and provenance considerations. See [dependency maintenance](DEPENDENCY_MAINTENANCE.md); advisory unavailability is not security clearance.

## Retained workflow inventory

### CodeQL

- File: `.github/workflows/codeql.yml`; display name: **CodeQL**.
- Purpose: security analysis of the modernized C# solution, Python tooling and GitHub Actions. This is distinct from functional regression.
- Triggers: pushes and PRs targeting main/develop; Monday 05:37 UTC schedule; manual dispatch. No path/tag trigger. Scheduled execution uses the default branch, so a develop-only file does not establish weekly coverage.
- Job: `Analyze (csharp|python|actions)`. C# installs from global.json, checks SDK identity, restores locked dependencies and serially builds the complete Release solution; Python/Actions use no-build analysis.
- Permissions/dependencies: contents read and security-events write; SHA-pinned checkout, setup-dotnet and CodeQL init/analyze. No publication environment or identity-token permission.
- Outputs: Code Scanning analyses; no explicit downloadable artifact/retention configured. Required status contexts are not currently verified; do not invent a ruleset entry.
- Operation: select this workflow and the intended ref for manual runs once dispatch is available on the default branch. No deployment approval is needed. On failure inspect extraction/build warnings and upload results for every language, including modernized project coverage. Rerun after correction; missing analyses remain incomplete qualification.

### Build and regression

- File: `.github/workflows/pr_check.yml`; display name: **Build and regression**.
- Purpose: routine functional, platform and container security regression.
- Triggers: pushes and PRs targeting main/develop, no path filters; manual dispatch. No automatic tag publication.
- Jobs: Windows/Linux x64 .NET regression and packaged native execution; Linux credential/telemetry probes; native ARM64 self-contained package execution; native AMD64/ARM64 container execution, SBOM generation and runtime/SDK security policy checks. Optional manual `release-qualification` calls the reusable dry run.
- Permissions/dependencies: contents read; SHA-pinned checkout, setup-dotnet, Buildx, build-push and upload-artifact. Build-push is explicitly nonpublishing. Runtime/SDK and Trivy image pins and policy are maintained separately.
- Artifacts: `container-security-amd64` and `container-security-arm64`, seven days, including redacted scans, SBOMs, policy decisions and image identity/history. Native packages are exercised locally on runners; this workflow does not explicitly retain those packages as artifacts.
- Status checks: see the context reconciliation below. Keep existing names stable until the actual ruleset is reviewed.
- Operation: ordinary checks run automatically; manually select develop and leave `release_mode=none` for routine checks. Candidate/tag inputs are described below. No publication approval is needed. Investigate the failed job and exact SHA, retrieve evidence before expiry, distinguish scanner execution failures from policy rejection, and rerun corrected source. Do not suppress findings or treat a skipped job as qualification.

### Repository privacy

- File: `.github/workflows/privacy.yml`; display name: **Repository privacy**.
- Purpose: prevent disclosure through tracked candidate content, with synthetic scanner tests.
- Triggers: all pushes and PRs, without branch/path filters; no manual dispatch.
- Job: **Privacy scan and sentinel tests** checks out candidate data and policy separately. On PRs the scanner comes from the base revision and scans candidate Git blobs without executing candidate code.
- Permissions/dependencies: contents read; SHA-pinned checkout. No explicit artifacts or publication.
- Required context: documented as `Repository privacy / Privacy scan and sentinel tests`; live enforcement needs verification.
- Recovery: inspect reported locations privately, sanitize source or justify narrowly tested synthetic exceptions, and rerun the triggering checks. Do not print sensitive values or rewrite history without approval. External contributor approval controls still apply.

### Nonpublishing release dry run

- File: `.github/workflows/release-dry-run.yml`; display name: **Nonpublishing release dry run**.
- Purpose: qualify exact candidate and final-tag identities and all five distributions under ALS-GOV-002.
- Triggers: manual dispatch and workflow_call; no automatic push/PR/tag trigger or path filter. Until default-branch dispatch support is confirmed, use the existing pr_check caller on develop.
- Jobs: prepare validates inputs, resolved commit, version, changelog and privacy; native-distribution packages and executes Windows x64/Linux x64/Linux ARM64; docker-distribution tests/scans both native architectures and generates/verifies SBOM/provenance; verify-bundle requires the complete artifact set. x64 jobs run locked regression and current NuGet advisory checks.
- Permissions/dependencies: contents read; SHA-pinned checkout, setup-dotnet, Buildx, upload-artifact and download-artifact. Uses existing distribution harnesses and container policy; no registry login, tag creation or publication.
- Artifacts: release-dry-run-inputs and version/platform-specific native/Docker evidence bundles, seven days. They include qualification.json, extracted changelog notes, packages, checksums/manifests, image evidence and attestations. These are internal Actions evidence, not public release assets. The final verifier consumes these artifacts.
- Status/approval: no documented routine required context. Manual initiation does not authorize publication. Candidate and final-tag runs require maintainer review of results.
- Recovery: retain failed input identity and artifacts, investigate the failed package/security check, fix source and requalify the new SHA. Never redirect the final tag silently or use an offline restore as advisory qualification.

### Ruby dependency security

- File: `.github/workflows/ruby-security.yml`; display name: **Ruby dependency security**.
- Purpose: recurring current-advisory review of the complete locked Pages gem graph.
- Triggers: main/develop pushes and PRs changing user-documentation/Gemfile, user-documentation/Gemfile.lock, tools/ruby-audit/** or this workflow; Monday 07:23 UTC; manual dispatch. Schedule depends on default-branch presence.
- Job: **Locked Pages dependencies** installs separately locked audit tooling and updates RubySec before scanning the Pages lockfile.
- Permissions/dependencies: contents read; SHA-pinned checkout/setup-ruby; RubySec is intentionally current advisory data. No artifact, publication or deployment approval. No verified required context is recorded.
- Operation/recovery: manually run the intended ref when available; inspect frozen install failures separately from advisory findings or database unavailability. Fix compatible dependencies through reviewed changes; do not bypass frozen mode or suppress advisory failures. See dependency maintenance for tool-lock servicing.

### User documentation validation

- File: `.github/workflows/user-docs-validation.yml`; display name: **User documentation validation**.
- Purpose: inspectable nonpublishing user-site build for PRs and development.
- Triggers: develop pushes, PRs targeting main/develop, manual dispatch; no path filters.
- Job: **Build and validate user documentation website** builds from user-documentation with locked dependencies and checks navigation, links, anchors, assets, README targets and exclusion of engineering records/fixtures. The validator discovers authored sources through shared dependency/cache/build exclusions; generated output remains fully inspected and dependency leakage is rejected. The generated-site validator also checks expected Markdown table rendering, repository references, exact edit links, native header/search controls and appearance assets. Both documentation workflows run dependency-free appearance behavior tests.
- Permissions/dependencies: contents read; SHA-pinned checkout, setup-ruby and upload-artifact. Base path derives from repository name without Pages API access.
- Artifact: user-documentation-site-<run_id>-<attempt>, 14 days, uploaded even after failure where output exists. Failed output is diagnostic material, not accepted documentation.
- Status/approval: no verified required context; maintainer accepts rendered documentation. This workflow has no deployment step. Manually select the intended ref when dispatch is available. On failure download the artifact, reproduce the locked build and investigate validation locations; correct source or validator regressions and rerun without relaxing exclusions.

### Deploy documentation to GitHub Pages

- File: `.github/workflows/jekyll-gh-pages.yml`; display name: **Deploy documentation to GitHub Pages**.
- Purpose: publish validated user documentation, including the approved temporary develop review preview.
- Triggers: main pushes changing user-documentation/** or this workflow; manual dispatch. Develop deployment requires workflow_dispatch. No automatic develop push deployment.
- Jobs: build checks privacy, validator and workflow regressions, builds locked Jekyll and validates the generated site; deploy depends on successful build and protected environment approval.
- Permissions/dependencies: build contents read; deploy pages write/id-token write. SHA-pinned checkout, configure-pages, setup-ruby, upload-pages-artifact and deploy-pages, including the pinned composite dependency described above.
- Artifact: github-pages in Pages format; upstream upload default retention is one day. Only generated _site is packaged. This workflow deploys the public website and no software artifact.
- Status/approval: deploy uses github-pages environment. Required maintainer reviewer approval and disabled administrator bypass remain intended controls. Preserve sole-maintainer self-review; Prevent self-review must remain disabled. This is separate from branch ruleset peer approvals.
- Operation: after changes reach GitHub, Actions → this workflow → Run workflow → select develop → Run workflow; inspect build results, then approve the pending environment deployment. Develop adds _config.preview.yml to select develop edit links. The Introduction landing page carries a concise development/unreleased-preview status; no global banner or header override is used. Main uses the normal site config and can run automatically on matching pushes or manually.
- Recovery: identify setup, build/validation or deployment failure; repair and rerun the approved ref. A successful develop deployment replaces the same Pages URL, not a separate staging site. A reviewed main run restores main content. Do not bypass validation or approval to recover.

## Managed automation and sidebar entries

Automatic Dependency Submission is GitHub-managed dependency-graph automation, not a checked-in workflow here. Historical documentation reports hosted success; verify current enablement, manifests and recent results in Code security/dependency graph settings. It supplies inventory, not dependency security clearance.

Dependabot Updates is configured in `.github/dependabot.yml`: weekly NuGet (/src, five PR limit), Docker (/docker, three), Bundler (/user-documentation, three), and Actions (/, five). Security updates and alerts also depend on GitHub settings. Updates propose reviewed PRs; they do not authorize merges/publication. The separate Ruby audit tool lockfile needs explicit maintenance because no additional Bundler entry covers tools/ruby-audit. Review generated dependency-update workflows, permissions and logs in GitHub before claiming their live controls verified.

Advanced CodeQL is the retained repository workflow. The maintainer previously reported disabling default setup because it scanned legacy main. Confirm that setting and successful advanced analyses under Security → Code scanning; do not remove an entry merely because its display name resembles another. Historical Actions entries can remain after rename/removal. GitHub-managed default setup and dependency submission can appear without corresponding repository files.

## Branch protection and actual check contexts

CONTRIBUTING.md historically records main PRs, up-to-date branches, resolved conversations and zero required peer approvals for sole-maintainer operation. Develop blocks force pushes/deletion and temporarily permits direct pushes. These are reported settings, not freshly inspected live settings.

The documented required contexts are:

- Build and regression / .NET regression (ubuntu-latest)
- Build and regression / .NET regression (windows-latest)
- Build and regression / Linux ARM64 self-contained publish
- Build and regression / Docker multi-architecture build
- Repository privacy / Privacy scan and sentinel tests

Current develop defines Container regression and security (amd64) and Container regression and security (arm64) instead of the single documented Docker job, and adds credential probes. The exact hosted check contexts and app provenance must be captured from a current successful PR before proposing a ruleset correction. Neither the obsolete Docker name nor an assumed workflow/job display concatenation establishes enforcement. Do not mark this reconciliation complete or rename jobs silently.

Pages intended settings: Settings → Pages uses GitHub Actions; github-pages environment allows main/develop branches, disallows tags, requires maintainer approval, allows self-review and disables administrator bypass. Older CONTRIBUTING.md still describes main-only Pages restriction; reconcile it through a separately reviewed documentation/settings update. No live setting is changed by this reference.

## Release identity, qualification and authorization

Follow RELEASE_REVIEW.md and TESTING.md for authoritative procedures. Candidate mode requires a full SHA plus approved version; final-tag mode requires an existing tag resolving to the previously qualified SHA. Missing, ambiguous or inconsistent inputs fail. qualification.json records normalized version and resolved commit. A claimed passing candidate must have actual hosted evidence; supplying a SHA does not independently prove a previous successful run.

For the existing develop caller, use GitHub CLI from authenticated maintainer access:

```sh
gh workflow run pr_check.yml --ref develop -f release_mode=candidate -f release_version=1.0.0-preview.1 -f release_candidate_sha=FULL_40_CHARACTER_SHA
```

After passing candidate review, source freeze and separately authorized final tag creation, run:

```sh
gh workflow run pr_check.yml --ref v1.0.0-preview.1 -f release_mode=tag -f release_tag=v1.0.0-preview.1 -f release_qualified_sha=FULL_40_CHARACTER_QUALIFIED_SHA
```

These commands do not create a tag. Hosted dispatch behavior remains to be confirmed because local main has an older caller input definition. GitHub requires default-branch dispatch registration; local release-dry-run is absent from that main snapshot. See TESTING.md for evidence review and gate limitations.

The approved preview is 1.0.0-preview.1, tag v1.0.0-preview.1, GitHub prerelease and Docker tag 1.0.0-preview.1. No Docker latest tag is authorized before stable release. No retained workflow publishes software. Publication requires explicit maintainer authorization and separately reviewed publication tooling that enforces exact qualified source/version, final-tag verification, current security gates and approved assets. A passing qualification run alone grants no publication authorization.

## Approved retirements and remaining exposure

Publish Docker Latest (.github/workflows/docker_latest.yml) is approved for retirement: latest conflicts with preview policy and its main-push publication is obsolete. Legacy Release (.github/workflows/release.yml) is also approved for retirement: it lacks qualification binding, prerelease handling and the approved artifact flow. Both develop jobs remain statically disabled; approval of retirement does not mean removal has occurred.

The available main snapshot still has unguarded publisher definitions with floating action tags. Docker Latest can react to main pushes; Release is manual; the old PR Check includes registry login and PR image publishing. Full-SHA enforcement may block setup but is not a replacement for retiring publishing paths. Do not relax action policy to make old workflows executable. Remove obsolete credentials only after checking other authorized uses.

## Outstanding reconciliation

All items below remain open:

- Disable and remove obsolete publishing workflows through a separately authorized change, including main definitions.
- Reconcile older main PR/Pages workflows without restoring software publication; retain reviewed controls and intended default-branch dispatch registration.
- Verify actual required check contexts and ruleset enforcement, then reconcile CONTRIBUTING.md references.
- Verify CodeQL default setup remains disabled and modernized advanced analyses succeed.
- Review mutable QEMU/Buildx/BuildKit inputs and downloaded tool provenance; action SHA pins alone do not fix them.
- Confirm hosted candidate qualification dispatch inputs/ref behavior and preserve exact candidate/final-tag evidence.

Avoid redundant runs only after establishing equivalent coverage. Routine regression and exact-version qualification intentionally overlap. PR site inspection and pre-deployment site validation serve separate purposes. Removing branch/path coverage or changing required job names requires review under ALS-GOV-028. This reference closes no release, security, endurance or documentation acceptance gate.
