---
layout: default
title: Getting Started
nav_order: 2
---

# Getting Started

Use a self-contained native package or Docker. A normal native installation does not require the .NET SDK or a separate .NET runtime.

## 1. Obtain ALS

Open [GitHub Releases](https://github.com/texasbobs/ambientweather-local-server/releases). The initial version `1.0.0-preview.1` is being prepared; use the procedures below only when its matching assets have actually been published. Do not download an unrelated build because an asset is missing. Choose the [installation guide]({% link installation/index.md %}) for your platform, verify its checksum and extract it.

## 2. Configure ALS

Use the [minimal local configuration]({% link examples/minimal-local.json %}). Save it as `configuration.local.json` in the directory from which you will start ALS. It enables REST and Prometheus for verification, leaves cloud and safety disabled, and binds the single anonymous test sender to public station ID `example-station`. Use it only for one sender that omits a MAC. For a real console reporting a MAC, replace `SingleSenderLocal` with your private `LocalMac` binding. See [multiple stations]({% link weather-station/multiple-stations.md %}).

The example listens on all interfaces at TCP 8080 so a console can reach it. Choose a free configurable port and an address appropriate to your host. The listener is unauthenticated; keep it off the public Internet.

## 3. Configure your weather station

Set your console's custom-server destination to the reachable ALS host, configured port and `/api/ambientweather/metrics`. Follow [console configuration]({% link installation/setup-ambientweather-console.md %}); do not enter `0.0.0.0` or `*` as the console destination. Keep synthetic testing separate from a real station and its archive.

## 4. Start ALS

From the directory containing your configuration, run `./als` on Linux or `.\als.exe` in PowerShell on Windows. Docker users follow the dedicated CLI or Compose procedure. Leave the foreground process running.

## 5. Verify your first observation

On the ALS host, open `http://127.0.0.1:8080/api/v1/weather/stations`. After a dated report, read the selected station's current weather and health. A successful ingestion request alone does not establish usable measurements.

For an isolated test instance with no console connected, submit one synthetic report. Both commands generate the current UTC timestamp in the console upload format and URL-encode each query value. Use the variant for your host.

Bash (Linux):

```bash
timestamp=$(date -u '+%Y-%m-%d %H:%M:%S')
curl --fail-with-body --silent --show-error --get \
  --data-urlencode "dateutc=$timestamp" \
  --data-urlencode 'tempf=68' \
  --data-urlencode 'humidity=40' \
  --data-urlencode 'windspeedmph=0' \
  --output /dev/null --write-out 'HTTP %{http_code}\n' \
  'http://127.0.0.1:8080/api/ambientweather/metrics'
```

PowerShell (Windows):

```powershell
$timestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture)
curl.exe --fail-with-body --silent --show-error --get `
  --data-urlencode "dateutc=$timestamp" `
  --data-urlencode 'tempf=68' `
  --data-urlencode 'humidity=40' `
  --data-urlencode 'windspeedmph=0' `
  --output NUL --write-out 'HTTP %{http_code}\n' `
  'http://127.0.0.1:8080/api/ambientweather/metrics'
```

Expect `HTTP 200` and an empty response body. Then visit `http://127.0.0.1:8080/api/v1/weather/stations/example-station/current?source=local`. The measurements should include `outdoor_temperature_c: 20` and `humidity_pct: 40`; zero wind is retained. The timestamp varies with your test. Use `/health?source=local` for per-sensor age and validity. Stop the test before connecting real sources.

Stop foreground ALS with Ctrl+C. Keep configuration and persistent safety data when replacing a version. See [upgrades]({% link administration/upgrading.md %}).
