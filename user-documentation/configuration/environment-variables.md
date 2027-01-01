---
layout: default
title: Environment variables
parent: Configuration
nav_order: 2
---

# Environment variables

Use AmbientWeather_ followed by the exact configuration key with colons replaced by double underscores. Values are strings parsed by the same configuration binder. For example:

```sh
export AmbientWeather_Api__HostUrl=http://127.0.0.1:8091
export AmbientWeather_Integrations__RestApi__Enabled=true
./Api
```

PowerShell equivalents:

```powershell
$env:AmbientWeather_Api__HostUrl = 'http://127.0.0.1:8091'
$env:AmbientWeather_Integrations__RestApi__Enabled = 'true'
.\Api.exe
```

For arrays, Weather:Stations:0:Id becomes AmbientWeather_Weather__Stations__0__Id. Command line overrides these variables; variables override configuration.local.json. Restart after edits. Process environments can expose credentials to administrators and diagnostics; prefer owner-restricted configuration and the required InfluxDB TokenFile. Do not dump the environment into logs or support requests.
