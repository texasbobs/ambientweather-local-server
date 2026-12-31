# Dependency maintenance

Dependabot checks NuGet, Docker base images, Bundler and GitHub Actions weekly and opens bounded pull requests. Each update needs human review before merge.

The CI restore uses .NET NuGet auditing and reports known package advisories. Treat those warnings as review findings; they do not currently fail the build. The automatic NuGet dependency submission has passed its hosted workflow. Dependency graph, Dependabot alerts and security update settings are enabled. Reconcile existing vulnerability findings before release. CodeQL is enabled, but its coverage of modernized code still needs verification.

For each proposal, check the upstream release notes, security advisories, supported .NET target, Windows/Linux/ARM64/Docker effects, transitive changes, license compatibility and lockfiles. Run the complete unfiltered regression suite and privacy checks. Review runtime and package contents when relevant. Separate security urgency from authorization to publish.

Do not auto-merge updates or merge solely because Dependabot or CI is green. Each update needs normal human review, the full regression checks and privacy validation. Do not put credentials in package feeds, workflow logs or build arguments. Maintainers should review Dependabot alerts and GitHub security advisories regularly.

## Phase 9.4 dependency scope

The solution covers Api, Common, Core and UnitTests. Only the API is deployed. The legacy WebUI left the solution and Docker packaging in `2d00e2d`. Phase 9.4 retired its remaining source and separate restore. Its lockfile was the sole consumer of MudBlazor 9.17.0 and Microsoft.AspNetCore.App.Internal.Assets 10.0.16. Keep shared Flurl and Serilog references and the runtime Swagger components.

The retired Open Iconic assets were copyright 2014 Waybury. The font was licensed under SIL OFL 1.1 and the icons under MIT. The original notices remain in `src/WebUI/wwwroot/css/open-iconic/FONT-LICENSE` and `src/WebUI/wwwroot/css/open-iconic/ICON-LICENSE` at `da55f77`. No copies of those assets ship with the API.

## Historical NuGet audit snapshot — 2026-12-30

The .NET 10 `develop` snapshot was restored from NuGet.org for the complete solution and the separate WebUI project using SDK 10.0.405. NuGet vulnerability metadata was available and no `NU1900` warnings were emitted. The vulnerability and deprecation scans found zero vulnerable or deprecated packages on `develop`.

The separately restored .NET 6 `main` snapshot still reports seven vulnerable packages: Newtonsoft.Json 12.0.2 (high, GHSA-5crp-9r3c-p9vr), System.Text.Json 6.0.6 (high, GHSA-8g4q-xg66-9fp4), Microsoft.AspNetCore.Components 6.0.9 (moderate, GHSA-3fx3-85r4-8j3w), OpenTelemetry.Api 1.3.1 (moderate, GHSA-g94r-2vxg-569j), OpenTelemetry.Exporter.Jaeger 1.3.1 (moderate, GHSA-38h3-2333-qx47), and OpenTelemetry.Instrumentation.AspNetCore plus OpenTelemetry.Instrumentation.Http 1.0.0-rc9 (moderate, GHSA-vh2m-22xx-q94f). These are inherited main-branch findings; the current develop graph contains their updated or replacement packages.

NuGet lists newer major versions for Serilog.AspNetCore, Serilog.Settings.Configuration, Serilog.Sinks.Grafana.Loki, Swashbuckle.AspNetCore and NUnit on `develop`. Defer those major upgrades until after the public preview and review them individually for .NET 10 compatibility. The direct OpenTelemetry HTTP and ASP.NET Core instrumentation references had no call sites and were removed after a clean restore, the full 373-test regression suite, and privacy checks passed. The configured OTLP exporter remains; `Tracing.cs` documents why automatic HTTP instrumentation is excluded to avoid collecting request paths, query keys, user agents and exception events. Current transitive servicing candidates include Microsoft.Extensions 10.0.16, FSharp.Core 10.1.405 and Microsoft.OpenApi 2.13.1; no direct overrides were added. `prometheus-net` 8.2.1 pins Microsoft.Extensions.Http 3.1.0 and Microsoft.Extensions.ObjectPool 7.0.0, so do not override those beyond the parent constraints.

## Priority 2A — build-time OpenAPI dependency

PR Check #15 found CVE-2026-49451 in the SDK build stage on both architectures. The Swashbuckle.AspNetCore 10.3.1 metapackage pulled in Microsoft.Extensions.ApiDescription.Server 10.0.0. Its GetDocument.Insider tool bundled Microsoft.OpenApi 2.0.0 outside the runtime NuGet graph. A clean NuGet advisory report alone cannot verify the contents of that tool.

ALS has no consumer for build-time documents. `src/Api/Api.csproj` now references Swashbuckle.AspNetCore.Swagger, Swashbuckle.AspNetCore.SwaggerGen and Swashbuckle.AspNetCore.SwaggerUI directly. All three retain their MIT license and version 10.3.1. Only `src/Api/packages.lock.json` and `src/UnitTests/packages.lock.json` lose the metapackage and generator. Microsoft.OpenApi remains transitive at 2.7.5. XML file generation and runtime comment loading in `src/Api/Program.cs` are unchanged.

For local verification, compare the complete Swagger v1 JSON and UI assets with the baseline with REST disabled and enabled. Check the upload summary from XML comments, route visibility, schemas and absence of synthetic credentials. Inspect a fresh package cache, resolved assets and publish outputs for the removed tool. On hosted AMD64 and ARM64 builds, review both the SDK build stage and final image CycloneDX inventories and full Trivy vulnerability and secret reports. Confirm the embedded copy and CVE are gone and review remaining findings independently. Priority 1 functional acceptance leaves all security gates in force.

## Container dependency servicing

The reviewed multi-platform image references are:

| Image | Index digest | AMD64 child | ARM64 child |
|---|---|---|---|
| `mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled` | `sha256:b0d2fb5222beaf8dd6501192a8cafbef42a04fcfcc72602ecd4c4e756aacc2fb` | `sha256:3c19f5c67f312e0ce43eb0c486ec94491bcf4f0dba8a817caaac5cf1896e2f84` | `sha256:cf94e48982039a7977f2b6f2883381a297f7fa3e9c9934d3b4ec6e66489cd755` |
| `mcr.microsoft.com/dotnet/sdk:10.0.405-noble` | `sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60` | `sha256:18f02aea0d72255a99c7477c33cd4455edc1aa2bc610ac60278fe56d0880d9ca` | `sha256:5dd961a2b035edcc3f808761686e6ef00cf877e15bd14cd634666e6aae277808` |

Review the weekly Docker Dependabot PRs against the current .NET servicing release, confirm the new manifest lists AMD64 and ARM64, and review each child digest. Run container regression tests, SBOM generation and the complete Trivy vulnerability/secret scan before merging. Do not merge an update with unresolved findings to preserve a green check.

`src/Directory.Build.props` enables a committed `packages.lock.json` for each project and includes Windows x64, Linux x64 and Linux ARM64 runtime targets. CI restores the four-project solution using `--locked-mode`. The Docker build performs one locked restore before publishing the requested target architecture. When changing package references or runtime identifiers, restore all projects without locked mode, review all lockfile diffs, restore again in locked mode for each supported RID, run the full regression suite and vulnerability audit, and keep every lockfile in the same change.

The runtime is the plain Noble chiseled ASP.NET image and has no shell, ICU, tzdata, util-linux or mutable package-manager step. Existing application code uses invariant parsing and UTC, and the system CA bundle remains available for normal HTTPS validation. The API starts directly as numeric UID/GID 1017. The build stage prepares persistent writable paths `/app/data` and `/app/output`; mounted configuration remains read-only at `/app/configuration.local.json`. Use chiseled-extra only if a verified runtime requirement for ICU, timezone data or the C++ runtime is added.

The final-image scanner is `aquasec/trivy:0.77.0` pinned to `sha256:6c905f47039ccead7e05e9c452b9a880e02d5a410d7eb6b70fa71fd9f7f54a36`. For each architecture, CI writes CycloneDX SBOMs and JSON reports for the built application/runtime image and the actual SDK build stage after exact-version Noble fixes for curl, libcurl3t64-gnutls, libcurl4t64 and libexpat1. These direct version pins do not freeze the APT index, package metadata, mirrors or any additional package selected to satisfy dependencies; availability can also change. They make the intended direct servicing delta explicit and fail if a pinned version is unavailable, but do not provide a fully reproducible package transaction. Claim byte-reproducible remediation only after using a dated signed Ubuntu snapshot or an internal immutable mirror and recording/verifying package hashes. The scanner covers all severities and secrets, does not ignore unfixed findings or suppress severities, and preserves all scan exit codes. The `Microsoft.Bcl.Cryptography` finding in the SDK's bundled `dotnet-user-jwts` remains visible. Seven-day artifacts include histories, image inspect metadata, digest inputs and scanner stderr logs; secret match text is removed from retained JSON while rule/severity/location metadata remains. A failed or unavailable scanner is incomplete verification and blocks acceptance; image publication remains a separate approval. Update the scanner tag and digest together after reviewing a maintained Trivy release; the Docker dependency ecosystem does not discover image references embedded in workflow shell commands.
