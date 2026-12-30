# Docker dependency and runtime remediation

The earlier Phase 2.7.2 inspection identified an unprivileged-user transition implemented from a root entrypoint, recursive permission changes that conflicted with read-only configuration mounts, a configuration copy at the wrong path, a malformed data-directory command and an unmaintained profiling binary. The static implementation issues are corrected in the current Docker build. Runtime verification is performed by the container regression job in `.github/workflows/pr_check.yml` on Linux AMD64 and ARM64 runners.

## Runtime contract

- The runtime and SDK stages use reviewed .NET 10 servicing tags pinned to multi-platform manifest digests. Dependabot checks the Dockerfile weekly; every digest update requires review of the servicing release, per-platform manifests, SBOM and full vulnerability scan.
- The final container runs directly as numeric UID/GID `1017:1017`. Its entrypoint is POSIX `sh` and `exec`s the API, so shutdown signals reach .NET. It does not change mounted ownership or permissions.
- The image creates `/app/data` and `/app/output`, owned by UID/GID 1017 with mode 0770. Preserve data and output across replacements by mounting the same host directories at those paths. Linux host directories must be accessible to UID/GID 1017. Existing output data remains at `/app/output`.
- The bundled example and read-only external configuration path are both `/app/configuration.local.json`, matching the API loader. The process only reads this file.
- Bash, tzdata, util-linux, user-management utilities and the profiling binary are no longer added to the runtime image. The application uses UTC internally; the container retains its base image's UTC clock.
- `src/Directory.Build.props` enables NuGet lockfiles and records `win-x64`, `linux-x64` and `linux-arm64`. CI and Docker use locked restore. The application image Compose file builds from this checkout rather than pulling an inherited upstream image. The docs Compose file was retired; local Jekyll runs use `docs/Gemfile.lock` directly.

## Validation

The clean locked-restore snapshot passed the complete unfiltered application regression suite: 373 passed, zero failed or skipped. NuGet.org vulnerability and deprecation audits found no current findings in the solution or separate WebUI graph. API publishing from the locked graph passed for Linux x64, Linux ARM64 and self-contained Linux ARM64. The standalone WebUI compile still has the previously documented missing response DTO types.

This session has no Docker, Podman, Buildah, Trivy or Grype executable, and no container engine was installed or enabled. The image build and runtime tests therefore remain unexecuted locally. CI now builds each architecture without publishing, exercises the container regression script, creates CycloneDX SBOMs and scans both the final application/runtime image and separate SDK base for all vulnerability severities plus secrets with Trivy. Findings are retained as short-lived workflow artifacts and are not allow-listed. A hosted run of this workflow is still required before claiming image-level verification.

The previous implementation findings about root startup, recursive mutation, configuration location and literal `{data}` creation are resolved by inspection. Read-only mount behavior, persistent volume ownership and clean shutdown still require the container regression run on both architecture runners. This is not a public image release approval.
