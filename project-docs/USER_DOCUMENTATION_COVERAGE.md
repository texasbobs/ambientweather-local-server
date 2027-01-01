# Comprehensive user documentation coverage and validation

This is an engineering review artifact for the maintainer-approved single comprehensive pass. It maps approved intent, implementation and user tasks without treating implementation alone as requirements authority. Application behavior, requirement IDs and release gates remain unchanged. Final maintainer visual acceptance is required.

## Capability and distribution matrix

| Public capability | User location | Implementation / decision authority | Verification and limits |
|---|---|---|---|
| Local receiver and configurable ingestion path | user-documentation/weather-station/local.md; user-documentation/installation/setup-ambientweather-console.md | src/Api/Controllers/AmbientWeatherMetricsController.cs; src/Api/IngestionRoute.cs; ALS weather collection requirements | Local synthetic HTTP tests; firmware/menu and optional-sensor coverage remain bounded |
| Explicit station/source admission and freshness | user-documentation/weather-station/multiple-stations.md; user-documentation/weather-station/verification.md | src/Core/Weather/WeatherOptions.cs; WeatherStore.cs; approved independent local/cloud state | Bound examples and existing weather tests |
| Optional cloud collector | user-documentation/integrations/cloud.md | src/Core/AmbientWeatherNetwork; ALS-FUT-003 pre-stable review decision | Disabled synthetic config only; actual credentials/provider not used |
| REST lightweight current and detailed health | user-documentation/integrations/rest.md; user-documentation/reference/api.md | src/Api/Rest/WeatherApi.cs, Contracts.cs, WeatherResponses.cs; approved snapshot decisions | REST regressions and synthetic runtime checks; no freshness cutoff invented |
| Prometheus compatibility metrics | user-documentation/integrations/metrics.md; user-documentation/reference/measurements.md | src/Core/MetricsHandlers/PrometheusMetrics/PrometheusPacketWriter.cs | Mapping inspection; gauge transport units remain different from normalized REST/InfluxDB |
| InfluxDB v2 archive | user-documentation/integrations/influxdb.md | src/Api/Influx/InfluxWriter.cs and LineProtocol.cs; project-docs/INFLUXDB.md | Binding validation and existing synthetic transport regressions; no real token/server |
| ObservingConditions | user-documentation/integrations/observing-conditions.md; user-documentation/reference/alpaca.md | src/Api/Alpaca; project-docs/ALPACA.md | Existing deterministic protocol tests; no new external client acceptance claimed |
| Experimental SafetyMonitor, persistence and client boundary | user-documentation/integrations/safety-monitor.md; user-documentation/configuration/safety.md | src/Core/Safety/Policy.cs, Reservation.cs, SafetyWorker.cs; ALS-SAF-024/026/027/029 and approved scope decisions | Bench example policy parsed against actual validator; existing safety tests; no operational threshold approval |
| Windows x64 package | user-documentation/installation/windows.md | tools/distribution-regression/run.py; ALS-GOV-002 | Naming/content inspected; native Windows commands and published asset checks remain hosted/maintainer tasks |
| Linux x64 package | user-documentation/installation/linux-x64.md | Same package harness and approved simple deployment lifecycle | Isolated local package execution attempted and recorded below |
| Linux ARM64 / Raspberry Pi | user-documentation/installation/linux-arm64.md | Approved supported architecture and physical Pi deferral | Native hosted ARM64 evidence reusable; physical Pi remains unverified |
| Docker AMD64 / ARM64 CLI and Compose | user-documentation/installation/docker.md; user-documentation/installation/compose.md; user-documentation/examples/docker-compose.yaml | docker/Dockerfile; approved distribution/compose deliverable | Syntax/static checks and existing container tests; no local Docker executable or published image assumed |
| Logs, traces, credentials and administration | user-documentation/administration/logging.md; user-documentation/administration/security.md | src/Common/Observe; src/Api/ApplicationHost.cs; SECURITY.md | Binding examples, source inspection, privacy regressions; external log/trace endpoints not used |
| Release identity, download/checksum and upgrade | user-documentation/installation/index.md; user-documentation/administration/upgrading.md; user-documentation/examples/index.md | project-docs/RELEASE_REVIEW.md; tools/release_dry_run.py; approved preview policy | Example names reflect intended assets, not asserted publication; stop/deploy/start only |
| Diagram, search and appearance | user-documentation/introduction/system-architecture.md; shared architecture SVG and theme hooks | Previously accepted presentation and diagram decisions | Byte-preserved SVG; Node appearance checks and generated-site validation; final browser acceptance open |
| Synthetic emulator | user-documentation/examples/index.md | USER_DOCUMENTATION_PLAN.md detailed-design prerequisite | Required deliverable remains blocked on separate design approval; not implemented or advertised as available |

## Public configuration coverage

Every row below maps to the exact user-facing key/pattern table. Common settings are checked against src/Common/Configuration.cs and src/Api/StartupConfiguration.cs; weather against src/Core/Weather/WeatherOptions.cs; safety against src/Core/Safety/Policy.cs. Dynamic third-party Serilog sink arguments are explicitly identified as package-owned contracts, not invented ALS validation rules. The examples are tested through actual binders; external delivery/credentials and operator-selected safety thresholds are separate checks.

| Key or pattern | User reference | Verification |
|---|---|---|
| Api:HostUrl | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Api:IngestionPath | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Documentation:OpenApiEnabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Documentation:SwaggerUIEnabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| AmbientWeather:EnrichFromAmbientWeatherNetwork | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| AmbientWeather:UserApiKey | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| AmbientWeather:ApplicationKey | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| AmbientWeather:PollingFrequencySeconds | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Metrics:Enabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Metrics:EnableDotNetRuntimeDebugMetrics | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Traces:Enabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Traces:AgentHost | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Traces:AgentPort | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:StationLimit | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:MetricIdentityLimit | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Stations | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Stations:N:Id | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Stations:N:LocalMac | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Stations:N:CloudMac | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Stations:N:SingleSenderLocal | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Local:Seconds | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Local:Families:FAMILY | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Cloud:Seconds | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Weather:Cloud:Families:FAMILY | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:RestApi:Enabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:InfluxDB:Enabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:ObservingConditions:Enabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:SafetyMonitor:Enabled | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:InfluxDB:Endpoint | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:InfluxDB:Org | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:InfluxDB:Bucket | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:InfluxDB:TokenFile | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:InfluxDB:AllowInsecureHttp | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:DiscoveryPort | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:ObservingConditions:UniqueId | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:ObservingConditions:DeviceNumber | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:ObservingConditions:Name | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:SafetyMonitor:UniqueId | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:SafetyMonitor:DeviceNumber | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:SafetyMonitor:Name | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:ObservingConditions:StationId | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Integrations:Alpaca:ObservingConditions:Source | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Serilog:Using | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Serilog:MinimumLevel | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Observability:Serilog:WriteTo | user-documentation/configuration/json.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:StationId | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Source | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:State:Directory | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:State:InstallationId | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:State:Revision | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:RequiredSensors:SENSOR:MaxAgeSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:Enabled | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:SilenceSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:EvaluationGapSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:DeliverySeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:ClockToleranceSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:RecoverySeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:ClearObservations | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:StorageCheckSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Timing:StorageTimeoutSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:MinUnsafeSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:RecoverySeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:ClearObservations | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:Trip | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:Clear | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:Exceedances | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:WindowSeconds | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:ImmediateTrip | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |
| Safety:Rules:RULE:DailyIncreaseMm | user-documentation/configuration/safety.md | UserDocumentationExamplesTests; model/policy inspection |

## Measurement and interface completeness

user-documentation/reference/measurements.md covers every declared Fields catalog key using exact rows or bounded numeric channel patterns. tools/test_user_manual.py expands those patterns and checks catalog membership. Output names come from the explicit LineProtocol and WeatherResponses mappings; unsupported Influx fields remain absent. Legacy Prometheus names, type labels and channel ranges are separately matched to PrometheusPacketWriter; they are not inferred from the broad Ambient Weather API field list. Supported catalog fields are not presented as verified local hardware sensor combinations.

REST status/current/health shapes, errors and Alpaca common/measurement/safety members are reconciled against implementation. The user manual avoids the superseded detailed /current example retained in engineering REST_API.md; that engineering document still requires a separately reviewed cleanup. Internal safety proposal history and counts are excluded from user prose.

## Unresolved discrepancies and execution limitations

- **Open pre-preview application remediation:** src/Api/ReleaseCheckService.cs still targets the original upstream releases API. User documentation tells operators to check this fork's Releases manually. Changing this endpoint would be an application change and is outside this task.
- **Open review against ALS-API-010, ALS-SEC-002/008/011/013:** Prometheus legacy macAddress/stationType labels can carry transport identifiers. PrometheusPacketWriter receives transport properties and GetLabels only masks absent values or passkey overlaps. This conflicts with any blanket claim that all metrics use administrative aliases. The manual documents actual exposure and protects scrapes; maintainer review of implementation/privacy intent remains necessary. No behavior was silently changed.
- Local soil temperature wire naming differs from generic upstream soiltempNf documentation: the implemented local DTO properties are SoilTempN. The reference discloses this and does not claim unsupported names or verified optional hardware behavior.
- The installed Serilog sinks accept extensible Args dictionaries. The manual lists supported commonly used arguments and links package contracts. Exhaustive third-party argument validation/default enumeration is not claimed by ALS's own configuration binder.
- The periodic synthetic emulator remains a required deliverable with a prior explicit design approval gate. This comprehensive authoring request does not supply that approved detailed design. Its unavailability is visible in Downloads and Examples.
- No published preview package or image is fabricated. Final release checksums, image pulls and Compose execution require actual publication or equivalent approved hosted evidence. Docker is unavailable locally. Native Windows/ARM64 commands, real console/cloud configuration and external clients require their respective environments.
- No authentic console/Grafana/client screenshots were available; none were fabricated. Visual acceptance must cover desktop/mobile navigation, search, both native schemes, code/tables/admonitions, image readability and preference persistence.

## Validation evidence

Actual results and limitations are recorded below; no test is marked passed merely because its procedure exists. New tests validate downloadable JSON and configuration-guide objects through StartupConfiguration.Load, WeatherPolicy and Policy.Create. Python checks cover nine-section hierarchy, JSON syntax, complete catalog patterns and versioned Compose structure. Both existing documentation workflows execute that coverage check with their existing validators and appearance regressions. No publication permission or trigger is added.


### Executed evidence

- Clean isolated locked Release solution restore/build passed with 0 warnings and 0 errors. NuGet auditing was disabled for the offline restore; this is not dependency advisory qualification. The first unfiltered NUnit run passed 407/407, 0 skipped, including the two new configuration contract tests. The final updated-example unfiltered run also passed 407/407 with 0 failures and 0 skips (67 seconds).
- Actual minimal-local.json and reference.json started the freshly built application in separate temporary working directories on reserved loopback ports. Each accepted a current synthetic observation, returned REST current/health, exposed build metadata and terminated gracefully. No operational station or credential was used.
- The existing native distribution harness ran from the isolated snapshot, built a 386-file Linux x64 self-contained development package, verified identity/content/checksum, executed the extracted package, checked ingestion/REST/metrics and graceful shutdown. SHA-256: d4a20cafe75dfbcb843f02603a9d4ea3393f6408c3f7be68f851a5adb579348d. Version 0.0.0-dev is development evidence, not preview release qualification.
- Compose YAML/structure was inspected with a YAML parser and the deterministic deployment-example test. Docker CLI/Compose were unavailable, so no image pull, container execution, token-mount integration or Docker-platform claim is made.
- New Python coverage checks passed 4/4; validator checks 17/17; Pages workflow checks 5/5; appearance behavior checks passed. Jekyll main/develop builds and final privacy checks are recorded after completion below.


### Final checks and acceptance boundary

Main and develop locked Jekyll configurations each generated 42 HTML pages and passed the complete site validator: navigation, links, anchors, assets, rendered tables, public repository identity, exact edit branch/source paths, search/appearance controls and engineering/dependency exclusions. The locked theme emitted Sass deprecation warnings without build errors. Current-tree privacy scanning found 0 findings; all 199 requirements and their order/status/wording remain unchanged. Workflow YAML/action pins and whitespace checks passed. No workflow was dispatched and no commit/push/publication was performed in this authoring pass.

Both configurations use the approved appearance, search and original shared SVG. Browser visual acceptance remains outstanding for desktop/mobile, keyboard navigation, real search result interaction, both color schemes and persistence across sessions. Runtime/config-binding tests do not verify deployment-specific hardware, cloud accounts, external clients or third-party log/archive endpoints. Outstanding SDK/container reassessment, exact candidate/final-tag release qualification, endurance and maintainer documentation acceptance gates are preserved.

Maintainer disposition: the comprehensive draft is approved for commit and a separately initiated documentation preview deployment, not final documentation acceptance. Findings remain open in INDEPENDENT_AUDIT_REMEDIATION.md and ROADMAP.md.


## Changed files in this proposal

The accepted Introduction pages and shared architecture SVG are retained. The following 57 paths are changed or added; production application source is unchanged.

```text
.github/workflows/jekyll-gh-pages.yml
.github/workflows/user-docs-validation.yml
README.md
project-docs/INDEPENDENT_AUDIT_REMEDIATION.md
project-docs/ROADMAP.md
project-docs/TESTING.md
project-docs/USER_DOCUMENTATION_COVERAGE.md
project-docs/USER_DOCUMENTATION_PLAN.md
project-docs/index.md
src/UnitTests/UserDocumentationExamplesTests.cs
tools/test_user_manual.py
user-documentation/administration/health.md
user-documentation/administration/index.md
user-documentation/administration/logging.md
user-documentation/administration/security.md
user-documentation/administration/troubleshooting.md
user-documentation/administration/upgrading.md
user-documentation/configuration/command-line.md
user-documentation/configuration/environment-variables.md
user-documentation/configuration/index.md
user-documentation/configuration/json.md
user-documentation/configuration/safety.md
user-documentation/examples/cloud.json
user-documentation/examples/docker-compose.yaml
user-documentation/examples/index.md
user-documentation/examples/influxdb.json
user-documentation/examples/minimal-local.json
user-documentation/examples/observing-conditions.json
user-documentation/examples/prometheus.json
user-documentation/examples/reference.json
user-documentation/examples/rest.json
user-documentation/examples/safety-bench.json (Linux) and user-documentation/examples/safety-bench-windows.json (Windows)
user-documentation/getting-started.md
user-documentation/installation/compose.md
user-documentation/installation/docker.md
user-documentation/installation/index.md
user-documentation/installation/linux-arm64.md
user-documentation/installation/linux-x64.md
user-documentation/installation/setup-ambientweather-console.md
user-documentation/installation/source.md
user-documentation/installation/windows.md
user-documentation/integrations/cloud.md
user-documentation/integrations/index.md
user-documentation/integrations/influxdb.md
user-documentation/integrations/metrics.md
user-documentation/integrations/observing-conditions.md
user-documentation/integrations/rest.md
user-documentation/integrations/safety-monitor.md
user-documentation/reference/alpaca.md
user-documentation/reference/api.md
user-documentation/reference/compatibility.md
user-documentation/reference/index.md
user-documentation/reference/measurements.md
user-documentation/weather-station/index.md
user-documentation/weather-station/local.md
user-documentation/weather-station/multiple-stations.md
user-documentation/weather-station/verification.md
```
