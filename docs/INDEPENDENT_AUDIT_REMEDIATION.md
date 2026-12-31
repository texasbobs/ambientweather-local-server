# Independent audit remediation register

Source: independent code-review-report.md, 29 December 2026, baseline 90d4713. Original SHA-256: ef9ef6b4dc1499ab0d6f24d0ede0c068d2bb48deedcae035b8f54793467253f0. This register preserves the report's findings as claims for disposition. It records no new comprehensive audit. Section numbers identify findings. A01–A23 cross-reference the numbered actions in section 4. Executive concerns 1–5 map respectively to 1.5 and 1.8–11 plus 2.8, 2.7, 3.1, 3.2–5, and 2.2–9.

**Gate.** [Phase 9.4](https://github.com/philosowaffle/ambientweather-local-server/blob/main/ROADMAP.md#phase-94-independent-audit-remediation) owns all unrelated findings before final production qualification. Earlier work in 9.1–9.3 can supply evidence. Open means no closure claimed. Reported means the original audit supplied a positive observation that needs revalidation. Retain means preserve the identified behavior subject to the stated safeguards. Verify the exact release candidate, attach evidence, and obtain maintainer disposition for any exceptions. Scheduling an item grants no approval to remove interfaces, projects or dependencies.

### Accepted hosted qualification record

The container security acceptance policy was qualified on hosted PR Checks #18 and #19 for AMD64 and ARM64. PR Check #18 ran commit `0079b0e6c2aa49d768e598f05b5b3501e6de25fb`; its only policy blocks were the expected high SDK finding. PR Check #19 ran exception commit `5506403f3cf1e98cbc7ef46557c0a2cb0aab349c`. All four image scans and evidence checks passed. Runtime reported 26 medium disclosures and no blocks per architecture. Each SDK reported 60 disclosures, one approved exception for CVE-2026-128145 and no blocks. Both container regression jobs passed 17/17, and all four reports had zero secret findings. The raw reports and uploaded evidence are the qualification record. Do not repeat these accepted qualification tasks.

The maintainer accepted credential, logging and telemetry exposure qualification based on PR Check #23 for commit `fcabd2988cbc14c1a2801b9c206e49eef1a28239`; the maintainer confirmed all tests passed. This closes audit finding 2.1. The qualification includes cloud redirect rejection without same-origin or cross-origin follow-up requests, synthetic credential sentinel coverage across logs, telemetry, metrics and API responses, and continued ingestion and safety evaluation during collector failures. The test probes use synthetic credentials and isolated loopback infrastructure. Administrator responsibilities for protocol-required query-string credentials, reverse-proxy access-log redaction, TLS termination, external telemetry sinks, readers and retention remain in force. This closure does not modify or satisfy the separate temporary SDK vulnerability exception reassessment requirement below.

The maintainer saved the `main` ruleset with `Container regression and security (amd64)` and `Container regression and security (arm64)` replacing the obsolete multi-architecture check. This records configuration only. A real pull request must still verify that both checks are enforced.

The temporary SDK exception covers only CVE-2026-128145, Microsoft.Bcl.Cryptography 10.0.2, the exact `dotnet-user-jwts.deps.json` target, SDK index digest `sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60`, and AMD64/ARM64. It expires 2027-01-07. Reassess before public preview publication and remove it when a corrected compatible SDK image becomes available. The finding remains in all security reports. No other vulnerability has this exception.

## Documentation, configuration and release discrepancies

| Finding / action | Disposition | Phase | Acceptance criteria | Verification |
|---|---|---|---|---|
| 1.1 A12 purpose | Rewrite overview | 9.4 | Document local store, opt-in outputs, disabled Prometheus default and experimental status accurately | Open |
| 1.2 A12 platforms | Correct support list | 9.4 | Separate supported Windows x64 and Linux x64/ARM64 targets from unqualified platforms and actual validation | Open |
| 1.3 A12 upstream links | Repair links and badges | 9.4 | Check repository, default branch, license and site links, preserving upstream credit | Open |
| 1.4 A12 dashboard image | Correct misspelling | 9.4 | Asset and references agree and render on a case-sensitive host | Open |
| 1.5 A11 release notes | Establish one release source | 9.4 | Dry-run packaging selects reviewed notes for the intended version, excluding obsolete text | Open |
| 1.6 A05 application version | Align version metadata | 9.4 | Maintainer-approved version matches build, logs, metric labels and telemetry without renaming public metrics | Open |
| 1.7 regression workflow | Reconcile draft and execution claims | 9.4 | Tool README and roadmap reflect actual location, approval and manual trigger. Record first approved result | Open |
| 1.8 A01 phantom path | Fix workflow path filters | 9.4 | Relevant tracked changes trigger builds and stale paths are removed | Open |
| 1.9 A01 latest image | Verify build context before changing checkout | 9.4 | Document Git versus workspace context and demonstrate correct SHA and Dockerfile in a nonpublishing run | Open |
| 1.10 A01 release checkout | Verify release ordering and context | 9.4 | Verify tagged source for build and checkout before workspace-dependent steps in a release dry run | Open |
| 1.11 A02 PR branch and pushes | Separate validation from publishing | 9.4 | Appropriate main/develop PRs including forks validate without registry login, write permissions or pushes | Open |
| 1.12 A14 GET versus POST | Clarify capture versus ingestion | 9.4 | Document capture tool methods separately, test GET and unsupported methods and preserve established receiver behavior | Open |
| 1.13 A13 update gauge | Resolve unused update path | 9.4 | Verify approved gauge semantics on success, offline and failures with public name preserved unless approved | Open |
| 1.14 A13 release URI | Verify intended upstream authority | 9.4 | Approved endpoint and version comparisons tested without delaying ingestion | Open |
| 8A.2 deployment follow-up, GitHub release check | Make the delayed check explicitly configurable | 9.4 | Decide default and migration behavior. Document file, environment and CLI precedence. Disabled must create no release worker, DNS lookup or connection attempt. Verify enabled timeout, cancellation and uninterrupted offline ingestion. The supervised VM blocked an HTTPS attempt about 15 seconds after startup. | Open |
| 1.15 A20 Loki label | Fix example | 9.4 | Published example and actual ALS label agree | Open |
| 1.16 A20 framework links | Refresh references | 9.4 | CLI and environment documentation links target relevant .NET 10 instructions and precedence examples work | Open |

## Exposure, integrity and dependencies

| Finding / action | Disposition | Phase | Acceptance criteria | Verification |
|---|---|---|---|---|
| 2.1 credentials | Retain sanitization, address upstream URL exposure | 9.4 | Synthetic sentinels absent in repository artifacts, errors, traces and logs. Redirects must not cause secondary requests or credential forwarding. Document proxy redaction and upstream query-key risk. | **Closed:** local qualification plus maintainer-accepted PR Check #23 for `fcabd2988cbc14c1a2801b9c206e49eef1a28239`. Redirect rejection, synthetic credential sentinels and collector failure isolation passed. External proxy, TLS termination, sink and retention responsibilities remain with administrators. The SDK exception and 2027-01-07 reassessment remain separate and open. |
| 2.2 A10 wildcard listener | Retain LAN and container support | 9.4 | Keep `Api:HostUrl` configurable and preserve the all-interface default for LAN/container compatibility. State that administrators own firewall, segmentation and optional proxy controls; ALS must not impose IP, subnet or VLAN policy. | **Accepted architectural decision:** the wildcard default is documented in `README.md`, `docs/configuration/json.md`, `docs/install/docker.md` and `docs/REST_API.md`; `src/Api/Program.cs` binds the configured URL. The listener remains directly reachable on each bound interface. There is no application firewall or access control; direct Internet exposure is unsafe. Deployment-specific reachability remains the administrator's responsibility. |
| 2.3 A10 unauthenticated surfaces | Preserve firmware and protocol compatibility; keep optional integrations opt-in | 9.4 | Preserve the core unauthenticated Ambient Weather receiver and Alpaca protocol/discovery compatibility. Keep REST, metrics and optional integrations disabled by default. Document what reachable clients can submit, read or control and the trusted-network requirement. | **Accepted architectural decision:** `Integrations:RestApi`, both Alpaca devices, InfluxDB and Prometheus metrics default off; the core firmware receiver remains available and unauthenticated. REST, Alpaca and deployment docs describe exposed operations and trusted-network requirements. Existing configuration, ingestion, REST and Alpaca regression coverage verifies defaults, enablement and protocol behavior. Residual risk: any reachable client can submit observations; enabled unauthenticated services can disclose weather/device metadata or affect shared Alpaca connection state. ALS adds no application authentication or network filtering. |
| 2.3 shared connection | Retain one serialized connection per direct device | 7A | Concurrent clients, cross-device isolation, reconnect during veto and documented ASCOM rationale | [Software verified](PHASE7A_ALPACA_VERIFICATION.md), client loss risk open |
| 2.4 A10 CORS | Remove unnecessary global CORS | 9.4 | No cross-origin response headers on supported surfaces; non-browser station, scraper and Alpaca consumers remain unaffected | **Closed:** wildcard middleware and redundant endpoint metadata removed in `4ad9e61`; PR Check #21 container qualification confirmed no permissive headers on representative HTTP and preflight requests on AMD64 and ARM64. |
| 2.5 A10 Swagger | Restrict production exposure | 9.4 | Production defaults hide UI and schema. UI requires OpenAPI. Preserve routes and document when explicitly enabled. | **Closed:** independent `Documentation:SwaggerUIEnabled` and `Documentation:OpenApiEnabled` switches default off; OpenAPI-only mode works; UI-only startup fails with a sanitized diagnostic. PR Check #21 verified all configurations in both architecture images. |
| 2.6 UDP reuse | Retain shared UDP discovery | 7A / 9.4 | Preserve port sharing per [Alpaca reference §5.8.2](https://ascom-standards.org/AlpacaDeveloper/ASCOMAlpacaAPIReference.html), verify coexistence on target OS and document local trust | Loopback recovery verified, platform coexistence open |
| 2.7a A03 root runtime | Enforce least privilege | 9.4 | Verify effective non-root UID and minimum writable directories | Closed for hosted container qualification: PR #18/#19 runtime regressions passed on both architectures. |
| 2.7b A03 read-only configuration and recursive ownership | Fix #41 | 9.4 | Read-only config works, mount remains unchanged, persistent data/output remain writable | Closed for hosted container qualification: PR #18/#19 runtime regressions passed on both architectures. |
| 2.7c A04 Pyroscope | Remove unmaintained binary | 9.4 | No profiling binary/image/runtime dependency remains | Closed: removed from Dockerfile/entrypoint; hosted image and SDK/runtime scan evidence in PR #19 is associated with the accepted commit. |
| 2.8a A02 publishing on PR | Consolidate with 1.11 | 9.4 | Fork and internal PR traces show no secrets or publishing steps | Open |
| 2.8b A01 actions | Validate versions and pin reviewed revisions | 9.4 | Verify each referenced action exists and record immutable revisions and update procedure | Immutable pins are in place; periodic validity/update review remains open. |
| 2.8c A01 permissions | Limit job capabilities and runtime | 9.4 | Explicit minimum scopes and timeouts, write access limited to authorized publishing | Read-only workflow permissions and non-publishing container checks are qualified in PR #18/#19. Reconcile remaining workflow timeouts and publishing-job boundaries before release. |
| 2.9 A21 Pages dependencies | Reassess Nokogiri and REXML | 9.4 | Resolve applicable advisories against current locks, install reproducibly and verify Pages build | Open |

## Code and asset maintenance

| Finding / action | Disposition | Phase | Acceptance criteria | Verification |
|---|---|---|---|---|
| 3.1 A06 WebUI | Maintainer approved retirement | 9.4 | Preserve the four-project solution, API deployment and Swagger UI. Remove exclusive dependencies, assets and CI references. | Retirement fully qualified and accepted by the maintainer. |
| 3.2 A07 legacy Prometheus path | Remove verified dead code | 9.4 | Prove no calls, compare metric names, labels, values and packet handling before and after cleanup | Open |
| 3.3 A08 IIoWrapper | Trace registrations and consumers | 9.4 | Remove unused abstraction and DI if confirmed, verify settings and startup on supported paths | Open |
| 3.4 A08 Polly and Flurl wrappers | Distinguish active configuration from dead wrappers | 9.4 | Remove only unused paths, verify HTTP timeout, cancellation, redaction and offline operation | Open |
| 3.5 A08 NuGet bloat | Review Flurl.Http, Flurl.Http.Newtonsoft and Polly | 9.4 | Validate direct and transitive usage, licenses, restore, build and full regression after approved removals | Open |
| 3.6 A09 cloud attributes | Align serializer and DTO mapping | 9.4 | Exercise real decoder with sanitized aliases, nulls, timestamps and supported location shapes, reject unrelated errors | Deferred until after v1 by maintainer direction; not closed and not represented as completed evidence. |
| 3.7 A15 Device constructor | Assess compatible simplification | 9.4 | Preserve public construction and JSON bindings or obtain approval, verify every supported channel and missing values | Open |
| 3.8a A17 SettingsDb.json | Confirm obsolete before removal | 9.4 | Verify publish, startup and existing installs without seed or retain documented requirement | Open |
| 3.8b A03 literal directory | Correct Docker data path | 9.4 | Image has intended directory and ownership with no literal brace directory | Closed: Dockerfile creates `/app/data` and `/app/output`; hosted container qualification passed on both architectures in PR #18/#19. |
| 3.8c A12 image spelling | Consolidate with 1.4 | 9.4 | Verify renamed image in rendered documentation | Open |
| 3.8d A23 Phase 7 architecture | Preserve amended design for inclusion | 7A | Review architecture alongside implementation and include in maintainer-authorized change | Present, uncommitted |
| 3.9 local outputs | Keep build artifacts excluded | 9.4 | Verify clean checkout, ignore rules and artifact-free source manifests without deleting user files | Reported, isolated builds verified |
| A22 DataDirectory | Check unused static setting | 9.4 | Verify no configuration, deployment or API reliance before approved cleanup | Open |

## Stability and coverage findings

| Finding / action | Disposition | Phase | Acceptance criteria | Verification |
|---|---|---|---|---|
| 5.1 .NET advisories | Refresh direct and transitive scan | 9.4 | Dated release-candidate results for solution and retained standalone projects, disposition for all advisories | Prior clean develop restore is recorded in dependency maintenance. A fresh release-candidate audit and disposition remains required before preview. |
| 5.2A A18 cloud connection lifetime | Bound DNS staleness | 9.4 | Controlled endpoint rotation recovers without leaked handlers or breaking timeout and cancellation | Open |
| 5.2B station retention | Retain bounds and measure | 9.4 | Confirm station, stream, metric and safety queue limits during sustained load on Pi | Software limits exercised; Raspberry Pi sustained-load evidence remains open and is required for production qualification. |
| 5.2C release checker | Retain failure isolation | 9.4 | Delayed release failures and shutdown cannot block local uploads | Reported, host evidence open |
| 5.2C cloud worker | Document startup-only configuration | 9.4 | Verify disabled and invalid startup, restart after changes, recovery after faults and clean shutdown | Open |
| 5.2C A16 UDP termination | Recreate socket with cancellable backoff | 7A | Occupied port and receive fault recover, direct HTTP remains available, shutdown stops retries | Software verified in AlpacaTests |
| 5.2D ingestion cancellation | Preserve propagation | 9.4 | Abort during ingestion releases work and retains already committed weather | Reported, host verification open |
| 5.2D cloud cancellation | Preserve propagation | 9.4 | In-flight fetch and delay terminate on shutdown without logging secrets | Unit coverage, hosted verification open |
| 5.2D A19 Alpaca cancellation | Honor abort before dispatch and during form read | 7A | No device mutation, no generated 500 and canceled task observed | Both cancellation tests passed, see [7A results](PHASE7A_COMPLETION.md) |
| 5.3.1 A09 AWN payloads | Test #29, #43 and #23 | 9.4 | Sanitized multisensor replay covers string/object/null/missing location, outer MAC fallback and unrelated decoding failures | Open |
| 5.3.2 A16 discovery gaps | Add socket failure tests | 7A | Verify replacement socket answers a fresh discovery message after timeout or bind failure | Software verified, LAN deferred |
| 5.3.3 client concurrency | Serialize per-device operations | 7A | Two clients share state on one device, independent devices and guarded decisions survive reconnection | [Software verified](PHASE7A_ALPACA_VERIFICATION.md) |
| 5.3.4 startup failures | Exercise process boundary | 9.4 | Invalid settings exit 1 with fixed diagnostics, valid settings start, no credential echo | Open |
| 5.3.5 metric saturation | Bound warning rate | 9.4 | Sustained over-capacity identities produce bounded logs/memory while admitted identities continue updating | Open |
