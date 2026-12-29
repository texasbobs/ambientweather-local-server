# ALS Docker regression scripts

These scripts build and exercise the repository's current Docker image. They use a generated synthetic configuration with Ambient Weather cloud enrichment and tracing disabled; no credentials or repository secrets are needed.

## Local execution

Run from the repository root on a Linux host with Docker Engine and the Docker CLI available:

```bash
docker build --pull --file docker/Dockerfile --tag als-docker-regression:local .
bash tools/docker-regression/run.sh als-docker-regression:local
```

The script requires Bash, `curl`, `awk`, `sed`, `sha256sum`, `stat`, and Docker. It bounds each service readiness wait to 35 seconds by default. To change that bound, set `ALS_TEST_WAIT_SECONDS` to a smaller or larger positive number. Set `ALS_TEST_ARTIFACT_DIR` to choose where sanitized failure diagnostics are saved.

The script reports each check and continues after failures so startup diagnostics, entrypoint mode behavior, identity, output writes, bundled paths, and local ingestion can all be reviewed in one run. It exits nonzero if any assertion fails. It does not accept the known read-only configuration failure as a pass. With the current Docker implementation, the read-only mount, bundled config path, and `/app/data` assertions are expected to fail until separately approved implementation fixes are made.

## GitHub Actions

`.github/workflows/docker-regression.yml` runs only through `workflow_dispatch` on a GitHub-hosted Ubuntu runner. It has read-only repository permissions, no secret access, and bounded build, test, and job durations. Sanitized diagnostic text is uploaded for seven days even when a regression fails.

The workflow builds the current image before tests. It deliberately fails the job when an assertion detects the reported behavior; manual execution is useful for collecting a baseline and validating a future correction, but this workflow is not yet a required PR check.
