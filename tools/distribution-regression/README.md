# Native distribution regression

`run.py` is called by the native Windows x64, Linux x64 and Linux ARM64 jobs in `.github/workflows/pr_check.yml`. It verifies the runner OS and architecture, performs a locked restore, publishes the self-contained target application, packages and checks the archive, extracts the package, and runs the extracted apphost. It then loads an isolated supported configuration, submits one synthetic local observation, checks REST status and snapshot values, compares Prometheus build-info version with assembly version metadata, and requests platform-specific graceful shutdown. Startup and shutdown have fixed deadlines; cleanup force-stops a remaining child process and removes the temporary workspace on every exit path.

Run on a native matching runner with .NET 10, Python 3 and loopback access:

```bash
python3 -B tools/distribution-regression/test_run.py
python3 -B tools/distribution-regression/run.py --rid linux-x64 --output-directory /tmp/als-distribution-qualification
```

Use `win-x64` on native Windows x64 and `linux-arm64` on native Linux ARM64. The script rejects a mismatched runner instead of using emulation. It prints the source revision, runner identity, package version, member count and SHA-256 checksum. It does not publish or retain the generated package. Hosted qualification requires the corresponding job to pass; the `run.py` command alone cannot qualify a different OS or architecture.

The native application tests use only loopback, a temporary work directory and synthetic data. They do not require cloud credentials, external integration services, a station, persistent safety state or production access. Docker has a separate native AMD64/ARM64 regression and security workflow; its image platform/configuration digest and metrics version are checked in addition to its existing packaged startup, REST, persistence and graceful SIGTERM coverage.
