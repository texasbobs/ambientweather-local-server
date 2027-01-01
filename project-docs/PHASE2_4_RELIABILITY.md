# Phase 2.4 — Offline startup and polling reliability

Starting commit: `947a6267e226a6de44ad1e3c863105d7fe04ac69` on `develop`.

## Implementation

The awaited startup release lookup was removed. `ReleaseCheckService` waits 15 seconds after host startup, performs one GitHub request with a 3-second timeout and exits on success, failure or host cancellation. Failures produce a generic debug message. It does not retry in a loop. Local ingestion is available before the release check starts.

Ambient Weather Network polling retains `EnrichFromAmbientWeatherNetwork`, its disabled default, both credential settings and the 60-second `PollingFrequencySeconds` default. Each request has a 10-second timeout and receives the host cancellation token. The collector waits asynchronously for the configured interval after each completed attempt, including failed attempts. It does not overlap polls or add a retry burst. Cancellation stops a request or delay and exits cleanly. Cloud failures use fixed diagnostics and cannot gate the local HTTP receiver.

No package was added. The unused release-check package reference was removed. Release availability checks remain optional background work and may not complete before shutdown.

## Verification

Ubuntu 22.04 x64 under WSL with .NET SDK 10.0.405. The build completed with zero errors and existing CS8619 in `FileBasedSettingsService.cs:31`.

| Check | Result |
|---|---|
| NUnit | 38 passed, 0 failed, 0 skipped. Six additional deterministic tests cover release timeout, cloud timeout, active request cancellation, connection and DNS exception sanitization, poll recovery, polling-delay cancellation and collector shutdown |
| Offline API startup and local weather | Passed in a loopback-only network namespace. Local calls succeeded while GitHub and Ambient Weather were unreachable |
| Release service | A gated handler confirmed request start, then remained pending until the configured 3-second HttpClient timeout. Completion was measured between 2.8 and 4.5 seconds. The 15-second pre-check delay is injected as complete in this unit test |
| Cloud HTTP client | A gated message handler confirmed request start and cancellation while active. A separate pending handler confirmed completion at the 10-second client timeout. Synthetic connection and DNS exceptions were sanitized |
| Polling | A fake client returned a connection failure, then a successful response on the next cycle without restarting the collector. The injected delay verified the 60-second cadence and shutdown cancellation during the wait |
| Existing runtime regressions | 16 hardware fixtures, 32 online synthetic status checks, 7 lightning checks and 13 soil checks passed |
| Phase 2.3 credential sentinel script | Passed with synthetic keys and failed cloud requests |
| Phase 0 fixture contents | Unchanged |

Failure scenarios above are mocked through controlled handlers, not real DNS, GitHub or Ambient Weather services. Runtime offline replay confirms local requests succeed when the network namespace has no external route. All 38 NUnit tests passed, the .NET 10 solution build completed with zero errors, all 16 WS-5000 fixture replays passed, and the synthetic runtime and Phase 2.3 security scripts passed. Phase 0 fixtures remain unchanged.

An attempted ASP.NET Core WebApplicationFactory integration test could not start the ALS host. ALS currently owns top-level startup, catches startup exceptions, and runs the application directly. The factory could not configure the application and the three integration scenarios did not pass. The unsuccessful tests and the package added only for them were removed. These failures are not counted among the 38 passing tests.

Application-level verification remains deferred for:

- Local ingestion and metric updates while a hosted external request is pending.
- HTTP polling failure followed by recovery while the actual host remains running.
- Graceful actual-host shutdown while its external HTTP request is active.

Unit-level tests verify timeout and cancellation behavior of the cloud client and polling service. They do not prove these three application-level interactions. A real DNS resolver failure was not run. Windows and ARM64 execution were not tested.

Reproduce the existing regression run with .NET 10, Python 3, iproute2 and unprivileged network namespaces:

```sh
dotnet build src/AmbientWeatherLocalServer.sln
dotnet test src/AmbientWeatherLocalServer.sln --no-build
unshare -Urn bash -ec 'ip link set lo up; python3 tools/test_lightning_distance.py src/Api/bin/Debug/net10.0/Api.dll; python3 tools/test_credentials.py src/Api/bin/Debug/net10.0/Api.dll'
```
