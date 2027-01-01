# Development checks

Use the SDK selected by root `global.json` and Python 3.10 or newer. Confirm `dotnet --version` resolves to the approved .NET 10.0.4xx feature band before restoring. From a clean checkout, restore, build and run the entire NUnit solution without filters:

```sh
dotnet restore src/AmbientWeatherLocalServer.sln --locked-mode -m:1
dotnet list src/AmbientWeatherLocalServer.sln package --vulnerable --include-transitive --no-restore
dotnet build src/AmbientWeatherLocalServer.sln --no-restore --configuration Release -m:1
dotnet test src/AmbientWeatherLocalServer.sln --no-build --no-restore --configuration Release -m:1
python3 -B tools/test_privacy_check.py
python3 -B tools/privacy_check.py
```

The solution includes all four projects. Check all documentation settings: both disabled (UI and document return 404), document enabled/UI disabled (document 200, UI 404), both enabled (document and UI 200), and invalid UI enabled/document disabled (sanitized startup failure). Confirm the upload remains documented and optional REST operations appear only when REST is enabled. Verify GET and preflight requests carry no unintended CORS headers on ingestion, metrics, REST, Alpaca and documentation. CORS is not authentication. Enabled services still require administrator-managed trusted-network deployment.

In the WSL development environment, keep .NET commands single-node with `-m:1`. Parallel MSBuild project traversal fails under the restricted local process/socket environment; `-m:1` restores and builds without changing the SDK installation. NuGet `NU1900` means package vulnerability data was unavailable, so dependency advisory verification is incomplete even when locked restore succeeds.

## CI coverage

`.github/workflows/pr_check.yml` runs on pull requests and pushes to `main` and `develop`; it has no path filters. `workflow_dispatch` runs the same workflow. There is no separate Docker-regression workflow: the hosted container checks are jobs in this workflow, and `tools/docker-regression/run.sh` is also available for local use.

| Coverage | Hosted execution | Boundary |
|---|---|---|
| Full solution restore, Release build and unfiltered NUnit suite | Windows x64 and Linux x64 | No native Linux ARM64 full-suite job |
| Self-contained distribution build, package and execution | Windows x64, Linux x64 and Linux ARM64 native runner jobs in `.github/workflows/pr_check.yml` | Maintainer-confirmed hosted execution passed for all three targets after revision `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`. Native ARM64 evidence is application compatibility in that runner environment, not physical Raspberry Pi qualification. |
| Container build, runtime regression, SBOM, vulnerability and secret scanning | Native AMD64 and ARM64 runners; `push: false` | Maintainer-confirmed hosted distribution execution passed for both architectures after revision `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`. Runtime checks include startup, synthetic ingestion, REST snapshot, persistent safety state, graceful shutdown, image platform and metrics version. This does not publish an image or replace exact release-candidate image review. |
| Candidate-SHA and final-tag release qualification | Manual `.github/workflows/pr_check.yml` call to `.github/workflows/release-dry-run.yml` | Candidate run uses approved version and exact full SHA; final-tag run repeats all checks and requires the tag to resolve to that SHA. The workflow has no release, tag, registry or production write capability. Hosted execution is required for the target platforms. |
| Credential and telemetry exposure probes | Isolated Linux x64 loopback namespace | Uses synthetic credentials and no repository secrets |
| Repository privacy scan and scanner sentinel tests | Separate `.github/workflows/privacy.yml` on pushes and pull requests | Scans candidate Git data with policy code checked out from the base revision on pull requests |
| CodeQL C#, Python and GitHub Actions analysis | `.github/workflows/codeql.yml` on pushes/PRs to `main` and `develop`, weekly and manual | C# uses locked .NET 10 serial Release solution build; first hosted run and source coverage review are required |

Locked NuGet restore reports package advisories but does not currently fail on every warning; see [dependency maintenance](DEPENDENCY_MAINTENANCE.md). Trivy scans both container images and the SDK build stage across all severities and for secrets; scan execution and policy failures block those jobs. The `ruby-security.yml` workflow uses locked `bundler-audit` tooling, refreshes RubySec advisory data, and scans `user-documentation/Gemfile.lock` weekly and on relevant changes. Vulnerabilities, insecure sources, and unavailable advisory data fail the check. Dependabot proposes supported dependency updates for maintainer review; modernized-code CodeQL coverage remains a separate open release check.

Hosted records already accepted include the first Windows/Linux and ARM64 publish qualification in PR Check #15, AMD64/ARM64 container regression and security qualification in PR Checks #18/#19, and credential/telemetry probe qualification in PR Check #23. The detailed disposition is in [`project-docs/INDEPENDENT_AUDIT_REMEDIATION.md`](INDEPENDENT_AUDIT_REMEDIATION.md). Do not repeat those historical artifact reviews.

Phase 9.3 host integration coverage is part of the unfiltered NUnit suite. `ApplicationHostIntegrationTests` builds and starts the actual API host with test-only DI overrides and synthetic release, cloud and Influx transports; no test transport can be selected through production configuration. Its loopback cases cover delayed release failure around local uploads, cloud outage/recovery at a nondefault interval, completed pipeline handling, fail-closed safety status, Influx retry/delivery, and graceful host shutdown with active cloud and release requests. Existing configuration tests cover precedence and disabled/inactive services; existing Influx and safety tests retain queue-bound, saturation and safety-transition coverage.

Incoming-request cancellation is checked after observation preparation and immediately before publication. Cancellation before that boundary leaves weather state and safety fault generation unchanged. After publication, safety handoff and each bounded output invocation complete independently of client disconnection. `WeatherIntegrationTests` and the safety partial fixture in `src/UnitTests/SafetyContinuityTests.cs` cover both sides of the boundary; Alpaca form-read and pre-dispatch cancellation coverage remains in `AlpacaTests`. REST reads remain side-effect-free.

The cancellation and directly affected fixture run passed 161/161. A clean isolated Release build from the exact qualification snapshot passed, followed by the complete unfiltered NUnit suite: 394 passed, 0 failed, 0 skipped. Restore used an empty local package source and cached packages, so no external package or service endpoint was contacted; test transports were synthetic and host sockets loopback-only. This offline restore produced no warnings. It did not retrieve vulnerability advisory data and does not establish dependency security clearance. The broader local WSL restore may report NU1900 when NuGet advisory retrieval is unavailable.

The approved lightweight REST snapshot was locally qualified from a clean `git archive` workspace with the tracked working-tree patch applied. A normalized manifest of all 210 tracked paths matched the source tree before regression execution. Locked restore succeeded using an empty local package source and cached packages. The serial Release solution build completed with 0 warnings and 0 errors; the complete unfiltered NUnit suite passed 396/396 (0 failed, 0 skipped). Direct REST and Alpaca weather fixtures passed 20/20. The snapshot tests cover both 155-slot source catalogs, descriptive mappings, optional channels, zero, normalized precision, omission, source isolation, mixed-age/stale values and continued health diagnostics. Test host communication was localhost-only.

For this qualification, the privacy detector tests passed 5/5 and the current-tree privacy scan checked 211 entries with 0 findings. The requirements consistency review preserved the exact 198 requirement identifier sequence and confirmed the REST contract rows are unique. A static Docker context allowlist check found all 69 tracked build inputs present and included; Docker Engine/buildx was unavailable, so no Docker build-context archive was generated. NuGet vulnerability advisory retrieval failed because `api.nuget.org` was unreachable. The locked offline restore and successful build do not establish dependency security clearance; that review remains open.

The maintainer reports hosted Phase 9.3 qualification passed through PR Check #33 after the Docker context allowlist was corrected to include `src/Api/ApplicationHost.cs`. PR Check #32 artifacts recorded both .NET regression jobs passing 390/390 and both container jobs failing because the application host source was missing from the context. The PR Check #33 artifact bundle is not present in the local archive; see the accepted record in [`project-docs/INDEPENDENT_AUDIT_REMEDIATION.md`](INDEPENDENT_AUDIT_REMEDIATION.md).

The five hosted distribution targets have execution evidence; physical Raspberry Pi 4/5 qualification and lightning detector field qualification are deferred until after public preview. External safety-client reconnection and unattended commissioning are also deferred and block unattended use. Physical power-loss testing and certification of storage hardware, power supplies and virtualization infrastructure are outside ALS application qualification. Application safety-state durability and fail-unsafe requirements remain in force. The seven-day production endurance acceptance requirement is unchanged. Browser-based Pages checks and a hosted Pages run, first successful hosted Ruby advisory scan, CodeQL coverage verification, and actual enforcement of the updated `main` ruleset remain distinct release checks. The January 6, 2027 reassessment of both temporary container security dispositions is required before their January 7 expiration; this documentation change does not extend or alter either disposition.

## Advanced CodeQL workflow validation

`.github/workflows/codeql.yml` uses separate matrix entries and analysis categories for C#, Python and GitHub Actions. Its C# entry restores and Release-builds the complete `src/AmbientWeatherLocalServer.sln` in manual CodeQL build mode. The workflow has full-SHA action pins, read-only repository access plus `security-events: write`, a 45-minute job timeout, and no publication or deployment permissions. Workflow YAML, matrix/build settings, action pins, permission scope and absence of deployment capabilities were checked locally. These checks do not substitute for hosted execution: review successful uploaded results for all three languages and the complete modernized C# project set before marking CodeQL coverage qualified.

## Safety timing and backlog qualification

On 2026-12-31, the exact tracked implementation was copied from the HEAD archive plus the modified tracked files into a fresh `/tmp` workspace. Locked restore completed serially from the available package cache with NuGet auditing disabled because advisory retrieval was unavailable; this is not dependency security qualification. The serial Release solution build completed with **0 warnings and 0 errors**. The complete unfiltered Release NUnit suite passed **405/405**, with **0 failures and 0 skips**. VSTest used authorized loopback access for its local test host and synthetic integration fixtures.

The maintainer-approved `ALS-SAF-024`, `ALS-SAF-026`, `ALS-SAF-027` and `ALS-SAF-029` software decisions are implemented or verified in the current source. `Reservation` alternates two checksummed fixed 4 KiB slots and verifies inactive-slot write/flush/readback plus adjacent generations. The single `SafetyWorker` serializes evaluator and persistence; its `EvaluationResult.Holds` is the consolidated union of unresolved rule holds, permission is revoked during required I/O, and pending station versions veto until evaluated and persisted. Regression coverage includes runtime slot fault injection, simultaneous durable holds, and a new hazard racing a blocked clearance write.

Evaluator progress now records successful completion separately from evaluation start. Completion is accepted only after persistence and final head/fault checks; a reader or worker that reaches the five-second limit latches the fault, and a late completion cannot publish through it. `SafetyContinuityTests` cover 4.999, 5.000 and 5.001 second boundaries, blocked evaluation, delayed wake, late completion and ordered pending observations. Delivery-age enforcement remains five seconds. `Policy` rejects non-five-second progress or delivery values. No independent heartbeat task or reader catch-up wait was added.

The defined backlog-drain test withheld evaluation for 256 synthetic commits, retained the ring's final 64 references after three overruns, and timed the 64 ordered worker steps through publication of the latest head, including persistence. The final-source Linux x64 Release measurement was **11.3 ms** against the **5,000 ms** qualification target; the first step including durable write/flush/readback measured **10.11 ms**. This passes for the defined synthetic workload on this host only; it is not a runtime deadline, ARM64/Pi result, storage-stack qualification or production-capacity claim.

Per `ALS-GOV-028`, `.github/workflows/pr_check.yml` was reviewed: it runs the full unfiltered solution suite on Windows and Linux without path filters, so the safety fixtures are included. `tools/docker-regression/run.sh` tests the packaged app with optional SafetyMonitor disabled and does not exercise or configure it; the safety-only evaluator change does not alter its packaging or container behavior. No hosted workflow or container harness edit was necessary. Local testhost sockets require loopback permission in this environment.

## Distribution, startup and version compatibility

The exact current develop candidate `de73bb3fc719f5343a8b5baf47ea4409128bfa06` was cross-published into self-contained Windows x64, Linux x64 and Linux ARM64 packages from a clean archive. Archive contents, platform headers, app version metadata and SHA-256 digests were verified. The Linux x64 artifact started locally and passed synthetic ingestion, REST status/current snapshot, build-info version and clean-stop checks. The existing version, configuration and safety persistence fixtures passed 145/145. See [`project-docs/PHASE9_DISTRIBUTION_QUALIFICATION.md`](PHASE9_DISTRIBUTION_QUALIFICATION.md) for the target matrix and checksums.

The new native distribution harness passed locally on Linux x64 against application source revision `6bf11201e3c0dd92b2f39b6418a64f126bb8139a`: self-contained publish, archive checksum/content/ELF checks, extracted app startup, synthetic ingestion, REST status/snapshot, metrics version and graceful SIGTERM. The latest temporary 386-file package checksum was `719f7ccf6b64ea8211782847791dc69bcedb8d4339482b1bc41f120fc49c41b4`. Locked restore emitted NU1900 because NuGet advisory retrieval was unavailable; this does not establish dependency security clearance. Native Windows execution was unavailable locally because the WSL2-to-Windows interop call failed before PowerShell started. The maintainer subsequently confirmed hosted native execution for Windows x64, Linux x64, Linux ARM64, Docker AMD64 and Docker ARM64 after revision `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`; this is recorded in the qualification matrix. No hosted run IDs or artifact hashes are available in this checkout, so none are invented here. Development checksums do not establish published release artifact provenance.

Post-change repository checks on the same tracked tree passed: privacy sentinel tests **5/5**, current-tree privacy scan **215 entries / 0 findings**, 199 unique requirement IDs preserved in order, Docker context allowlist static check for every listed input and changed production source, and `git diff --check`. Docker Engine/buildx was unavailable, so a context archive or container build was not performed.

## Nonpublishing candidate and final-tag release qualification

`.github/workflows/release-dry-run.yml` supports candidate mode and final-tag mode with identical qualification jobs. Candidate mode requires a separately supplied semantic release version and exact full commit SHA. Final-tag mode requires an existing tag plus the exact full SHA recorded by the passing candidate run. Candidate input, checked-out commit, normalized version, changelog heading and all artifacts must agree; final-tag mode additionally fails unless the tag resolves to the qualified SHA. Missing or mixed-mode inputs, missing/duplicate/empty notes, package identity mismatches, missing files or failed security policy stop the run. It builds and executes self-contained Windows x64, Linux x64 and Linux ARM64 packages; package names, SHA-256 sidecars and per-file manifests carry the normalized version and exact source revision. Windows/Linux x64 jobs run locked transitive NuGet advisory checks and fail on findings or unavailable data. Native AMD64/ARM64 Docker jobs run the existing container regression and policy against exact-version images, generate CycloneDX SBOMs and BuildKit OCI provenance, and verify SBOM/provenance predicates plus OCI version/revision/platform annotations. The final job verifies the complete five-target evidence bundle and qualification identity.

Candidate qualification runs through the existing manual `pr_check.yml` workflow on `develop`. Its reusable-workflow call avoids merging the release workflow into `main` solely to enable `workflow_dispatch`. Supply the approved version and full SHA of the candidate commit, which must contain the release tooling and versioned changelog section:

```sh
gh workflow run pr_check.yml --ref develop \
  --field release_mode=candidate \
  --field release_version=1.0.0-preview.1 \
  --field release_candidate_sha=<full-40-character-commit-sha>
```

After all candidate jobs pass, preserve the SHA recorded in `qualification.json` and freeze that source commit. The maintainer then assigns the approved final tag to that exact commit. Run the final-tag verification with:

```sh
gh workflow run pr_check.yml --ref v1.0.0-preview.1 \
  --field release_mode=tag \
  --field release_tag=v1.0.0-preview.1 \
  --field release_qualified_sha=<same-full-sha>
```

Using the tag as the caller ref makes the final run use the workflow and harness files from the exact qualified commit. The final-tag run repeats all checks and rejects a tag that resolves to another commit. If source changes, rerun candidate qualification on the new SHA before assigning the tag. No temporary qualification tag is needed.

The workflow does not create or push tags, upload a GitHub release, log in to a registry, push an image, or change production. Its short-lived Actions artifacts are run evidence, not release assets. Native Windows/Linux/ARM execution, Docker builds, current advisory data and hosted artifact aggregation cannot be established by local WSL; inspect the full passing hosted run and its seven-day workflow artifacts. This process does not clear historical/hosted privacy, CodeQL, exact public release provenance, dependency review, temporary container exceptions, branch protection or the unchanged seven-day endurance gate.

Local tooling validation on 2026-12-31 passed before the candidate-SHA extension: distribution harness tests **11 total (9 passed, 2 platform-specific skipped)**, release dry-run tests **7/7**, release-note extraction tests **3/3**, and NuGet advisory-gate tests **4/4**. A Linux x64 package built from the then-current untagged working tree using simulated version `1.2.0` passed extracted-package execution, synthetic ingestion, REST/metrics checks and graceful shutdown; the retained archive, checksum and per-file manifest verified. Locked restore emitted **NU1900** because NuGet advisory data was unreachable, and the live `tools/verify_nuget_advisories.py` attempt correctly failed closed. This simulated local package is not release qualification or dependency-security clearance. Candidate and final-tag hosted executions remain pending.

Candidate-SHA qualification tooling validation on 2026-12-31 passed: release input, bundle and tag-to-candidate tests **8/8**; release-note extraction tests **3/3**; distribution harness tests **11 total (9 passed, 2 platform-specific skipped)**; privacy sentinel tests **5/5**; current-tree privacy scan **224 entries / 0 findings**. Workflow YAML parsed locally, all 10 and 9 action references in the affected workflows use full SHAs, applicable Bash blocks passed `bash -n`, read-only workflow permissions and no-publication checks passed, and all **199** requirement IDs remained unique and in their original order. `actionlint` and hosted candidate/final-tag execution were unavailable; this is local validation, not target distribution or dependency-advisory qualification.

## Phase 9.4 dependency security review — 2026-12-31

- `dotnet list src/AmbientWeatherLocalServer.sln package --vulnerable --include-transitive --no-restore` completed with current NuGet.org advisory data and reported no vulnerable packages across Api, Common, Core and UnitTests, including transitives. The result does not cover SDK-bundled tooling, OS packages or Ruby.
- The pinned .NET SDK 10.0.405 and runtime 10.0.16 were checked against Microsoft's current .NET 10 servicing release. The separate temporary SDK-tool exception and runtime libc6 unavailability assessment remain outstanding and unchanged.
- Checked-in GitHub Actions references use full commit SHAs. No matching public advisory was found for the reviewed pins in the sources checked. The setup-dotnet major upgrade is deferred until after public preview.
- The complete `user-documentation/Gemfile.lock` resolved graph (42 locked gem names) was compared with all 1,646 advisories in RubySec `ruby-advisory-db` revision `1924c2ce9715ec48934cc1965e8feaeabbef0f75`; the scan found zero vulnerable versions and zero unparsed constraints. Ruby dependency workflow run #1 failed with exit code 16 after fetching `bundler-audit` 0.9.3 and `thor` 1.5.0: the audit Gemfile directly required Bundler 4.1.4, but Bundler 4 omitted itself from the resolved gem specs. The direct self-dependency was removed; Bundler remains exactly pinned by `BUNDLED WITH 4.1.4`. The generated lock retains the same audit gem versions and adds SHA-256 checksums. Using official Ruby 3.4.13 and Bundler 4.1.4, frozen deployment-mode installation and `bundle check` passed. A local `bundler-audit` run refreshed RubySec data to revision `1924c2ce9715ec48934cc1965e8feaeabbef0f75` and reported no vulnerabilities. The successful hosted rerun remains pending.
- Workflow YAML parsing and full-SHA checks passed for `.github/workflows/ruby-security.yml`. The requirements review found 199 unique requirement identifiers, with `ALS-GOV-028` preserved. `python3 -B tools/test_privacy_check.py` passed 5/5; `python3 -I -B tools/privacy_check.py` checked 214 entries with 0 findings; `git diff --check` passed.
- Authenticated GitHub access was unavailable. CodeQL setup and recent analysis results therefore remain unverified; the exact maintainer inspection is documented in `project-docs/DEPENDENCY_MAINTENANCE.md`.

This is dependency/workflow and privacy validation; no application or container behavior changed. Per `ALS-GOV-028`, workflow security review was included in this same change. The first hosted Ruby scan, CodeQL coverage evidence, and the January 6 reassessment of both container dispositions remain release gates.

Build the documentation locally with the committed Ruby dependency lockfile; no Jekyll container is needed:

```sh
cd docs
bundle install
JEKYLL_ENV=production bundle exec jekyll build --destination ../_site
```

`bundle install` resolves the exact dependency graph from `user-documentation/Gemfile.lock`. The Pages workflow uses the same lockfile.

Formal regression evidence must use a clean isolated checkout of the exact intended commit. Verify the source manifest before and after tests. Do not filter failures or call a partial run the full suite. See [AGENTS.md](https://github.com/philosowaffle/ambientweather-local-server/blob/main/AGENTS.md) for the project regression standard.

The staged privacy scan checks the complete Git index, including partially staged versions:

```sh
python3 -B tools/privacy_check.py --staged
```

## User documentation website validation

The nonpublishing `.github/workflows/user-docs-validation.yml` workflow runs on pushes to `develop`, pull requests targeting `main` or `develop`, and manual dispatch. It builds Jekyll from `user-documentation/` with the committed `Gemfile.lock`, deriving the project-site base path as `/<repository-name>` without querying the GitHub Pages API. It then runs `tools/validate_user_site.py`. The validator checks generated navigation, local HTML links and anchors, CSS and HTML asset references, root README links, and confirms that project engineering records are absent by both output path and source title/H1 identity. It rejects fixtures by path/name and hashes of the tracked runtime fixtures, including renamed copies. Its deterministic controls are in `tools/test_validate_user_site.py`. The generated site is retained as a downloadable artifact for 14 days. This workflow has read-only contents permission and no deployment or publication step. GitHub Pages publication is push-triggered from main and manual-only from develop under `.github/workflows/jekyll-gh-pages.yml`. The workflow and harness changes follow `ALS-GOV-028`.

For a local build from the repository root:

```sh
python3 -B tools/test_validate_user_site.py
cd user-documentation
JEKYLL_ENV=production bundle exec jekyll build --baseurl "" --destination ../_site
cd ..
python3 -I -B tools/validate_user_site.py --site _site --baseurl "" --readme README.md --repository-root .
```

The site artifact is only an inspection copy. A passing validation run does not deploy or publish it.

### Temporary develop documentation preview deployment

`.github/workflows/jekyll-gh-pages.yml` retains automatic publication for matching pushes to `main`. It does not run for `develop` pushes. A manual dispatch with the Actions branch selector set to `develop` builds `user-documentation/` with its locked Ruby dependencies plus `_config.preview.yml`, which selects develop edit links; the concise development status appears only on the Introduction landing page. Before it uploads the Pages artifact, the workflow runs the privacy detector tests and current-tree privacy scan, the user-site validator tests, the Pages workflow pin and gate regression tests, and `tools/validate_user_site.py`. That generated-site validator checks navigation, links, anchors, referenced assets, root README links, and exclusion of `project-docs/` and test fixtures. The Pages artifact action is pinned to an upstream composite-action revision whose internal `actions/upload-artifact` dependency is also pinned to a full SHA. The deploy job depends on the successful build job and uses the protected `github-pages` environment. No package or container publication permission is granted.

This is one GitHub Pages site, not a separate staging host. A reviewed `develop` deployment replaces the currently served site content at the same Pages URL. To restore the main-branch website, manually run the workflow against `main` or wait for a matching main documentation push. Neither step publishes application or Docker artifacts.

The Pages workflow is already present on the default branch with `workflow_dispatch`. GitHub requires that default-branch copy for manual dispatch; the Actions branch selector then chooses the ref used by the run. Select the Pages workflow corresponding to `.github/workflows/jekyll-gh-pages.yml`, choose branch `develop`, and run it.

Repository settings must permit and approve the deployment:

1. In **Settings → Pages → Build and deployment**, select **GitHub Actions** as the source. `actions/configure-pages` requires a Pages site configuration; a missing or disabled Pages configuration causes that step to fail.
2. In **Settings → Environments → github-pages**, retain **Required reviewers** for the maintainer and disallow administrator bypass where the repository plan exposes that option. Preserve the existing setting that allows the sole maintainer to self-review; do not enable **Prevent self-review**. This approval remains in force for both main and preview deployments.
3. In that environment's **Deployment branches and tags**, select only the `main` and `develop` branch patterns. Keep tags disallowed. Add no environment secrets; the workflow needs only GitHub's Pages deployment token permissions.

The current Pages source and environment protections cannot be read from this checkout. A repository administrator must inspect them before the first manual preview run. If the environment currently permits only `main`, add the `develop` branch rule while retaining the main rule and reviewer protections.

See [CONTRIBUTING.md](https://github.com/philosowaffle/ambientweather-local-server/blob/main/CONTRIBUTING.md) for local hook instructions and [RELEASE_REVIEW.md](RELEASE_REVIEW.md) for broader release review requirements.

## Rendered documentation tables

The Pages lockfile selects Jekyll 4.4.1, kramdown 2.6.1 and kramdown-parser-gfm 1.1.0. The site configuration does not override Jekyll's default kramdown/GFM processor. The Local Metrics table lacked a blank line after its introductory paragraph; this block boundary defect matches the hosted literal-pipe rendering. Its missing opening row delimiter and missing empty mapping cell are also corrected without changing measurements or mappings.

`tools/validate_user_site.py` now checks table source boundaries and column consistency across user Markdown, ignores fenced examples, resolves the corresponding generated routes and requires the expected number of HTML table elements. The regression fixtures exercise missing blank lines, inconsistent rows, literal-pipe HTML, valid HTML tables and fenced examples. Both existing site workflows invoke the validator, so the rendered check runs before Pages packaging without changing workflow permissions or approvals. This checker covers the current plain pipe tables and default Jekyll routes; custom permalinks or more complex pipe syntax require a reviewed extension.

Local validation passed nine site-validator tests, four Pages workflow tests and five privacy tests. All existing user table sources were inspected and passed the source checks after the Metrics formatting repair. Ruby/Bundler are unavailable locally; actual locked Jekyll rendering, complete generated-site validation and browser inspection remain hosted/maintainer checks. This evidence does not accept the unfinished metrics content or close documentation/release gates.

## Website presentation validation

The public repository identity is texasbobs/ambientweather-local-server. Only the explicit original-project attribution in README.md may link to the upstream project; source and generated-output checks reject other ALS repository owners, including configuration, downloads, metadata and search data. Third-party references and historical engineering records remain outside that rewrite.

The standard Just the Docs 0.12.0 header is used without header_custom.html. A footer appearance selector uses native default/light and dark stylesheets via jtd.setTheme; its preference is stored locally as als-docs-appearance. JavaScript-disabled readers retain light appearance. Storage-restricted readers can still switch for the current page. No tracking or external script dependency is added. The approved architecture SVG retains its own opaque, high-contrast background in both schemes.

Both documentation workflows run tools/test_user_appearance.cjs alongside validator tests. The dependency-free Node tests exercise the default, switch state, persistence on a new page/session, invalid stored values and blocked storage. Generated-site validation checks native header/search controls, theme assets and nonempty search data, appearance button semantics, exact edit branch/source paths, repository references and removal of the old banner. Pages passes --edit-branch from its selected main/develop configuration; nonpublishing validation builds the preview configuration and validates develop edit links in its downloadable review artifact.

Visual acceptance remains separate: inspect desktop and mobile navigation, keyboard operation, search results and anchors, both appearance schemes, tables, code blocks, admonitions and SVG readability. Verify preference persistence across navigation and a browser restart, and check the narrow-screen footer controls. These checks require an actual browser; static and Node results are not visual acceptance.

Presentation implementation validation: frozen dependency verification and both local Jekyll builds (main and develop edit configurations) passed using the existing cached Ruby toolchain. Each generated site passed all checks across 16 HTML pages, including exact branch/source edit links and table rendering. Builds emitted upstream Sass deprecation warnings without errors. Fourteen site-validator tests, five Pages workflow tests, appearance behavior checks and five privacy tests passed; current-tree privacy scanning reported zero findings. This supersedes the earlier local Ruby-unavailable limitation for these builds. Actual desktop/mobile/browser visual acceptance and the hosted workflow rerun remain pending.

## Documentation source discovery and installed dependencies

Hosted validation after `976ac9664cb971cc16b1ebf9eef8ec017cfbdf5b` discovered Bundler's installed gem Markdown under `user-documentation/vendor/bundle/ruby/3.3.0/gems/` as authored pages. The presentation, repository-reference and table scans now share a directory-pruning source walker that excludes installed dependencies, generated output, hidden caches and build/test trees before descent. Templates, configuration and assets remain subject to the repository-reference audit; template/data/asset Markdown is not treated as a routable page. Authored pages in ordinary documentation directories remain checked even if untracked or newly added.

Both `.github/workflows/user-docs-validation.yml` and `.github/workflows/jekyll-gh-pages.yml` use Ruby setup with Bundler caching and invoke the shared validator. Both therefore had equivalent exposure. Their triggers, permissions and approval controls are unchanged. The Jekyll configuration explicitly excludes vendor/ in addition to node_modules/. Generated output is not filtered by source-discovery rules: leaked dependency/cache/build trees fail validation, with a narrow allowance for the theme's intentional assets/js/vendor search runtime. Existing engineering-record/fixture, navigation, link, privacy and presentation checks remain active.

The regression fixtures reproduce vendor/bundle/ruby/3.3.0/gems/example-gem-1.0/docs/README.md with a third-party table and repository reference, other dependency/cache/output trees, missing authored pages, malformed authored tables, audited template links and leaked generated dependency content. The expanded 17-test suite produced seven failures against the preceding validator and passed after correction. Local main and develop locked builds and full generated-site validation are required with synthetic installed-dependency content present in the isolated source; hosted reruns remain separate evidence.

Correction qualification: frozen dependency verification passed using the cached locked toolchain. Both main and develop Jekyll builds passed in an isolated current-source snapshot containing synthetic vendor/bundle gem Markdown, node_modules content and cache files. Each generated site passed all validation across 16 HTML pages; none of the planted dependency/cache files were published. The theme emitted Sass deprecation warnings without build errors. The 17 validator tests, five Pages workflow tests, dependency-free appearance tests and five privacy tests passed. Current-tree privacy and whitespace checks passed. Hosted validation/deployment reruns remain pending; no deployment was initiated.

## Comprehensive user manual verification

The maintainer replaced incremental user-documentation workstreams with a single complete authoring/validation pass. USER_DOCUMENTATION_COVERAGE.md records capability, configuration, interface and distribution traceability, executed evidence, implementation discrepancies and unavailable platform/integration checks. Three UserDocumentationExamplesTests run in the normal NUnit suite, binding downloadable configurations and configuration-guide JSON against actual startup/weather/safety contracts and checking native safety-state path forms. They require a source checkout, as hosted regression and formal isolated qualification provide. tools/test_user_manual.py checks nine-section navigation, example JSON, catalog/channel-pattern coverage and deployment Compose structure; both documentation workflows execute it without additional privileges or publication triggers. Final visual acceptance and existing release gates remain open.

Windows safety-example correction after hosted regression at `e7a0ae9a0ed093268d349462c6603f3d2ca1567a`: `Policy.Create` validates `Safety:State:Directory` with the running platform's `Path.IsPathFullyQualified`. The prior Linux example `/var/lib/als/safety` is therefore not absolute on Windows, although it is valid on Linux. The Linux example remains unchanged; `user-documentation/examples/safety-bench-windows.json` supplies a local drive-qualified path for Windows. The contract test validates the matching complete example on each host and checks both POSIX and Windows path syntax. The safety guide identifies which file to use. This preserves application validation and does not change production behavior.

Local correction qualification used an isolated snapshot based on the proposed tree. Locked .NET 10 restore, clean Release build and the unfiltered NUnit suite passed: **408/408**, zero failures or skips; the build had zero warnings and errors. The three focused documentation contract tests passed on Linux. Both locked Jekyll configurations built and generated-site validation passed for **42 pages** on each configuration. Documentation validator tests passed **17/17**, manual coverage tests **4/4**, Pages workflow tests **5/5**, appearance tests passed, privacy detector tests passed **5/5**, and the current-tree privacy scan reported **283 entries / 0 findings**. Native Windows execution of `safety-bench-windows.json` remains pending the hosted Windows regression job; this local Linux run did not simulate or claim Windows execution. NuGet advisory data was unavailable during restore (`NU1900` in the non-audit restore attempt); locked restore/build success is not dependency security clearance.

The comprehensive-pass isolated Release build passed with zero warnings/errors; final unfiltered NUnit passed 407/407, zero failures/skips, including actual JSON startup/weather/safety binding tests. Actual minimal/reference examples passed synthetic loopback ingestion/REST/health/metrics and graceful shutdown. The Linux x64 self-contained development package passed the existing extracted-package harness. Windows/ARM64 and Docker command execution, actual external integrations, final preview artifacts and browser acceptance remain explicitly unverified for the newly written cookbooks. See USER_DOCUMENTATION_COVERAGE.md for precise evidence and limitations. Offline restore with NuGet auditing disabled establishes no advisory clearance.
