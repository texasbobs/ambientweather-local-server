# Phase 9 distribution, startup and compatibility qualification

## Candidate and method

Candidate source: `develop` commit `de73bb3fc719f5343a8b5baf47ea4409128bfa06`. This is a development candidate, not a tagged or published release. The release workflow remains disabled, so no external download or published checksum was available to verify.

The candidate was exported with `git archive` to a fresh temporary workspace. Locked restore used the available package cache with NuGet advisory auditing disabled because advisory retrieval was unavailable. This is not dependency security clearance. The local SDK was .NET 10.0.405; the installed .NET runtime was 10.0.16. Self-contained Release packages were produced for `win-x64`, `linux-x64` and `linux-arm64`. Each package contains the application, project assemblies, dependency manifest, runtime configuration and target .NET host/runtime files. The runtime configuration has no shared-framework requirement. The app assemblies report informational version `0.0.0-dev`; the exact source revision is recorded separately above.

The packages below were locally assembled only to qualify contents and checksums. Their hashes identify those temporary candidate files and do not authenticate a future published download.

| Target | Local candidate artifact | Files | Platform check | App version | Candidate archive SHA-256 | Execution evidence |
|---|---|---:|---|---|---|---|
| Windows x64 self-contained | `als-win-x64-de73bb3.zip` | 389 | PE32+ x86-64; bundled `coreclr.dll`, `hostfxr.dll`, `hostpolicy.dll` | `0.0.0-dev` | `d2a8562122a8b10c7bf8fe7cba686ee71764408dbb7c97cb18db127b481961ad` | Not executed; no Windows host was available. |
| Linux x64 self-contained | `als-linux-x64-de73bb3.tar.gz` | 386 | ELF64 x86-64; bundled `libcoreclr.so`, `libhostfxr.so`, `libhostpolicy.so` | `0.0.0-dev` | `a73f309070bce0d8033a35968f05f219c4382897accd436741aad343d19dc9ad` | Executed locally; startup, status, synthetic ingestion, REST snapshot, metrics version and graceful stop passed. |
| Linux ARM64 self-contained | `als-linux-arm64-de73bb3.tar.gz` | 386 | ELF64 AArch64; bundled `libcoreclr.so`, `libhostfxr.so`, `libhostpolicy.so` | `0.0.0-dev` | `49e21d33fc991cb3ea4e86bf7ba8dc70fe1bf2b4ce6a0493e79dec4c8787fdf7` | Cross-publish and architecture checked; not executed on native ARM64 hardware. |
| Docker AMD64 | No local image artifact | — | Dockerfile statically targets the locked .NET 10 SDK and ASP.NET runtime, and copies the API publish directory into `/app/api`. Docker Engine is unavailable here. | Build argument maps to app version; no current image inspected | — | No current-candidate image startup or digest verification. |
| Docker ARM64 | No local image artifact | — | Same static recipe, with target architecture supplied by BuildKit. Docker Engine is unavailable here. | Build argument maps to app version; no current image inspected | — | No current-candidate image startup or digest verification. |

The three native archive CRC/member checks passed, and each archive's complete member set matched its separately generated per-file SHA-256 manifest. The self-contained Linux apphosts still use the target OS loader and compatible system libraries; this does not establish operation on every Linux distribution.

## Configuration and safety-state compatibility

The existing `IntegrationConfigurationTests`, `VersionMetadataTests`, `SafetyTests` and `SafetyStorageTests` were run from the same isolated candidate source. The focused Release fixtures passed **145/145**, with no failures or skips. Coverage includes configuration precedence and validation; consistent informational version across projects and Prometheus build info; startup guard and restart behavior; missing, corrupt, mismatched and invalid slot pairs; exclusive state-file ownership; no automatic creation or repair of missing state; prior policy mismatch; explicit offline migration retaining the prior guard; and no downtime credit during restart.

The existing safety fixtures operate on isolated synthetic configuration and temporary state files. No live configuration, credential, persistent state, station or production service was used. No application tests were added because these existing fixtures cover the requested policy/state boundaries; the material remaining gaps are target execution and current Docker artifacts, which require those environments rather than more platform-neutral unit tests.

The approved policy requires `Safety:Timing:EvaluationGapSeconds` and `Safety:Timing:DeliverySeconds` to equal 5. Existing enabled SafetyMonitor configurations with another value are rejected as unsafe. Timing is included in the persisted policy fingerprint; if the existing safety file was commissioned under a different policy, changing the configuration does not silently update the file. Follow the controlled offline migration procedure in `docs/SAFETY_MONITOR.md`, using the full previously established guard and unresolved holds. If the prior obligation is unknown, remain inhibited. No automatic configuration or safety-state migration is authorized.

The current candidate's release notes must state this configuration change and reference the offline migration instructions. The `Unreleased` changelog entry now records it; the eventual version-specific release notes must retain the instruction. No migrated file or safety state was created during this qualification.

## Hosted evidence reused

The accepted hosted records in `ROADMAP.md`, `docs/TESTING.md` and `docs/INDEPENDENT_AUDIT_REMEDIATION.md` remain useful historical coverage: PR Check #15 included Windows/Linux regression and Linux ARM64 publish; PR Checks #19–#21 included AMD64/ARM64 container regression and security qualification. The container regression checks startup, synthetic ingestion, container-persistent safety-state creation and persistence across restart. Those records concern earlier candidate revisions and are not evidence for these exact `de73bb3` artifacts.

No authenticated GitHub Actions client or accessible exact-candidate run artifacts were available in this environment. The repository's current workflow does define Linux ARM64 self-contained publishing and AMD64/ARM64 Docker build/regression jobs, but a workflow definition is not a successful run. Exact-candidate hosted output must be reviewed before those targets can pass.

## Qualification matrix and open gates

| Target | Artifact payload, identity and checksum | Config/state fixtures | Startup result | Qualification status |
|---|---|---|---|---|
| Windows x64 self-contained | Local candidate publish and archive verified | Shared isolated fixtures pass | Not executed | Build/artifact verified only; Windows execution remains open. |
| Linux x64 self-contained | Local candidate publish and archive verified | Shared isolated fixtures pass | Local self-contained app executed with synthetic config and upload | Local candidate distribution/startup qualified; this is not a published download. |
| Linux ARM64 self-contained | Local cross-publish, archive and AArch64 header verified | Shared isolated fixtures pass on Linux x64 test host | Not executed | Build/artifact verified only; native ARM64 runtime and Raspberry Pi qualification remain open. |
| Docker AMD64 | No current-candidate image, image digest or image archive | Existing container regression is historical | Not executed for this candidate | Current-candidate hosted build, image/file inspection, startup and checksum/digest review remain open. |
| Docker ARM64 | No current-candidate image, image digest or image archive | Existing container regression is historical | Not executed for this candidate | Current-candidate hosted build, image/file inspection, startup and checksum/digest review remain open. |

Remaining release gates include a tagged, downloadable release artifact and authoritative published checksum/provenance; successful exact-candidate hosted Docker AMD64/ARM64 regression, SBOM, image-layer and security review; Windows execution; native ARM64/Pi execution and hardware endurance; and the unrelated open security, CodeQL, Pages, privacy, NINA, storage/power-loss and endurance gates. This record does not qualify administrator service registration, backup, deployment or rollback procedures.
