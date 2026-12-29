# Phase 2.8 credential regression results

**Accepted.** All three stages passed with the expected child exits and runner exit 0. The checks found no complete synthetic marker in the scanned channels. This is separate from the accepted 144 NUnit cases, nine standalone ingestion groups and G1–G3 supplement.

## Evidence

The run used the corrected run2 Debug build from develop at `44f05102320ecfeadee874fe4672590e5d93f320` plus the archived remediation patch. The runner verified 144 source entries, 42 runtime entries and the Api, Core and Common assembly copies used by NUnit. It used a loopback-only Linux network namespace, synthetic values and temporary local collectors. The actual ALS host had cloud enrichment disabled.

Under `/tmp/als-phase2-8-run2/` and in `~/als-phase2-8-run2-evidence.tar.gz`, see `credentials/evidence.Edb1ywaj/`. The archive retains the reviewed harness and its pre-execution README unchanged. These results supersede the README's pending status. The adjacent archive checksum is verified from the WSL home directory with `sha256sum -c als-phase2-8-run2-evidence.tar.gz.sha256`.

| Record | SHA-256 |
|---|---|
| results.log | `22a638730ffa5c005c5101e973317f2e8c4aae3cf21324e212b5be184370d935` |
| integrity.log | `00d1617525a02570146a4eab3973a4bc64de3108b717f3393b07696f737c2d31` |
| SHA256SUMS, identical in the harness and execution directories | `adae1e38aad9b66708c8152bf965fab26e87cb0aae8265bf275d33493dc1999a` |

All five manifest entries rechecked successfully. The prior [Phase 2.3 report](PHASE2_3_SECURITY.md) describes the original probes. In this run a separate helper supplied simulated cloud failures through a sealed in-memory HTTP handler. The mock collector enabled one iteration with private test settings. It had no forwarding transport.

| Stage | PID | Expected and actual exit | Positive controls |
|---|---:|---:|---|
| ALS host | 27472 | 0 | Local ingestion, rejection, recovery, lifecycle, request logs, weather samples, Loki and OTLP |
| Offline helper | 27688 | 0 | Five intercepted device attempts, sanitized exceptions, collector failure, histogram, Loki and OTLP |
| Invalid startup | 27712 | 1 | Invalid polling setting, empty stdout and exact generic diagnostic on stderr |

## Channels and observations

The harness used a fresh random marker in synthetic keys, mixed-case passkeys, authorization, API headers, cookies, user agent, paths, query names and values, invalid measurements, inherited baggage and tracestate, failure details and invalid configuration. Assertions below were required for the recorded passes. Raw captures were temporary.

| Surface | Observed result and positive control |
|---|---|
| HTTP and Swagger | Scanned reason phrases, headers, response bytes and JSON where applicable. Both 404 probes succeeded. Swagger JSON returned 200 with the ingestion route. Successful uploads returned empty 200. |
| Validation and duplicate rejection | Malformed temperature returned 400 with a fixed field error (235 bytes). Mixed bare and prefixed PassKey returned 400 with the fixed query error (119 bytes). Complete weather snapshots matched after each. No new indoor series or outdoor update appeared. Recovery published 72 °F and omitted invalid humidity. |
| Prometheus | Scrapes preserved public identity, used none for missing MAC and masked overlapping MAC and station type, including case variants. No cloud host label appeared in the checked ALS scrapes. The helper verified outbound counts of one each for 401, 500 and 200 and two transport failures with empty status. GET, fixed host and device path template, empty query and message labels matched. |
| Console, stderr and JSON | Host stdout and JSON contained lifecycle, HTTP completion and invalid-measurement messages. Helper stdout and JSON contained the collector failure. Scans covered raw and decoded JSON and separate stdout and stderr. Normal stderr was empty in both processes. |
| Loki | Local receiver checked request target, headers and payload. Host export contained HTTP completion and 400 evidence. Mock export contained the collector failure. Exception-bearing control text was absent from logs and Loki. |
| OTLP | Local receiver scanned request metadata and Protobuf bytes after transport decoding. Host payloads contained ALS.Request and the inherited trace ID used for the mixed duplicate. No marker from tracestate or baggage appeared. Mock payloads contained both AmbientWeather.GetDevices and AWNBackgroundCollector.RunAsync. |
| Failed cloud operations and exceptions | The mock verified both synthetic keys were placed on intercepted requests. It exercised 401, 500, malformed JSON with 200, a nested transport exception and a collector transport failure. The first four required the generic exception message, a stack, no inner exception and no marker in the full exception string. |
| Startup | The invalid synthetic polling interval caused exit 1. The only stderr diagnostic was the fixed host failure message. No setting value was echoed. |

| Captured bytes | stdout | stderr | JSON file | Loki payloads | OTLP payloads |
|---|---:|---:|---:|---:|---:|
| Host | 1,306 | 0 | 6,790 | 6,395 | 4,258 |
| Mock | 226 | 0 | 287 | 392 | 1,413 |
| Invalid startup | 0 | 63 | No file recorded | No positive control required | No positive control required |

## Scope and limitations

The maintainer accepted the helper's two CS1701 warnings after its successful execution with these exact assemblies. Serilog 4.3 references resolved against 4.4 and System.Runtime 7 against 10. No production dependency change was made. This acceptance is specific to the reviewed helper and build.

The scans detect the full marker case-insensitively. They do not exclude every partial, transformed or encoded disclosure. OTLP checks inspect payload bytes and positive controls without reconstructing every span. Raw captures cannot be rescanned from the retained summaries. No live cloud, external telemetry backend, proxy, production retention system, crash dump, WebUI, other OS or architecture was evaluated. Public labels remain public, and HTTP GET targets remain visible to external infrastructure. The mock verifies client and collector behavior in isolation. Actual hosted cloud integration remains deferred to Phase 9.
