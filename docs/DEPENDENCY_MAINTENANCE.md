# Dependency maintenance

Dependabot checks NuGet, Docker base images, Bundler and GitHub Actions weekly and opens bounded pull requests. Each update needs human review before merge.

The CI restore uses .NET NuGet auditing and reports known package advisories. Treat those warnings as review findings; they do not currently fail the build. The automatic NuGet dependency submission has passed its hosted workflow. Dependency graph, Dependabot alerts and security update settings are enabled. Reconcile existing vulnerability findings before release. CodeQL is enabled, but its coverage of modernized code still needs verification.

For each proposal, check the upstream release notes, security advisories, supported .NET target, Windows/Linux/ARM64/Docker effects, transitive changes, license compatibility and lockfiles. Run the complete unfiltered regression suite and privacy checks. Review runtime and package contents when relevant. Separate security urgency from authorization to publish.

Do not auto-merge updates or merge solely because Dependabot or CI is green. Each update needs normal human review, the full regression checks and privacy validation. Do not put credentials in package feeds, workflow logs or build arguments. Maintainers should review Dependabot alerts and GitHub security advisories regularly.

## NuGet audit snapshot — 2026-12-30

The .NET 10 `develop` snapshot was restored from NuGet.org for the complete solution and the separate WebUI project using SDK 10.0.405. NuGet vulnerability metadata was available and no `NU1900` warnings were emitted. The vulnerability and deprecation scans found zero vulnerable or deprecated packages on `develop`.

The separately restored .NET 6 `main` snapshot still reports seven vulnerable packages: Newtonsoft.Json 12.0.2 (high, GHSA-5crp-9r3c-p9vr), System.Text.Json 6.0.6 (high, GHSA-8g4q-xg66-9fp4), Microsoft.AspNetCore.Components 6.0.9 (moderate, GHSA-3fx3-85r4-8j3w), OpenTelemetry.Api 1.3.1 (moderate, GHSA-g94r-2vxg-569j), OpenTelemetry.Exporter.Jaeger 1.3.1 (moderate, GHSA-38h3-2333-qx47), and OpenTelemetry.Instrumentation.AspNetCore plus OpenTelemetry.Instrumentation.Http 1.0.0-rc9 (moderate, GHSA-vh2m-22xx-q94f). These are inherited main-branch findings; the current develop graph contains their updated or replacement packages.

NuGet lists newer major versions for Serilog.AspNetCore, Serilog.Settings.Configuration, Serilog.Sinks.Grafana.Loki, Swashbuckle.AspNetCore and NUnit on `develop`. Defer those major upgrades until after the public preview and review them individually for .NET 10 compatibility. The direct OpenTelemetry HTTP and ASP.NET Core instrumentation references had no call sites and were removed after a clean restore, the full 373-test regression suite, and privacy checks passed. The configured OTLP exporter remains; `Tracing.cs` documents why automatic HTTP instrumentation is excluded to avoid collecting request paths, query keys, user agents and exception events. Current transitive servicing candidates include Microsoft.Extensions 10.0.16, FSharp.Core 10.1.405 and Microsoft.OpenApi 2.13.1; no direct overrides were added. `prometheus-net` 8.2.1 pins Microsoft.Extensions.Http 3.1.0 and Microsoft.Extensions.ObjectPool 7.0.0, so do not override those beyond the parent constraints. The separate WebUI build currently fails on missing `SettingsGetResponse` and `SystemInfoGetResponse` types; the failure reproduces from the committed baseline and is unrelated to this dependency removal.

## Container dependency servicing

The reviewed multi-platform image references are:

| Image | Index digest | AMD64 child | ARM64 child |
|---|---|---|---|
| `mcr.microsoft.com/dotnet/aspnet:10.0.16-noble` | `sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb` | `sha256:3ffdf0657148df352d2154424a051dc1db6be4ace53f55399a683ca78d44d2d6` | `sha256:f8e536c17935307981375d303ba99678cafe6190df09dda9278914eee4d3a72a` |
| `mcr.microsoft.com/dotnet/sdk:10.0.405-noble` | `sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60` | `sha256:18f02aea0d72255a99c7477c33cd4455edc1aa2bc610ac60278fe56d0880d9ca` | `sha256:5dd961a2b035edcc3f808761686e6ef00cf877e15bd14cd634666e6aae277808` |

Review the weekly Docker Dependabot PRs against the current .NET servicing release, confirm the new manifest lists AMD64 and ARM64, and review each child digest. Run container regression tests, SBOM generation and the complete Trivy vulnerability/secret scan before merging. Do not merge an update with unresolved findings to preserve a green check.

`src/Directory.Build.props` enables a committed `packages.lock.json` for each project and includes Windows x64, Linux x64 and Linux ARM64 runtime targets. CI restores the solution and separate WebUI using `--locked-mode`; the Docker build performs one locked restore before publishing the requested target architecture. When changing package references or runtime identifiers, restore all projects without locked mode, review all lockfile diffs, restore again in locked mode for each supported RID, run the full regression suite and vulnerability audit, and keep every lockfile in the same change.

The runtime has no mutable package-manager install step. Bash, tzdata and util-linux were reviewed and removed: the POSIX entrypoint needs only the shell in the base image, ALS uses UTC, and the API starts directly as numeric UID/GID 1017 without `runuser`. Review this dependency decision if local-time behavior or a privilege transition is introduced. Persistent writable paths remain `/app/data` and `/app/output`; mounted configuration remains read-only at `/app/configuration.local.json`.

The final-image scanner is `aquasec/trivy:0.77.0` pinned to `sha256:6c905f47039ccead7e05e9c452b9a880e02d5a410d7eb6b70fa71fd9f7f54a36`. For each architecture, CI writes CycloneDX SBOMs and JSON reports for the built application/runtime image and the separate SDK base image. It scans all severities and secrets, does not ignore unfixed findings or suppress severities, and preserves all scan exit codes. Before artifacts are retained for seven days, secret match text is removed while rule/severity/location metadata remains. A failed or unavailable scanner is incomplete verification and blocks acceptance; image publication remains a separate approval. Update the scanner tag and digest together after reviewing a maintained Trivy release; the Docker dependency ecosystem does not discover image references embedded in workflow shell commands.
