# Container regression checks

The script exercises the non-root runtime contract: read-only configuration, local ingestion, effective UID/GID, writable persistent data and output volumes, persistence through restart, graceful SIGTERM, expected bundled runtime files, absence of profiling and PDB files, and a sanitized image history record.

Run it against a locally built image on a Linux host with Docker Engine and the Docker CLI:

```bash
docker build --pull --file docker/Dockerfile --tag als-docker-regression:local .
bash tools/docker-regression/run.sh als-docker-regression:local
```

It creates and removes isolated named volumes and synthetic credential-free configuration. It does not use live station or cloud access. The default startup wait is 35 seconds; set `ALS_TEST_WAIT_SECONDS` to a positive integer to change it. Set `ALS_TEST_ARTIFACT_DIR` to keep sanitized failure diagnostics outside the checkout.

The pull request workflow runs the image build, regression script, SBOM generation and Trivy vulnerability/secret scans for Linux AMD64 and ARM64 on native runners. It scans both the application/runtime image and the separate SDK base image. It does not publish images. Scan results and CycloneDX SBOMs are uploaded as seven-day artifacts; any secret match text is redacted from retained JSON. Vulnerability findings at any severity or detected secrets fail the check; there are no ignored CVEs or severity exclusions.
