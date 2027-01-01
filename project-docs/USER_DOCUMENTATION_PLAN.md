# User documentation foundation and acceptance plan

## Status and scope

The maintainer superseded incremental documentation workstreams with one comprehensive implementation and validation pass across all nine sections. Routine editorial changes need no intermediate approval. Final rendered-user-documentation acceptance, release gates and the emulator detailed-design approval remain required.

The maintainer-approved information architecture is the target for the public manual in `user-documentation/`. This document records the reviewed page map, Just the Docs navigation metadata, page conventions, example validation and preview procedure. It now governs replacement of obsolete user content in one comprehensive pass, without authorizing invented capabilities or changes to application behavior. Final website acceptance remains with the maintainer. The initial inventory below is historical; USER_DOCUMENTATION_COVERAGE.md records current coverage and limitations.

The public website source remains `user-documentation/`. Engineering requirements, architecture, audit records, qualification evidence and test fixtures remain in `project-docs/` and must not enter the generated site. This plan does not change requirements or qualification status.

## Proposed Just the Docs navigation

Use a single top-level landing page per approved section, in this order. Each landing page uses `layout: default`, an explicit `title` matching its navigation label, a unique integer `nav_order`, and `has_children: true` when it owns child pages. A child uses `parent: <exact landing-page title>` and its own unique `nav_order`; grandchildren use the exact child title as `parent`. Keep the repository README targets `user-documentation/index.md` and `user-documentation/getting-started.md` stable.

| Order | Top-level navigation title | Proposed landing path | Children |
|---:|---|---|---|
| 1 | Introduction | `user-documentation/index.md` | What is ALS?; features and capabilities; system architecture; supported stations and platforms |
| 2 | Getting Started | `user-documentation/getting-started.md` | Choosing an installation method; minimum requirements; first weather observation |
| 3 | Installation | `user-documentation/installation/index.md` | Windows x64; Linux x64; Linux ARM64 and Raspberry Pi; Docker and Docker Compose; building from source |
| 4 | Weather Station Setup | `user-documentation/weather-station/index.md` | Local ingestion; console configuration; cloud configuration; multiple stations; verifying observations |
| 5 | Configuration | `user-documentation/configuration/index.md` | Complete reference; command line; environment variables; precedence; complete examples |
| 6 | Integrations | `user-documentation/integrations/index.md` | Prometheus; InfluxDB; REST API; Alpaca ObservingConditions; Alpaca SafetyMonitor |
| 7 | Administration | `user-documentation/administration/index.md` | Logging and diagnostics; health and status; security and network; upgrades; troubleshooting |
| 8 | Reference | `user-documentation/reference/index.md` | Measurements and units; API endpoints; platforms and compatibility; limitations; FAQ |
| 9 | Downloads and Examples | `user-documentation/examples/index.md` | Docker Compose; full reference configuration; minimal local configuration; integration examples; synthetic emulator |

The proposed folders `weather-station/`, `administration/`, `reference/`, and the landing page under `examples/` are structural destinations, not claims that those pages or examples already exist. Use Just the Docs' normal page `parent`, `nav_order`, `has_children`, and `grand_parent` front matter instead of custom JavaScript navigation. Keep current directory and URL moves for review alongside content replacements; retain redirects or compatibility links if an established public URL changes. The approved hierarchy is established; apply navigation metadata and page moves within the comprehensive documentation pass, preserving all current content until its replacement is accepted.

## Existing-content map

| Current source | Proposed destination/use | Existing content and required review |
|---|---|---|
| `user-documentation/index.md` | Introduction landing | Contains the current overview, capability summary, network warning and supported-platform summary. Review section placement, supported station wording and qualification boundaries; preserve current statements until replacement is accepted. |
| `user-documentation/getting-started.md` | Getting Started landing | Currently a short entry-point stub. It does not yet provide the first-observation procedure. |
| `user-documentation/installation/index.md` | Installation landing and method selector | Contains a target/status table and links. Reconcile each status with accepted evidence; make no new hardware qualification claim. |
| `user-documentation/installation/docker.md` | Installation > Docker and Docker Compose | Existing build/start, bind-mount and security material. Review as a platform cookbook with distinct Docker CLI and Compose procedures. The current `docker/docker-compose.yaml` is a development build configuration, not the user deployment download; a separate versioned-image user example requires actual execution validation. |
| `user-documentation/installation/source.md` | Installation > Building from source | Existing source-build instructions. Review commands, SDK selection, supported OS details and expected output against current CI. It is not a native self-contained install guide. |
| `user-documentation/installation/setup-ambientweather-console.md` | Weather Station Setup > Console configuration and local ingestion | Existing local receiver route and console guidance. It combines console setup with local ingestion and should be split only after reviewing the replacement. |
| `user-documentation/configuration/index.md` | Configuration landing | Existing overview and precedence summary. Reconcile all claims against current configuration loading behavior. |
| `user-documentation/configuration/json.md` | Configuration > Configuration file reference | Existing local-only example and partial setting reference, plus cloud and integration detail. Review completeness, defaults, validation behavior, credentials and examples against code and tests. |
| `user-documentation/configuration/command-line.md` | Configuration > Command-line arguments | Existing brief pointer; a complete setting and precedence reference is still needed. |
| `user-documentation/configuration/environment-variables.md` | Configuration > Environment variables | Existing brief convention and examples; review all supported key mappings against configuration binding. |
| `user-documentation/integrations/metrics.md` | Primarily Reference > Measurements and units; selected setup material may map to Prometheus and cloud pages | Existing local and cloud measurement catalogs are broader than a Prometheus guide. Preserve the existing source and review its unverified semantics before splitting or rewriting. |
| `project-docs/REST_API.md` | Source for a new user-facing REST API guide and Reference > API endpoint reference | It is an engineering contract with user-relevant material. Do not copy it wholesale into the public site. Prepare a reviewed user guide that preserves contract limits and mixed-age snapshot semantics. |
| `project-docs/INFLUXDB.md` | Source for a new InfluxDB integration guide | Mixed setup and engineering schema material. Extract only reviewed operator guidance; retain the canonical schema in project docs. |
| `project-docs/ALPACA.md` | Source for a new Alpaca ObservingConditions guide | Protocol, conformance and setup content are mixed. Separate operator guidance without implying unverified client compatibility. |
| `project-docs/SAFETY_MONITOR.md` | Source for an experimental SafetyMonitor guide and Administration limitations | Preserve disabled-by-default status, fail-unsafe boundaries, incomplete lightning qualification and external-client responsibilities. Do not describe it as production-qualified. |
| `api.configuration.example.json` | Candidate full reference configuration download | Existing file includes optional integrations and synthetic placeholders. It is not a minimal local-only configuration. Validate it and label its purpose before making it downloadable. |
| `docker/docker-compose.yaml` | Development configuration source only; not the downloadable user deployment example | The current repository file is a development build configuration. Preserve it for development. Create a separate user deployment example that pulls the versioned GHCR image, has documented port mappings, configuration mounts and persistent storage where required, and supports optional integrations and protected credentials. Add useful comments explaining configuration and data mounts. Begin with a minimal working example and follow it with advanced examples. After documented prerequisites, the minimal example must start with `docker compose up -d`. Do not present it as ready until actual container execution is validated. |
| Local-only JSON block in `user-documentation/configuration/json.md` | Candidate minimal local ingestion example | Existing embedded content. A separate downloadable file does not currently exist. |
| `project-docs/fixtures/runtime/**` | No public destination | Engineering regression fixtures remain excluded from the generated site. |

At the original foundation review, dedicated Windows, Linux x64, Linux ARM64/Raspberry Pi, multiple-station, administration, FAQ and integration-specific pages were absent. The comprehensive pass supplies those subjects; see USER_DOCUMENTATION_COVERAGE.md. No approved synthetic station emulator or screenshot set was found in the user-documentation source. A lightweight synthetic weather station emulator is an approved required documentation deliverable, but its detailed design must be prepared and reviewed separately before implementation. Do not create emulator instructions, expected output, screenshots, or platform claims until working artifacts and evidence exist and are reviewed.

## Page templates and writing standards

### Shared page structure

Each substantive page should use this order where applicable:

1. One `#` heading matching the Just the Docs navigation title.
2. A short statement of purpose and the intended reader/task.
3. Prerequisites and applicability, including platform and integration enablement.
4. Ordered, testable procedure or reference material.
5. Verified expected result, with exact status/measurement semantics.
6. Recovery or next step, with links to the relevant configuration, integration, or troubleshooting page.
7. Limitations and qualification boundary when the topic could otherwise imply unsupported coverage.

Use one H1 per page and sequential heading levels (`##`, then `###`). Use sentence case for headings, navigation titles and prose. Use tables for setting inventories and platform matrices. Keep a page focused on one operator goal; split long pages by task rather than duplicating normative content.

### Terminology and claim control

- Use **ALS** after first writing **Ambient Weather Local Server (ALS)**.
- Use **Ambient Weather console** for local station hardware and **Ambient Weather Network** for the cloud service. Preserve exact code, setting, protocol and vendor names when referring to identifiers.
- Distinguish local and cloud observation sources, source observation time, receipt time, and mixed-age retained measurements.
- Describe optional integrations as disabled by default where that is the implemented default. Preserve unauthenticated-listener and trusted-network guidance.
- Distinguish implemented, regression-tested, hosted-qualified, experimentally available, deferred, unsupported and unverified behavior. A target platform or CI build is not physical hardware qualification.
- Derive every default, command, endpoint, supported measurement, compatibility claim and sample response from current implementation, approved requirements and evidence. If evidence is missing, mark it for maintainer resolution instead of inferring behavior.

### Code, admonitions, screenshots and links

- Fence code blocks and label the language (`json`, `powershell`, `bash`, `text`, or another accurate lexer). Keep each command block copyable and state the required working directory, shell and environment variables outside the block. Use synthetic placeholders and reserved domains only.
- Use the built-in Just the Docs callout/admonition mechanism for warnings, notes and tips. Verify the chosen syntax against the locked theme version in a local Jekyll build; do not add a plugin for callouts.
- Use authentic screenshots wherever they materially improve understanding or help users confirm completion, including console configuration, InfluxDB configuration, Grafana dashboards, Alpaca discovery, API documentation, or successful startup when those views are available and useful. Capture actual current software, redact private information, keep the original outside the checkout, put the approved sanitized image under `user-documentation/images/`, add useful alt text and a caption, and review it through privacy checks. Never fabricate screenshots or use them to imply qualification.
- Prefer relative Jekyll `{% link %}` references for internal pages and stable section anchors. Link project engineering sources to repository URLs only when needed; do not embed their contents in the public site. Every internal link, anchor, CSS/HTML asset and README documentation link must pass the generated-site validator.

## Installation cookbook format

Each cookbook must be sufficiently self-contained to take a new user from prerequisites through successful operation. Use the same headings for each target-specific guide:

1. **Applies to** — exact OS/architecture and evidence status.
2. **Minimum requirements** — only verified OS/runtime, permissions, storage and port requirements.
3. **Download** — exact artifact, release version and checksum verification steps sourced from the release process.
4. **Deploy** — extraction/copy steps and required files; do not mandate service registration or an administrator deployment architecture.
5. **Configure** — minimal settings, credential protection and file placement; note that release-specific migrations belong in release notes.
6. **Configure your weather station** — exact console or cloud-side configuration needed for the selected ingestion method, verified against supported behavior.
7. **Start** — exact platform-native command and working directory, tested on that platform.
8. **Verify** — expected local observation, status/health or integration output, tested against the release artifact.
9. **Upgrade** — stop, deploy, start; preserve supported configuration and persistent safety state; link release notes.
10. **Troubleshoot** — evidence-based common failures with safe diagnostic steps.

Windows, Linux x64, Linux ARM64/Raspberry Pi, Docker and source builds get separate guides where their procedures differ. The Docker guide must contain distinct Docker CLI and Docker Compose procedures; the Compose procedure must distinguish its minimal versioned-image example from advanced configuration. Include copyable commands and representative output verified by executing them. State what is hosted application qualification versus physical hardware qualification. Do not add unsupported commands or expected output.

## Configuration reference format

Maintain one canonical user reference organized by configuration section, with one row per supported public setting. Each row must state the exact configuration key, description, data type/shape, default, whether it is required and under what enablement condition, valid values/ranges and units, restart requirement, and sensitive-data handling where applicable. Mark no-value and unsupported cases explicitly. Explain interactions among settings and show complete JSON examples for each configuration section, in addition to the minimal local-only configuration and integration-specific examples. Do not duplicate a setting with conflicting defaults across prose, tables and sample files. Keep implementation locations and test traceability in `project-docs/`, not in user-facing setting tables.

Validate every JSON example for syntax and setting names. Compare keys and defaults to application configuration binding and tests. Do not put real credentials in files or command examples. The root `api.configuration.example.json` is an optional-feature example and must not be represented as a minimal or secure-by-default configuration without a separately reviewed replacement.

## Download and command validation

- Keep downloadable examples in source control only after privacy and schema review. Link to the reviewed file or publish a deliberate copy with a documented source; never hand-maintain divergent copies.
- Parse JSON examples, validate bound settings in an isolated test/host, and run the minimal example through local ingestion. Test each integration example only with synthetic credentials/transports or an explicitly isolated authorized service.
- Validate the development Compose file separately from the user deployment example. For the user example, verify `docker compose config`, then actually pull and run the versioned GHCR image using the documented mounts, storage, ports and synthetic credentials. Exercise startup, synthetic ingestion, enabled optional integrations where applicable, and graceful shutdown using isolated test data before calling the example working. Syntax validation alone is insufficient.
- Execute each installation command on the named native OS/architecture against the packaged application. Verify checksum/version, startup, one synthetic or authorized test observation, documented status response and shutdown. Clearly label any step that has only static or hosted evidence.
- Retain deterministic automated checks for every documented command/example that can be tested without hardware or external credentials. Do not add private config or station data as fixtures.

## Maintainer acceptance criteria

Before the user manual is accepted for public preview, the maintainer must explicitly review and accept the rendered website and the following criteria:

1. The nine approved sections and their ordered children appear correctly in Just the Docs navigation, including keyboard and small-screen navigation.
2. Every user task page follows the reviewed template and states its platform/applicability, prerequisites and verified result.
3. All capability, default, setting, unit, endpoint, station and compatibility statements agree with approved requirements and current evidence; deferred/unqualified areas are clearly bounded.
4. Each supported distribution method has a reviewed cookbook with executed commands and accurately scoped runtime/hardware evidence.
5. The configuration reference covers every implemented public setting or explicitly identifies any reviewed exception; example files parse and their supported settings are exercised.
6. Every download is complete, version-appropriate, checksum/source identified where relevant, privacy reviewed and validated by the tests defined above.
7. Every expected Markdown table renders as an HTML `<table>` element; pipe-table headers have a preceding blank line and consistent columns. Verify this with the locked Jekyll build and `tools/validate_user_site.py`, including malformed-source and missing-rendered-table regressions. Generated navigation, local links, anchors, referenced assets, root README links and exclusion of project engineering records/fixtures pass `tools/validate_user_site.py` in hosted CI. The artifact is available for maintainer inspection.
8. Images and examples contain no credentials, personal paths, device/station identity, topology or private operational data. No real-user screenshot is added without privacy review.
9. The website has been previewed locally by a maintainer, changes requested in review are resolved, and explicit acceptance is recorded before public preview publication.

The refinements in this plan do not alter the existing approved application requirements, qualification status, or outstanding release gates. Those gates remain governed by `project-docs/ROADMAP.md` and `project-docs/TESTING.md`; this documentation work must not close or reclassify them.

## Synthetic weather station emulator design gate

The emulator is a required documentation deliverable for repeatable installation and integration testing without reconfiguring physical stations. Before implementation, prepare a separate detailed design for maintainer review. At minimum, the design must specify:

- A lightweight, repeatable way to periodically submit valid synthetic observations.
- Configurable destination and transmission interval.
- Synthetic station identities and measurements only.
- An explicitly selected test destination, with no implicit production destination.
- Clear data segregation instructions so synthetic observations cannot be confused with production weather data.
- Supported execution environments, prerequisites, shutdown behavior, and how users verify submitted observations.

Do not implement the emulator or choose its unapproved protocol until the detailed design is accepted. The user manual must accurately disclose its unavailable status rather than advertise a working tool. Once implemented, validate its examples and instructions as a separate test tool; do not claim that it qualifies physical station protocol behavior.

## Previewing the CI artifact on Windows

This procedure requires Windows PowerShell 5.1 or later, Python 3 available as `py` (or `python`), the ZIP artifact from a successful User Docs Validation run, and an available local port 8000. Download the `user-documentation-site-<run-id>-<attempt>` artifact and save its ZIP locally. The workflow uploads the generated site's contents at the artifact root; the generated site uses a base path of `/<repository-name>`. The commands use a new GUID-named preview directory so files from an earlier preview cannot be served accidentally. Replace the artifact and repository-name values below as appropriate:

```powershell
$artifactZip = Join-Path $PWD 'user-documentation-site.zip'
$repoName = 'ambientweather-local-server'
$previewRoot = Join-Path $PWD ("als-site-preview-" + [guid]::NewGuid().ToString('N'))
$extractRoot = Join-Path $previewRoot 'site'
$serverRoot = Join-Path $previewRoot 'server'

if (-not (Test-Path -LiteralPath $artifactZip -PathType Leaf)) { throw 'Download the User Docs Validation ZIP artifact first.' }
New-Item -ItemType Directory -Path $extractRoot -Force | Out-Null
$null = New-Item -ItemType Directory -Path $serverRoot -Force
Expand-Archive -LiteralPath $artifactZip -DestinationPath $extractRoot
if (-not (Test-Path -LiteralPath (Join-Path $extractRoot 'index.html') -PathType Leaf)) {
    throw 'The artifact root does not contain index.html; verify that this is the generated-site artifact.'
}
$mountedSite = Join-Path $serverRoot $repoName
New-Item -ItemType Directory -Force -Path $mountedSite | Out-Null
Copy-Item -Path (Join-Path $extractRoot '*') -Destination $mountedSite -Recurse -Force

py -m http.server 8000 --bind 127.0.0.1 --directory $serverRoot
```

While that PowerShell command is running, open `http://127.0.0.1:8000/ambientweather-local-server/` in a browser. The generated site's root is deterministically the extracted artifact root because the workflow uploads the contents of its output directory. Stop the server with Ctrl+C, then remove only the GUID-named `$previewRoot` directory created by this run when it is no longer needed. Use the generated artifact for review; do not deploy it or change GitHub Pages settings. If the Python launcher is unavailable, use an installed Python 3 executable with the same `-m http.server 8000 --bind 127.0.0.1 --directory $serverRoot` arguments.

The artifact is not available from a local checkout unless it has been downloaded from hosted CI. Run this procedure against that artifact before recording final user-documentation acceptance; a local Jekyll build or static inspection does not replace that maintainer preview.

## Approved website presentation

Use Ambient Weather Local Server as the site title and Installation as the installation section label. Existing pages use the approved section order; no empty pages are required to fill future sections. Weather Station Setup now has its own landing page and retains the established console setup URL as a child. Integrations links all implemented outputs; cloud collection is under Weather Station Setup. Preserve current URLs, use exact parent labels and sentence case for child titles. Let Just the Docs generate child-page navigation instead of duplicating lists.

All public ALS project links target texasbobs/ambientweather-local-server. Preserve the original-project attribution link in README.md and legitimate third-party links/copyright notices. Main builds link edits to main; manual development previews link to develop; both include user-documentation and the exact source filename. Validate README, configuration/templates and generated metadata/search output as well as page links.

Remove the global development banner, its header override and custom styling. Keep the concise development status on Introduction. Use the locked theme's standard header/search and native light/dark schemes, with a keyboard-accessible footer selector. Light is the default; store the reader's explicit choice in local browser storage without tracking. JavaScript-disabled readers retain light mode and storage restrictions must not break switching.

Before visual acceptance, inspect desktop and mobile widths in both schemes: navigation/menu and search input/results, keyboard focus and selection, tables and horizontal scrolling, code blocks, admonitions and architecture diagram. Confirm no header overlap, clipping or loss of contrast. Confirm appearance persists through page navigation and browser restart, edit links open the correct source/branch, and the status appears only on Introduction. Check storage-disabled and JavaScript-disabled fallbacks. Static generated-site checks and behavior tests support this inspection but do not replace explicit maintainer acceptance.
