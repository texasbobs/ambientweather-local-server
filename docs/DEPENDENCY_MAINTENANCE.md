# Dependency maintenance

Dependabot checks NuGet, Docker base images, Bundler and GitHub Actions weekly and opens bounded pull requests. Each update needs human review before merge.

The CI restore uses .NET NuGet auditing and reports known package advisories. Treat those warnings as review findings; they do not currently fail the build. The automatic NuGet dependency submission has passed its hosted workflow. Dependency graph, Dependabot alerts and security update settings are enabled. Reconcile existing vulnerability findings before release. CodeQL is enabled, but its coverage of modernized code still needs verification.

For each proposal, check the upstream release notes, security advisories, supported .NET target, Windows/Linux/ARM64/Docker effects, transitive changes, license compatibility and lockfiles. Run the complete unfiltered regression suite and privacy checks. Review runtime and package contents when relevant. Separate security urgency from authorization to publish.

Do not auto-merge updates or merge solely because Dependabot or CI is green. Each update needs normal human review, the full regression checks and privacy validation. Do not put credentials in package feeds, workflow logs or build arguments. Maintainers should review Dependabot alerts and GitHub security advisories regularly.

## NuGet audit snapshot — 2026-12-30

The .NET 10 `develop` snapshot was restored from NuGet.org for the complete solution and the separate WebUI project using SDK 10.0.405. NuGet vulnerability metadata was available and no `NU1900` warnings were emitted. The vulnerability and deprecation scans found zero vulnerable or deprecated packages on `develop`.

The separately restored .NET 6 `main` snapshot still reports seven vulnerable packages: Newtonsoft.Json 12.0.2 (high, GHSA-5crp-9r3c-p9vr), System.Text.Json 6.0.6 (high, GHSA-8g4q-xg66-9fp4), Microsoft.AspNetCore.Components 6.0.9 (moderate, GHSA-3fx3-85r4-8j3w), OpenTelemetry.Api 1.3.1 (moderate, GHSA-g94r-2vxg-569j), OpenTelemetry.Exporter.Jaeger 1.3.1 (moderate, GHSA-38h3-2333-qx47), and OpenTelemetry.Instrumentation.AspNetCore plus OpenTelemetry.Instrumentation.Http 1.0.0-rc9 (moderate, GHSA-vh2m-22xx-q94f). These are inherited main-branch findings; the current develop graph contains their updated or replacement packages.

NuGet lists newer major versions for Serilog.AspNetCore, Serilog.Settings.Configuration, Serilog.Sinks.Grafana.Loki, Swashbuckle.AspNetCore and NUnit on `develop`. Defer those major upgrades until after the public preview and review them individually for .NET 10 compatibility. The two direct OpenTelemetry HTTP and ASP.NET Core instrumentation references have no call sites and are not needed for the configured OTLP exporter; remove them only with regression and privacy verification. Avoid direct overrides for transitive packages unless the parent package's dependency range permits them.
