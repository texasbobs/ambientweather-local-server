# Phase 2.7.2: Docker Read-Only Configuration Review

**Status:** Investigation recorded. Remediation and regression infrastructure completion are deferred to Phase 9. The workflow and scripts are incomplete, unverified drafts and are not approved for execution.

## Summary

Upstream issue [#41](https://github.com/philosowaffle/ambientweather-local-server/issues/41) remains applicable by inspection. The application and Compose configuration agree on `/app/configuration.local.json`, but the container entrypoint recursively runs `chown` and `chmod` over `/app` before starting ALS. The Compose example mounts that configuration file read-only. On Linux container runtimes, attempting to change ownership or mode on a read-only bind-mounted file can fail; because the entrypoint enables `set -e`, that failure prevents the application from starting.

This is a static code-path finding, not a reproduction: Docker and Podman were unavailable in the Windows session, and WSL commands were denied by the environment. The regression workflow and scripts described below were added but have not been executed in this environment. No container was built or run here.

## Inspected files and behavior

| File | Finding |
| --- | --- |
| [`docker/Dockerfile`](https://github.com/philosowaffle/ambientweather-local-server/blob/main/docker/Dockerfile) | Creates `awuser` with UID/GID 1017, sets `/app` as the working directory, copies the application to `/app/api`, and copies the example configuration to `/app/api/configuration.local.json`. The container starts as root because no `USER` directive is set. |
| [`docker/entrypoint.sh`](https://github.com/philosowaffle/ambientweather-local-server/blob/main/docker/entrypoint.sh) | Uses `set -e`, then runs `chown -R awuser:awuser /app` and `chmod 770 -R /app`. It later starts the API as `awuser` using `runuser`. The recursive ownership and mode changes include any mounted configuration file and output directory. |
| [`docker/docker-compose.yaml`](https://github.com/philosowaffle/ambientweather-local-server/blob/main/docker/docker-compose.yaml) | Bind-mounts `./api.configuration.local.json` at `/app/configuration.local.json:ro` and mounts `./output` at `/app/output`. |
| [`docs/install/docker.md`](install/docker.md) | Both documented `docker run` examples mount configuration at `/app/configuration.local.json`; this matches Compose and the API loader. It documents the runtime identity as UID/GID 1017. |
| [`src/Api/Program.cs`](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Program.cs) | Loads optional `configuration.local.json` from `Environment.CurrentDirectory`. With the Dockerfile's `/app` working directory, the expected path is `/app/configuration.local.json`. |
| [`docs/docker-compose.yaml`](docker-compose.yaml) | This is a Jekyll documentation-site Compose file mounting the site at `/site`; it is not an ALS runtime deployment definition. |

### Read-only mount behavior

The entrypoint executes both recursive mutations before dispatching the requested command. For a read-only bind-mounted config file, changing ownership or file mode is not allowed on typical Linux runtimes. The precise error can vary by runtime and host filesystem, but the script's `set -e` means a failed mutation exits the entrypoint before `runuser` or the API command is reached. The upstream report that removing `:ro` allowed startup is consistent with this code path; the current environment could not independently reproduce it.

The same broad operations also undermine non-root execution. A container started with a non-root user cannot generally recursively change ownership under `/app`; it can fail before starting ALS even when the config mount is writable. The image's documented `awuser` identity is achieved by starting the entrypoint as root and switching users later, rather than by running the container as non-root from process start.

The mounted configuration must remain readable by UID 1017 after the privilege drop. Read-only access does not itself grant read permission. Host-side ownership and mode requirements therefore remain relevant on Linux; Docker Desktop may translate file permissions differently. These host-specific behaviors were not exercised here.

## Configuration path consistency

The runtime Compose and `docker run` documentation use `/app/configuration.local.json`, matching the API's current-directory lookup under `WORKDIR /app`. However, the Dockerfile copies the example to `/app/api/configuration.local.json`, so the image-baked example is not at the path loaded by `Program.cs`. A user-provided mounted file hides this discrepancy by appearing at the expected path. Without a mount, the copied example is not loaded from the configured path.

The Docker installation guide and runtime Compose agree with each other. The separate source-install guide places configuration under `src/Api`, which is appropriate to its source-run instructions and not the container path. No runtime configuration write was found in `FileBasedSettingsService`; it reads the already-built `IConfiguration` and caches a bound settings object.

The Dockerfile also contains `RUN mkdir -m770 {data}`. Under the image's `/bin/sh`, brace expansion is not guaranteed and Debian's `dash` treats `{data}` as a literal name. This is an additional directory-creation concern, not required to establish issue #41. The configured writable mount is `/app/output`, and the entrypoint currently tries to repair its ownership at startup.

## Container runtime and reproduction

- Windows command lookup found no `docker`, `podman`, `docker-compose`, or `podman-compose` executable. Common Docker Desktop and Podman executable locations were also absent.
- `wsl.exe --list --verbose` returned `Wsl/E_ACCESSDENIED`; Linux runtime availability could not be checked from this session.
- No image build, image pull, container launch, or read-only bind-mount test was attempted because no usable runtime was available.
- No synthetic configuration file was created or mounted. No credentials were used or exposed.

These are environment limitations, not evidence that the defect is absent.

## Draft regression infrastructure — not approved for execution

The draft [Docker Regression workflow](drafts/docker-regression.yml) and reusable Bash script at [`tools/docker-regression/run.sh`](https://github.com/philosowaffle/ambientweather-local-server/blob/main/tools/docker-regression/run.sh) were created for review. Local instructions are in [`tools/docker-regression/README.md`](https://github.com/philosowaffle/ambientweather-local-server/blob/main/tools/docker-regression/README.md). They are incomplete and unverified, must not be executed or enabled, and are not an accepted Phase 9 deliverable yet.

These drafts use generated synthetic configuration with cloud enrichment and traces disabled and no credential fields. They attempt checks for read-only config, both modes, ingestion, identity, output, and bundled paths. Maintainer review identified unresolved deficiencies: process identity matching can select the wrong process; there is no explicit non-root launch case; test cases share config/output fixtures; Pyroscope itself is not verified; `/app/data` has not been shown to be required; elapsed-time deadline and timeout-input validation need review; and setup failures may yield misleading results. These drafts must not be treated as passing verification.

The workflow draft uses `workflow_dispatch`, `contents: read`, and version-tagged actions, but its action references are not immutable SHA pins. Checkout credential persistence is not explicitly disabled. No container execution result is claimed. GitHub requires a `workflow_dispatch` file to exist on the default branch before dispatch is available; after that, maintainers can choose `develop` in the branch selector or use `gh workflow run docker-regression.yml --ref develop`. Until the workflow has first been placed on the default branch, it cannot be dispatched from `develop` alone. This requirement does not require merging unfinished ALS changes into `main`; only the workflow definition would need to be present there, or maintainers may wait until the draft is approved and reaches the default branch through normal governance. Official references: [manual workflow runs](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow) and [workflow dispatch event](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows).

Phase 9 must reassess and complete or replace this infrastructure, determine whether `/app/data` is required, pin verified action SHAs, disable checkout credential persistence, isolate each test's fixtures, verify actual Pyroscope startup, harden setup and failure reporting, and validate scripts on a supported runtime before any execution is approved.

## Assessment

| Question | Finding |
| --- | --- |
| Does #41 remain applicable? | Yes, by direct inspection of the current entrypoint and read-only Compose mount. |
| Reproduced in a container? | No. Runtime unavailable; the failure is supported by the command sequence and mount mode only. |
| Severity | High for users following the supplied Compose example or using immutable/read-only configuration mounts: startup can terminate before ALS starts. |
| Non-root impact | The entrypoint's recursive `chown`/`chmod` also conflicts with starting the container as a non-root UID. |
| Backward compatibility | Users relying on root entrypoint ownership repair for `/app/output` may need a documented host-volume ownership setup if that repair is removed. Existing config location should remain supported. |

## Recommended correction and regression tests

The earlier recommended correction is a proposal only and is deferred to Phase 9. Stop mutating the entire `/app` tree at startup only after verifying which directories ALS needs to write. Preserve `/app/configuration.local.json` as the external path unless compatibility evidence supports a change. Confirm the bundled example destination and whether `/app/data` is needed before changing image layout. Review non-root behavior and output mount ownership alongside both entrypoint modes.

Before accepting a correction, add automated coverage that:

1. Starts the built image with a synthetic config bind-mounted read-only at `/app/configuration.local.json` and verifies the API starts and serves a local request.
2. Verifies the mounted config bytes, owner/mode where meaningful, remain unchanged after startup.
3. Starts with a non-root container UID and confirms startup behavior is explicit and does not require ownership changes to read-only paths.
4. Verifies the documented writable output mount behavior separately, including expected UID/GID requirements.
5. Checks both `api` and `pyroscope` entrypoint command paths, without network credentials or external cloud calls.

Run these checks on Linux and, where supported, Docker Desktop/Podman host-mount implementations. A shell-level unit test can assert that the entrypoint does not recursively mutate configuration paths, but it should supplement rather than replace an actual image test.

## Limitations

This review did not run Docker or Podman, build the image, validate runtime-specific mount semantics, verify published image contents, or exercise Windows host bind mounts. No production source, Dockerfile, entrypoint, or Compose implementation was changed. The workflow and scripts remain unapproved drafts. Docker issue #41 and related configuration-path and permission remediation, plus regression infrastructure completion, are deferred to Phase 9. Cloud compatibility issues #29/#43 and #23 remain deferred to dedicated cloud integration testing before public production release.
