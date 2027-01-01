---
layout: default
title: InfluxDB
parent: Integrations
nav_order: 2
---

# InfluxDB

Archive normalized weather into an existing InfluxDB v2 bucket. Disabled by default. Provision the server, organization, bucket and a write-only token first.

## Configuration

Merge these sections into configuration.local.json for a single isolated, MAC-less local sender. **Inventory senders first.** Setting Weather.Stations changes core admission for every integration. Automatic station names are ineligible. For senders with addresses use LocalMac instead of SingleSenderLocal and configure CloudMac for cloud. Both bindings can share an Id. Choose a stable public alias without credentials or device identifiers. Use one writer per station and source.

~~~json
{
  "Weather": {
    "Stations": [{ "Id": "garden", "SingleSenderLocal": true }]
  },
  "Integrations": {
    "InfluxDB": {
      "Enabled": true,
      "Endpoint": "https://influx.example.invalid",
      "Org": "example-org",
      "Bucket": "example-bucket",
      "TokenFile": "/etc/als/secrets/influxdb-token",
      "AllowInsecureHttp": false
    }
  }
}
~~~

All six properties are under `Integrations:InfluxDB`. Command line wins over prefixed environment variables, then the file. Examples include `--Integrations:InfluxDB:Bucket=example-bucket` and `AmbientWeather_Integrations__InfluxDB__Org=example-org`. Restart after changing settings or rotating the file.

| Property | Default | Requirement |
|---|---|---|
| Enabled | false | Boolean. Off creates no writer and reads no credential. |
| Endpoint | unset | HTTPS origin including optional port. No user info, path prefix, query or fragment. Redirects, cookies and proxies disabled. |
| AllowInsecureHttp | false | Boolean. Setting true also permits HTTP. **HTTP exposes the token and data to network observers.** Prefer HTTPS with a trusted certificate. |
| Org | unset | Exact organization name, 1–256 characters. |
| Bucket | unset | Existing bucket name, 1–256 characters. ALS leaves retention and permissions unchanged. |
| TokenFile | unset | Absolute local file path outside the repository. Use a bucket-write-only token, visible ASCII without spaces, optional trailing newline, at most 4096 bytes including line endings. |

Provision a private directory (0700) and an owner-only file (0400 or 0600 on Unix). ALS checks Unix file permissions and rejects a symlink at the file itself. On Windows restrict the ACL to the service account and administrators. Windows ACLs and parent-directory ownership are operator checks. For containers mount a private read-only file accessible to the service identity. Protect configuration and startup arguments too, since they select the token destination. Never put token contents in settings, arguments, environment variables, URLs or diagnostics.

Unknown integration keys and malformed booleans remain startup errors. Missing bindings, unusable writer settings or a bad token file leave the writer inactive with a fixed warning. The background worker reads the file once at startup. There is no startup connection test. A revoked token or unreachable endpoint is discovered on delivery.

## Delivery and diagnostics

The writer offers no durable replay. It holds up to 256 pending commits and evicts the oldest pending commit on overflow. One worker flushes up to 32 points or 128 KiB after at most five seconds of batch collection. A five-second attempt deadline covers sending and response headers. HTTP 204 acknowledges a batch. Timeouts, transport errors, 408, 429 and 5xx receive up to two retries with identical bytes, jitter and Retry-After capped at 60 seconds. Exhaustion discards the batch and delays the next one by at least 30 seconds. Authentication, TLS, redirects and missing destinations incur a minute pause. Permanent rejections including possible partial writes (422) are discarded. Shutdown cancels pending work.

Look for fixed warnings on standard error and check optional REST status. Active reflects the last successful response and cannot rule out gaps. With Prometheus enabled, inspect:

- `als_influxdb_queue_depth` counts pending commits, excluding the active batch.
- `als_influxdb_last_success_seconds` gives Unix seconds of the last 204, initially zero.
- `als_influxdb_events_total{event="..."}` counts attempt, retry, accepted (batches), failed (failed attempts or worker faults), uncertain (possibly applied attempts), dropped (abandoned or evicted commits) and skipped (commits without an eligible point). Counts can overlap. A lost response can count as uncertain before a successful retry.

## Schema

One sparse `als_weather_v1` point per eligible commit. Tags are `station` (configured Id) and `source` (local or cloud). Time is observed UTC Unix milliseconds. Local seconds remain whole seconds. All fields are floats. Zero is retained. Only valid dated fields supplied in this commit qualify. The source and family age limit applies at receipt, with equality stale. No carry-forward, derived ALS values, clock skew, invalid, conflicting, duplicate, older or untimed updates, raw intervals or flags other than the reported lightning battery code are exported. Configured cloud polling remains independent.

Equal timestamps can add fields. A later conflict cannot retract a write. A restart clears in-memory deduplication and replay can overwrite matching fields. Query one source explicitly and show gaps. Historical rows must never determine safety or current sensor health.

### Reported lightning telemetry

Lightning telemetry uses the field names below. Each observation can include up to four of them. The measurement, tags, point timestamp, float storage and configuration remain unchanged. A lightning-only observation can produce a point. No historical data is backfilled.

| Core key | InfluxDB field | Meaning |
|---|---|---|
| `Lightning_Day` | `lightning_daily_count` | Reported daily count, including zero and decreases. |
| `Lightning_Distance` (local) | `lightning_distance_reported_km` | Raw magnitude in documented local kilometres. |
| `Lightning_Distance` (cloud) | `lightning_distance_reported_mi` | Raw magnitude in documented cloud miles. |
| `Lightning_Time` | `lightning_last_strike_unix_ms` | Last reported strike instant, UTC Unix milliseconds. |
| `Batt_Lightning` | `lightning_battery_raw` | Reported 0 or 1 without a health interpretation. |

For a graph, select one station and source. Plot each report at its observation time. A console may repeat the same historical strike for hours. Repeated values at distinct eligible times are retained. Never count rows as strikes, sum repeated daily counts or assume a decrease proves a daily reset. A zero count can coexist with an old strike. Missing fields stay absent.

Local strike seconds and cloud milliseconds are decoded once. The archive preserves exact integer milliseconds. A zero strike timestamp has no established event meaning and is omitted for both sources, as are invalid and clock-skewed strike times. Zero distance remains valid. A distance without a simultaneous valid event time is an unassociated reading. ALS performs no distance conversion for archival. Source units are documented and have not yet been physically verified.

The age check applies to the report at receipt, independently for the lightning and battery families. An old strike can appear in a fresh observation. No detector health, battery health or safe interval can be inferred. Lightning protection remains unavailable until supported lightning protection is separately available.



## Verify and troubleshoot

Enable REST and inspect influxDB status, or enable Prometheus and inspect als_influxdb_events_total and queue depth. Query measurement als_weather_v1 in your bucket, selecting the configured station and source. For example in Flux:

```text
from(bucket: "example-bucket")
  |> range(start: -1h)
  |> filter(fn: (r) => r._measurement == "als_weather_v1" and r.station == "example-station" and r.source == "local")
```

A successful 204 delivery does not prove an unbroken archive. Inspect dropped/uncertain counters and gaps. No data can mean an automatic station identity, stale/untimed reports, disabled output, rejected credentials or an unavailable endpoint. Check HTTPS trust and private file permissions before investigating measurements. See the [exact field patterns]({% link reference/measurements.md %}) and [credential guidance]({% link administration/security.md %}).
