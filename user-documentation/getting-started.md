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

From the directory containing your configuration, run `./Api` on Linux or `.\Api.exe` in PowerShell on Windows. Docker users follow the dedicated CLI or Compose procedure. Leave the foreground process running.

## 5. Verify your first observation

On the ALS host, open `http://127.0.0.1:8080/api/v1/weather/stations`. After a dated report, read the selected station's current weather and health. A successful ingestion request alone does not establish usable measurements.

For an isolated test instance with no console connected, this Python standard-library command submits one synthetic report using the current UTC time:

```sh
python -c "import datetime,urllib.parse,urllib.request; q=urllib.parse.urlencode({'dateutc':datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%d %H:%M:%S'),'tempf':68,'humidity':40,'windspeedmph':0}); r=urllib.request.urlopen('http://127.0.0.1:8080/api/ambientweather/metrics?'+q,timeout=5); print(r.status)"
```

Use `python3` if that is your platform's Python command. Python is needed only for this optional test, not for ALS. The expected HTTP result is `200` with an empty body. Then visit `http://127.0.0.1:8080/api/v1/weather/stations/example-station/current?source=local`. The measurements should include `outdoor_temperature_c: 20` and `humidity_pct: 40`; zero wind is retained. The timestamp varies with your test. Use `/health?source=local` for per-sensor age and validity. Stop the test before connecting real sources.

Stop foreground ALS with Ctrl+C. Keep configuration and persistent safety data when replacing a version. See [upgrades]({% link administration/upgrading.md %}).
