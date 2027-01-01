# Phase 1 — .NET 10 modernization

December 24, 2026 · `develop` · starting HEAD `6165c05424339e0e827a8158719b796150f8370a` (phase-0-baseline)

**The four-project solution builds on Windows and Ubuntu.** The published Linux x64 API passed the Phase 0 comparisons, including the expected failures. All five project files target net10.0. The separate WebUI still cannot compile. This review does not establish Windows execution, physical ARM64 operation or Docker deployment readiness.

## Operator impact

- Local uploads remain GET `/api/ambientweather/metrics`. Default binding remains `http://*:8080`. No credentials or local configuration file are required. Prometheus, tracing and cloud enrichment remain off by default. The example file explicitly opts in.
- **Tracing users must change their collector configuration.** The [legacy Jaeger exporter](https://www.nuget.org/packages/OpenTelemetry.Exporter.Jaeger) is deprecated and affected by [GHSA-38h3-2333-qx47](https://github.com/advisories/GHSA-38h3-2333-qx47). The replacement sends OTLP HTTP/Protobuf to `/v1/traces`. Configure an OTLP receiver on the existing AgentHost and AgentPort keys. The example now uses 4318. An old explicit UDP port such as 6831 will not work. The stored default port remains null, with an exporter fallback of 4318. See [configuration](../user-documentation/configuration/json.md). No trace export occurs with tracing disabled.
- The Docker publish is framework-dependent on the ASP.NET 10 runtime image. Native framework-dependent installs need ASP.NET Core Runtime 10 for the target architecture. Use a serviced [LTS SDK](https://learn.microsoft.com/en-us/dotnet/articles/core/versions/lts-current) for development. The existing .NET 6 baseline environment is separate and unchanged.

## Dependency review and decisions

The pre-edit inventory combined the five project files with their existing Windows Phase 0 project.assets.json files. The post-edit snapshot used restored Windows graphs before RID-specific publishing. These are restore-time package versions, not a lockfile or a list of assemblies actually loaded. Distinct package/version pairs across the projects fell from 103 to 70. No prerelease direct versions were selected. Tables below include the project-specific transitive inventory.

| Area | Decision and compatibility risk |
|---|---|
| ASP.NET Core and OpenAPI | Use Microsoft.AspNetCore.App in Common for HTTP abstractions and framework JSON. Removed the obsolete standalone 2.2 HTTP reference, old logging and System.Text.Json pins. Updated the [Swashbuckle v10 namespace](https://github.com/domaindrivendev/Swashbuckle.AspNetCore/blob/master/docs/migrating-to-v10.md). Preserved the RFC 7231 validation error type URL after an initial replay exposed the new RFC 9110 default. Swagger endpoints were checked, not byte-identical generated schemas. |
| Outbound HTTP | [Flurl 4](https://flurl.dev/docs/upgrade/) removed the old factory/configuration API and changed its serializer. Retained Newtonsoft.Json via the Flurl companion and an explicit patched version to avoid changing cloud DTO conversion implicitly. The API's default client retains timeout and redirect settings. The separate Polly path uses middleware and the existing policy model. Shared event code avoids duplicate client and request logging. The old custom factory can no longer inherit the removed Flurl base. The release-check package was upgraded to its Flurl 4 line. Authenticated cloud payloads and retry behavior were not exercised. |
| OpenTelemetry | Moved rc9 hosting and instrumentation to stable WithTracing and typed enrichment callbacks. The exporter transport change above is intentional. Existing custom telemetry enrichment and handling of sensitive queries still require the separate Phase 2 review. |
| Monitoring | Centralized shared references in Common. [prometheus-net 8](https://github.com/prometheus-net/prometheus-net/releases) adds automatic instrumentation. Suppressed the new meter, event counter and internal debug families while retaining the original process collector and explicit DotNetRuntime debug option. Weather handler and gauge definitions were untouched. |
| Logging | Updated Serilog hosting and configuration reader APIs while retaining Observability:Serilog and sink names. Local smoke receivers got Loki JSON and OTLP Protobuf and the file sink wrote output. This verifies transport, not production dashboards or backend processing. |
| Tests | Adopted [NUnit 4 constraints](https://docs.nunit.org/articles/nunit/release-notes/Nunit4.0-MigrationGuide.html) for the same assertions and cases. Removed FluentAssertions instead of taking a [major license change](https://fluentassertions.com/introduction), and removed unused Moq, Moq.AutoMock and JsonFlatFileDataStore. No new weather tests or Phase 2 behavior were introduced. |
| WebUI | Retargeted the excluded project, modernized its references and Serilog calls, and supplied MudBlazor list type parameters. Its absent response contracts and API routes predate this migration. No placeholder contracts, UI functionality or routes were added. |
| CI and containers | PR validation now selects SDK 10.0.x with updated checkout/setup actions. Docker uses the [Ubuntu-based .NET 10 images](https://learn.microsoft.com/en-us/dotnet/core/compatibility/containers/10.0/default-images-use-ubuntu), the builder's native platform and TARGETARCH for the apphost. Existing entrypoint, optional profiler, container command and port choices remain. No workflow or registry publishing was triggered. |

The legacy Jaeger package is explicitly unmaintained. Other low-update-frequency packages, including the release helper, runtime collector and Newtonsoft adapter, warrant ongoing review. No evidence established that all such packages are abandoned. Some dependencies target older compatible TFMs. The release helper ships a net6.0 assembly and the runtime collector includes net6.0 assets. Both loaded in the tested server. Core and UnitTests restore older Extensions.Http and ObjectPool references transitively. These did not appear as separate packages in the tested UnitTests runtime deps file. Shared framework and package versions can differ.

## Verification results

SDK 10.0.405, ASP.NET Core and .NET runtime 10.0.16, Windows x64 and Ubuntu 22.04 x64 under WSL 2. Installed the official Linux SDK in `$HOME/.dotnet10` after SHA-512 verification against Microsoft's release metadata. Linux checks used a separate copy of the current src tree excluding bin and obj. The original baseline workspace, live capture and committed fixtures were not used as build output directories.

| Check | Result |
|---|---|
| Windows restore and non-incremental Debug solution build | Passed, 2 warnings and 0 errors. Editor MSBuild injection variables cleared for the test process only |
| Windows win-x64 Release publish | Passed. Windows Application Control blocked loading Api.dll with 0x800711C7. No successful Windows execution claimed and no security policy changes |
| Ubuntu restore and non-incremental Debug solution build | Passed, 2 warnings and 0 errors |
| WSL NUnit | Adapter 6.4.0 discovered 16 of 16. Final TRX confirmed 16 executed and passed, 0 failed, skipped, aborted or timed out. 0.5933 seconds runner time |
| Standalone WebUI | Restore succeeded. Windows build failed with 10 CS0246 diagnostics for SettingsGetResponse and SystemInfoGetResponse in ApiClient.cs, About.razor and Index.razor. Other pre-existing missing bootstrap symbols may surface later |
| Linux Release publish | Both Docker-style architecture arguments succeeded. file identified an x86-64 ELF apphost for amd64 and an AArch64 ELF for arm64. Only the x64 apphost was executed |
| Docker and CI | Neither Docker nor Podman was available on Windows or Ubuntu. No daemon socket in Ubuntu. No image build, container run, remote CI or physical Pi test |
| Dependency checks | NuGet.org direct and transitive vulnerability and deprecation queries found no flagged packages in any of the five restored projects. WSL solution vulnerability check also clean |

Warnings on both solution builds were CS8629 at `src/Core/MetricsHandlers/PrometheusMetrics/PrometheusHandler.cs:738` (original soil channel defect) and CS8619 at `src/Core/Settings/FileBasedSettingsService.cs:31` (nullable cache return annotation). Neither implementation was modified. A successful incremental build alone may omit these diagnostics.

### Replay results

The published Linux x64 apphost ran in new working directories. The comparison used [all six committed synthetic groups](fixtures/runtime/synthetic/requests-responses.json) and the [16 hardware fixtures](fixtures/runtime/hardware/ws5000/observations.jsonl). Normal runs used loopback listeners. Offline runs used a temporary network namespace with only loopback. No live console traffic or real cloud credentials were used.

| Probe | Outcome |
|---|---|
| 51 synthetic cases | 10 defaults, 32 online, 4 isolated, 2 missing keys, 2 CLI override and 1 debug. All statuses, recorded Content-Type, Allow and Location matched. Compared available bodies after normalizing validation trace IDs and parsing JSON. Large bodies marked omitted in Phase 0 were excluded from body equality |
| Weather samples | 25 post-request comparisons against cumulative expected weather samples matched by family, label pairs and value, including 92 debug-group series. Malformed input, stale values, range handling, numeric spelling in exposed samples and partial updates retained baseline behavior |
| Prometheus | All 43 online family names, types and label schemas matched the final baseline. HTTP series label sets and HTTP and thread pool histogram bucket labels matched. Debug added the original three diagnostic families. Offline also exposed 43 families. Two GC families had generation-labeled samples where the earlier immediate offline capture had only descriptors. Their populated labels match the online baseline |
| Configuration | JSON overridden by prefixed environment settings, then CLI over environment. Bare isolated port 8080 weather GET returned 200 and scrape 404. Enabling enrichment without keys still allowed ingestion. Negative unsigned polling interval still aborted startup |
| Offline | Published server listened in approximately 0.5 seconds under immediate route failure. Complete, partial, malformed and recovery requests returned 200, 200, 400 and 200. The synchronous GitHub release check still exists. Slow network failure was not tested |
| Hardware | 16 of 16 returned HTTP 400 with the original Lightning_Distance error on 27. The weather samples remained unchanged after each rejected request. This is evidence of compatibility with the original defect, not WS-5000 support |

Weather units are unchanged in the metric definitions and matched samples. Values such as process memory, GC events, latency, runtime version, timestamps generated by the host and trace IDs are expected to vary. The original soil-channel 500, lightning enum rejection, stale and out-of-order data handling, passkey fallback, startup release check and legacy Docker permission/configuration concerns remain documented in the [Phase 0 review](PHASE0_COMPLETION.md) and linked reports. They were not repaired here.

### Security scope

The [five baseline advisories](BASELINE_REPORT.md) involved Newtonsoft.Json, System.Text.Json, OpenTelemetry.Api, Jaeger and the two instrumentation packages. The updated graphs replace or upgrade the affected versions. This is a NuGet advisory snapshot, not a guarantee of exploitability or safety. It excludes the Ruby documentation bundle, base OS, external profiler image, container layers and unexercised cloud services. The earlier Nokogiri and unpinned profiler concerns remain outside this .NET-only upgrade.

### Reproduce build and package checks

From the repository root with the .NET 10 SDK selected, use the following in a development workspace. Run tests under Ubuntu. Select a separate publish directory for each architecture.

~~~bash
s=src/AmbientWeatherLocalServer.sln
dotnet restore "$s"
dotnet build "$s" -c Debug --no-restore --no-incremental
dotnet test "$s" -c Debug --no-build --logger 'console;verbosity=normal' --logger 'trx;LogFileName=phase1.trx'
dotnet build src/WebUI/WebUI.csproj
for target in "$s" src/WebUI/WebUI.csproj; do
  dotnet package list --project "$target" --include-transitive --vulnerable --no-restore
  dotnet package list --project "$target" --include-transitive --deprecated --no-restore
done
for arch in amd64 arm64; do
  dotnet publish src/Api/Api.csproj -c Release -a "$arch" --no-self-contained -o "$HOME/als-publish/$arch"
done
~~~

For replay, start one fresh server per group following the [runtime baseline](RUNTIME_BASELINE.md). Send the recorded methods, targets, headers and bodies in order without redirect following. Compare the weather scrape after each case carrying weatherAddedOrChanged. Send the hardware targets to the isolated process and check the entire weather set before and after each failure. No test harness or runtime artifacts were added to the application.

## Dependency inventory

Project code letters are **A** Api, **C** Core, **M** Common, **T** UnitTests and **W** WebUI. A dash indicates no reference in that category. A package may be direct in one project and transitive in another.

### Direct references

| NuGet package | Phase 0 | Phase 1 |
|---|---|---|
| FluentAssertions | 6.7.0 (T) | — |
| Flurl | 3.0.6 (W) | 4.0.0 (W) |
| Flurl.Http | 3.2.4 (MW) | 4.0.2 (MW) |
| Flurl.Http.Newtonsoft | — | 0.9.1 (M) |
| JsonFlatFileDataStore | 2.3.0 (M) | — |
| Microsoft.AspNetCore.Http.Abstractions | 2.2.0 (M) | — |
| Microsoft.Extensions.Logging | 6.0.0 (W) | — |
| Microsoft.NET.Test.Sdk | 17.3.2 (T) | 18.13.0 (T) |
| Moq | 4.18.2 (T) | — |
| Moq.AutoMock | 3.4.0 (T) | — |
| MudBlazor | 6.0.17 (W) | 9.17.0 (W) |
| Newtonsoft.Json | — | 13.0.4 (M) |
| NUnit | 3.13.3 (T) | 4.6.1 (T) |
| NUnit3TestAdapter | 4.2.1 (T) | 6.4.0 (T) |
| OpenTelemetry.Exporter.Jaeger | 1.3.1 (AMW) | — |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | — | 1.22.0 (M) |
| OpenTelemetry.Extensions.Hosting | 1.0.0-rc9 (AMW) | 1.22.0 (M) |
| OpenTelemetry.Instrumentation.AspNetCore | 1.0.0-rc9 (AMW) | 1.22.0 (M) |
| OpenTelemetry.Instrumentation.Http | 1.0.0-rc9 (AMW) | 1.22.0 (M) |
| Philosowaffle.Capability.ReleaseChecks | 1.0.0 (A) | 2.0.0 (A) |
| Polly | 7.2.3 (M) | 8.9.1 (M) |
| prometheus-net | 6.0.0 (AMW) | 8.2.1 (M) |
| prometheus-net.AspNetCore | 6.0.0 (M) | 8.2.1 (M) |
| prometheus-net.DotNetRuntime | 4.3.0 (AMW) | 4.4.1 (M) |
| Serilog | 2.12.0 (M) | 4.4.2 (M) |
| Serilog.AspNetCore | 6.0.1 (AW) | 10.0.0 (AW) |
| Serilog.Enrichers.Span | 2.3.0 (AW) | 3.1.0 (AW) |
| Serilog.Settings.Configuration | 3.4.0 (AW) | 10.0.1 (AW) |
| Serilog.Sinks.Console | 4.1.0 (AW) | 6.1.2 (AW) |
| Serilog.Sinks.File | 5.0.0 (AW) | 8.0.0 (AW) |
| Serilog.Sinks.Grafana.Loki | 8.0.1 (AW) | 9.0.2 (AW) |
| Swashbuckle.AspNetCore | 6.4.0 (A) | 10.3.1 (A) |
| System.Text.Json | 6.0.6 (M) | — |

### Transitive references

| NuGet package | Phase 0 | Phase 1 |
|---|---|---|
| Castle.Core | 5.1.0 (T) | — |
| Flurl | 3.0.6 (ACMT) | 4.0.0 (ACMT) |
| Flurl.Http | 3.2.4 (ACT) | 4.0.2 (ACT) |
| Flurl.Http.Newtonsoft | — | 0.9.1 (ACTW) |
| FSharp.Core | — | 10.1.301 (AW) |
| JsonFlatFileDataStore | 2.3.0 (ACTW) | — |
| Microsoft.ApplicationInsights | — | 2.23.0 (T) |
| Microsoft.AspNetCore.App.Internal.Assets | — | 10.0.16 (W) |
| Microsoft.AspNetCore.Authorization | 6.0.9 (W) | — |
| Microsoft.AspNetCore.Components | 6.0.9 (W) | — |
| Microsoft.AspNetCore.Components.Analyzers | 6.0.9 (W) | — |
| Microsoft.AspNetCore.Components.Forms | 6.0.9 (W) | — |
| Microsoft.AspNetCore.Components.Web | 6.0.9 (W) | — |
| Microsoft.AspNetCore.Http.Abstractions | 2.2.0 (ACTW) | — |
| Microsoft.AspNetCore.Http.Features | 2.2.0 (ACMTW) | — |
| Microsoft.AspNetCore.Metadata | 6.0.9 (W) | — |
| Microsoft.CodeCoverage | 17.3.2 (T) | 18.13.0 (T) |
| Microsoft.CSharp | 4.5.0 (ACMTW) | — |
| Microsoft.Extensions.ApiDescription.Server | 6.0.5 (A) | 10.0.0 (A) |
| Microsoft.Extensions.Caching.Abstractions | 7.0.0 (A) | — |
| Microsoft.Extensions.Caching.Memory | 7.0.0 (A) | — |
| Microsoft.Extensions.Configuration | 3.1.9 (CMT), 3.1.0 (AW) | 10.0.0 (CT) |
| Microsoft.Extensions.Configuration.Abstractions | 3.1.9 (CMT), 3.1.8 (AW) | 10.0.0 (CT) |
| Microsoft.Extensions.Configuration.Binder | 3.1.9 (CMT), 3.1.0 (AW) | 10.0.0 (CT) |
| Microsoft.Extensions.Configuration.EnvironmentVariables | — | 10.0.0 (CT) |
| Microsoft.Extensions.DependencyInjection | 3.1.9 (CMT), 5.0.0 (A), 6.0.0 (W) | 10.0.0 (CT) |
| Microsoft.Extensions.DependencyInjection.Abstractions | 3.1.9 (CMT), 7.0.0 (A), 6.0.0 (W) | 10.0.0 (CT) |
| Microsoft.Extensions.DependencyModel | 3.0.0 (AW) | 10.0.0 (AW), 8.0.2 (T) |
| Microsoft.Extensions.Diagnostics.Abstractions | — | 10.0.0 (CT) |
| Microsoft.Extensions.FileProviders.Abstractions | 2.1.0 (CMT), 3.1.8 (AW) | 10.0.0 (CT) |
| Microsoft.Extensions.Hosting.Abstractions | 2.1.0 (CMT), 3.1.8 (AW) | 10.0.0 (CT) |
| Microsoft.Extensions.Http | 3.1.9 (ACMTW) | 3.1.0 (CT) |
| Microsoft.Extensions.Logging | 3.1.9 (CMT), 5.0.0 (A) | 10.0.0 (CT) |
| Microsoft.Extensions.Logging.Abstractions | 3.1.9 (CMT), 7.0.0 (A), 6.0.2 (W) | 10.0.0 (CT) |
| Microsoft.Extensions.Logging.Configuration | 3.1.0 (ACMTW) | 10.0.0 (CT) |
| Microsoft.Extensions.ObjectPool | — | 7.0.0 (CT) |
| Microsoft.Extensions.Options | 3.1.9 (CMT), 7.0.0 (A), 6.0.0 (W) | 10.0.0 (CT) |
| Microsoft.Extensions.Options.ConfigurationExtensions | 3.1.0 (ACMTW) | 10.0.0 (CT) |
| Microsoft.Extensions.Primitives | 3.1.9 (CMT), 7.0.0 (A), 6.0.0 (W) | 10.0.0 (CT) |
| Microsoft.JSInterop | 6.0.9 (W) | — |
| Microsoft.NETCore.Platforms | 2.1.2 (ACMTW) | — |
| Microsoft.OpenApi | 1.2.3 (A) | 2.7.5 (A) |
| Microsoft.Testing.Extensions.Telemetry | — | 2.5.3 (T) |
| Microsoft.Testing.Extensions.TrxReport.Abstractions | — | 2.5.3 (T) |
| Microsoft.Testing.Extensions.VSTestBridge | — | 2.5.3 (T) |
| Microsoft.Testing.Platform | — | 2.5.3 (T) |
| Microsoft.Testing.Platform.MSBuild | — | 2.5.3 (T) |
| Microsoft.TestPlatform.AdapterUtilities | — | 18.12.0 (T) |
| Microsoft.TestPlatform.ObjectModel | 17.3.2 (T) | 18.13.0 (T) |
| Microsoft.TestPlatform.TestHost | 17.3.2 (T) | 18.13.0 (T) |
| NETStandard.Library | 2.0.0 (T) | — |
| Newtonsoft.Json | 12.0.2 (ACMTW) | 13.0.4 (ACTW) |
| NuGet.Frameworks | 5.11.0 (T) | — |
| OpenTelemetry | 1.3.1 (ACMTW) | 1.22.0 (ACMTW) |
| OpenTelemetry.Api | 1.3.1 (ACMTW) | 1.22.0 (ACMTW) |
| OpenTelemetry.Api.ProviderBuilderExtensions | — | 1.22.0 (ACMTW) |
| OpenTelemetry.Exporter.Jaeger | 1.3.1 (CT) | — |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | — | 1.22.0 (ACTW) |
| OpenTelemetry.Extensions.Hosting | 1.0.0-rc9 (CT) | 1.22.0 (ACTW) |
| OpenTelemetry.Instrumentation.AspNetCore | 1.0.0-rc9 (CT) | 1.22.0 (ACTW) |
| OpenTelemetry.Instrumentation.Http | 1.0.0-rc9 (CT) | 1.22.0 (ACTW) |
| Polly | 7.2.3 (ACTW) | 8.9.1 (ACTW) |
| Polly.Core | — | 8.9.1 (ACMTW) |
| prometheus-net | 6.0.0 (CT) | 8.2.1 (ACTW) |
| prometheus-net.AspNetCore | 6.0.0 (ACTW) | 8.2.1 (ACTW) |
| prometheus-net.DotNetRuntime | 4.3.0 (CT) | 4.4.1 (ACTW) |
| Serilog | 2.12.0 (ACTW) | 4.4.2 (ACTW) |
| Serilog.Extensions.Hosting | 5.0.1 (AW) | 10.0.0 (AW) |
| Serilog.Extensions.Logging | 3.1.0 (AW) | 10.0.0 (AW) |
| Serilog.Formatting.Compact | 1.1.0 (AW) | 3.0.0 (AW) |
| Serilog.Sinks.Debug | 2.0.0 (AW) | 3.0.0 (AW) |
| Swashbuckle.AspNetCore.Swagger | 6.4.0 (A) | 10.3.1 (A) |
| Swashbuckle.AspNetCore.SwaggerGen | 6.4.0 (A) | 10.3.1 (A) |
| Swashbuckle.AspNetCore.SwaggerUI | 6.4.0 (A) | 10.3.1 (A) |
| System.Collections.Immutable | 1.4.0 (ACMTW) | — |
| System.Configuration.ConfigurationManager | 4.4.0 (T) | — |
| System.Diagnostics.DiagnosticSource | 6.0.0 (ACMTW) | 11.0.0 (ACMTW) |
| System.Diagnostics.EventLog | 6.0.0 (T) | — |
| System.IO.Pipelines | 6.0.3 (W) | — |
| System.Reflection.Emit.Lightweight | 4.7.0 (ACMTW) | — |
| System.Reflection.Metadata | 1.6.0 (T) | — |
| System.Runtime.CompilerServices.Unsafe | 6.0.0 (ACMTW) | — |
| System.Security.Cryptography.ProtectedData | 4.4.0 (T) | — |
| System.Text.Encoding.CodePages | 4.5.1 (ACMTW) | — |
| System.Text.Encodings.Web | 6.0.0 (ACMTW) | — |
| System.Text.Json | 6.0.6 (ACTW) | — |
| System.Threading.Tasks.Extensions | 4.5.3 (ACMTW) | — |

## Changed files

- `.github/workflows/pr_check.yml`
- `CHANGELOG.md`
- `project-docs/ROADMAP.md`
- `api.configuration.example.json`
- `docker/Dockerfile`
- `project-docs/PHASE1_MODERNIZATION.md`
- `user-documentation/configuration/json.md`
- `user-documentation/installation/source.md`
- `src/Api/Api.csproj`
- `src/Api/Program.cs`
- `src/Common/Common.csproj`
- `src/Common/FlurlConfiguration.cs`
- `src/Common/Http/FlurlConfiguration.cs`
- `src/Common/Http/PollyHttpClientFactory.cs`
- `src/Common/Observe/Tracing.cs`
- `src/Core/Core.csproj`
- `src/UnitTests/Common/ConfigurationTests.cs`
- `src/UnitTests/UnitTests.csproj`
- `src/WebUI/Pages/About.razor`
- `src/WebUI/Program.cs`
- `src/WebUI/WebUI.csproj`
