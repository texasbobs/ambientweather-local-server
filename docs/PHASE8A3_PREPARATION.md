# Phase 8A.3 — Isolated integration preparation

**Accepted.** The original site-specific proposal was superseded. The [commissioning sequence](PHASE8_ARCHITECTURE.md#phase-8a-supervised-development-preview) and [network policy](PHASE3_ARCHITECTURE.md#network-policy-and-station-identity) govern subsequent work. The administrator manages access. No peer addresses, firewall rules or separate capture infrastructure are ALS requirements.

## Repeatable isolated verification

1. Use a dedicated unprivileged identity, read-only application files, a private configuration directory and a loopback listener such as `http://127.0.0.1:8080`. Confirm the effective command-line, environment and file settings agree. Disable automatic startup, cloud polling, archival writes and SafetyMonitor. Keep operational equipment disconnected.
2. Configure one synthetic MAC-less local sender with ID `example-station`. Use the same ID in [ObservingConditions](ALPACA.md) and generate a fresh device GUID. Enable [REST](REST_API.md) and Prometheus. Provision any future [writer credential](INFLUXDB.md) outside the checkout using an owner-only file and verify access as the service user without printing the value.
3. Verify HTTP and UDP discovery are loopback-only. Submit two synthetic observations to the isolated receiver. Verify successive versions, fresh local health and the following conversions. Reject duplicate recognized fields with HTTP 400 and no version advance.
4. Check discovery returns the configured HTTP port, management lists only ObservingConditions, connect and read the values, then disconnect. Require successful protocol responses, SafetyMonitor HTTP 404, disabled archive status and no external writes. Stop the service and verify a clean exit and closed listeners.

| Input °F | Humidity % | Input mph | REST and Alpaca °C | Alpaca m/s |
|---:|---:|---:|---:|---:|
| 43.5 | 38 | 6.26 | 6.388889 | 2.79847 |
| 68 | 53 | 10 | 20 | 4.4704 |

Both observations passed. Prometheus retained Fahrenheit and percentage values. The isolated service stopped successfully. Synthetic traffic is excluded from live commissioning.
