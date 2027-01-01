# Phase 2 completion — core reliability and security

**Ready for maintainer review and Phase 3 development.** This closes the development scope for Phase 2. Public release readiness still depends on deployment, cloud compatibility and host integration work in the [roadmap](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/ROADMAP.md).

## Delivered behavior

- [Lightning](PHASE2_1_LIGHTNING.md) preserves nullable decimal distance. [Soil moisture](PHASE2_2_SOIL_MOISTURE.md) handles the ten channels independently, including explicit zero.
- [Credential protection](PHASE2_3_SECURITY.md) removes the passkey fallback from public labels and limits sensitive diagnostics. Missing public identity can cause multiple stations to share a series.
- [Background services](PHASE2_4_RELIABILITY.md) remove the release lookup from startup's critical path. Cloud polling remains disabled by default, with a ten-second request timeout and a configurable delay after attempts.
- [Classification](PHASE2_5_VALIDATION_POLICY.md) and [ingestion](PHASE2_6_INGESTION_POLICY.md) retain typed binding. Malformed recognized values and duplicate recognized properties return 400 before writes. Send each recognized property once, either bare or with one request. prefix. Case, order and identical values do not exempt duplicates. Unknown keys remain ignored.
- Bound packets receive empty 200 responses. Invalid mapped fields are omitted independently, valid siblings and zeroes are retained, and missing fields do not clear prior values. The local documented time is UTC. Invalid cloud observation times receive no substitute. Publication uses prepared writes and a shared writer lock. Concurrent scrapes can see intermediate states and apply failures have no rollback guarantee.
- [Upstream review](UPSTREAM_ISSUE_REVIEW.md) and [Docker review](PHASE2_7_2_DOCKER_REVIEW.md) record unresolved deployment and compatibility concerns. The dependency disposition below supersedes the pending review of PR #42.

## Final corrections and verification

The original release service accepted headers, then waited beyond a five-second guard for a stalled JSON body. The separate shutdown case passed. The service now starts one linked three-second deadline after the existing 15-second delay. It covers the HTTP call, stream acquisition and asynchronous JSON read. The host token still cancels the operation, and the fixed diagnostics are unchanged. With immediate headers and a deliberately stalled stream, the final timeout case took 3.002 seconds and the shutdown case took 0.001 seconds. Each asserted a single request and a canceled read. These are in-process service checks.

The settings cache now awaits its nullable result outside the lock and guards the non-null service contract. The factory, key, 15-second lifetime and binding behavior are unchanged. An unexpected null cache entry produces a fixed exception instead of escaping as a null configuration. The new cache test verified the initially bound interval, reuse after a configuration change and rebinding after eviction. CS8619 is resolved without warning suppression or dependency changes.

| Final check | Actual result |
|---|---|
| Source | Linux x64 WSL, develop at `44f05102320ecfeadee874fe4672590e5d93f320` plus working changes, isolated SDK 10.0.405. All 147 input files matched SHA-256 before restore and after tests. No existing bin, obj or TestResults directories were copied. This summary was written after verification. |
| Restore and build | Four solution projects restored. Clean non-incremental Debug build, zero warnings and zero errors. |
| Complete unfiltered NUnit run | **147 executed, 147 passed, 0 failed, 0 skipped, 0 inconclusive** in 17 seconds. All 144 previously accepted names retained, plus two release checks and one cache case. Includes actual-host endpoint tests. |
| Targeted final application run | Loopback-only namespace with cloud disabled. Empty 200 and exact 67 °F gauge. Shutdown requested 0.739 seconds after launch during the initial delay. Exit 0 after 0.052 seconds. This did not exercise a full delayed lookup cycle. |
| Historical integrity | All four fixtures matched Phase 0 commit `6165c05424339e0e827a8158719b796150f8370a` after CRLF normalization. No expected statuses changed. |

The sandbox initially prevented VSTest socket creation before discovery. The successful full run used the same build with local sockets allowed. The earlier focused characterization was separate from the unfiltered regression.

## Previously accepted evidence

The [ingestion matrix](PHASE2_8_INGESTION_AUDIT.md) covers the preceding corrected run2 build. Nine standalone groups plus G1–G3 passed with 12 clean host exits. These included 16 hardware uploads, seven lightning cases, 13 soil cases, 32 synthetic statuses, 43 metric families, 45 observed sample schemas and 14 weather probes. Four event-dependent schemas were unobserved. The supplemental checks verified parser and binding rejection, retained gauges, valid sibling updates and source timestamps.

The [credential regression](PHASE2_8_CREDENTIAL_RESULTS.md) is accepted and closed. Host, mock and invalid startup returned 0, 0 and 1 respectively, as expected. The runner exited 0. The two CS1701 warnings apply to the successful standalone helper only. No production package was changed. The prior standalone runs were retained as evidence, not counted again as executions of the final binary.

## Dependencies

**NuGet.** NuGet.org's advisory index used for this review was updated 2026-12-28 21:32 UTC. The direct and transitive vulnerability queries reported zero flagged packages across 68 distinct package/version pairs. Per-project graph sizes were Api 36, Common 18, Core 35, UnitTests 66 and WebUI 32, with overlap. WebUI was restored and audited separately because it is excluded from the solution. Its existing missing-contract build issues remain. This package audit does not assess the .NET runtime, OS, containers or Ruby ecosystem.

**Documentation dependency.** [Upstream PR #42](https://github.com/philosowaffle/ambientweather-local-server/pull/42) proposes REXML 3.3.6 → 3.3.9. The [documentation lockfile](https://github.com/philosowaffle/ambientweather-local-server/blob/main/user-documentation/Gemfile.lock) resolves 3.3.6 through kramdown. The proposed version addresses [CVE-2024-49761](https://github.com/advisories/GHSA-2rxp-v6pw-ch6m), which is Ruby-version dependent. Both versions fall in the affected range for [CVE-2025-58767](https://github.com/ruby/rexml/security/advisories/GHSA-c2f4-jgmc-q2r5), patched in 3.4.2. Do not adopt #42 as a complete fix. The [Pages workflow](https://github.com/philosowaffle/ambientweather-local-server/blob/main/.github/workflows/jekyll-gh-pages.yml) builds docs separately using preinstalled dependencies. Its effective gem version was not established. The lockfile is outside the ALS runtime dependency graph. Leave the Ruby toolchain unchanged for this review and resolve against current advisories with a compatible docs build in Phase 9.2. No claim of a clean Ruby audit is made.

## Remaining work

- Phase 3 owns authoritative snapshots, freshness, ordering, per-source state, concurrent reads, fractional UV and unmapped sensor review. Verify lightning distance units before lightning-based safety evaluation.
- Phase 9.3 owns R1 (observe a full delayed offline release-check cycle) and R3 (exercise sequential polling, populated recovery and cancellation under controlled delays). Existing tests do not demonstrate those sequences. See the [reliability audit](PHASE2_8_RELIABILITY_AUDIT.md) for assertion limits, including the empty recovery response and the test named for failure that actually takes the success path.
- Live cloud behavior, issues #29, #43 and #23, host transport overrides, shutdown during active external requests, Docker #41 and platform deployment checks remain Phase 9 work. This run did not establish Windows, ARM64, Raspberry Pi or Docker runtime compatibility.

## Verification records

The original accepted evidence remains in `~/als-phase2-8-run2-evidence.tar.gz`. The concise final WSL bundle `~/als-phase2-final.tar.gz` contains the tested source manifest, working diff, completion documents, R2 characterization, successful build and full TRX, runtime smoke check, fixture comparison and NuGet reports. Both archives have adjacent SHA-256 files. The four-project solution is `src/AmbientWeatherLocalServer.sln`. In a new exact source copy use the following sequence with local sockets available.

~~~bash
s=src/AmbientWeatherLocalServer.sln
dotnet restore "$s" -p:NuGetAuditMode=all
dotnet build "$s" --no-restore --no-incremental
dotnet test "$s" --no-build --no-restore
dotnet restore src/WebUI/WebUI.csproj -p:NuGetAuditMode=all
for target in "$s" src/WebUI/WebUI.csproj; do
  dotnet package list --project "$target" --include-transitive --vulnerable --no-restore
done
~~~
