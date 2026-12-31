# Container regression checks

The script exercises the shell-free non-root runtime contract: read-only configuration, local ingestion, invariant decimal and UTC REST values, direct API execution as configured UID/GID 1017, ALS safety commissioning into persistent data, Serilog writes to persistent output, persistence through restart, graceful SIGTERM, the CA bundle, expected runtime files, absence of build metadata and a sanitized image history record. It uses `docker inspect`, `docker cp` and image export; it does not require a shell inside the image. It also runs ALS's actual InfluxWriter against a local HTTPS sink: an explicitly trusted synthetic CA must produce an HTTP 204, and the same certificate without the test CA must be rejected without a data delivery. This check requires OpenSSL and passwordless `sudo` (unless run as UID 0 or 1017) to create a token file readable only by the container's UID 1017.

Run it against a locally built image on a Linux host with Docker Engine and the Docker CLI, Python 3, OpenSSL and the token-file ownership capability described above:

```bash
docker build --pull --file docker/Dockerfile --tag als-docker-regression:local .
bash tools/docker-regression/run.sh als-docker-regression:local
```

It creates and removes isolated named volumes, synthetic configuration and a synthetic Influx token. It does not use live station or cloud access. The temporary test CA, server key and token are kept in a private temporary directory and removed during cleanup. The default startup wait is 35 seconds; set `ALS_TEST_WAIT_SECONDS` to a positive integer to change it. Set `ALS_TEST_ARTIFACT_DIR` to keep sanitized failure diagnostics outside the checkout.

The pull request workflow runs the image build, regression script, SBOM generation and Trivy vulnerability/secret scans for Linux AMD64 and ARM64 on native runners. It scans both the application/runtime image and the actual SDK build stage after pinned Noble package updates. Container regression includes the trusted and untrusted TLS cases above on the chiseled image. It does not publish images. Scan results, CycloneDX SBOMs, image histories, inspect metadata, digest inputs and scanner logs are uploaded as seven-day artifacts, including after scan failure; secret match text is redacted from retained JSON. The [container acceptance policy](../../SECURITY.md) evaluates each report separately. Artifacts include scanner exit statuses and per-image decisions. No CVEs or severities are filtered. Hosted CI is required for image builds, chiseled runtime execution, both architectures and Trivy.
