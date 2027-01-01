---
layout: default
title: Safety configuration
parent: Configuration
nav_order: 4
---

# Safety configuration

SafetyMonitor is experimental, disabled by default and not qualified for unattended safety automation. There are no default thresholds that can arm it. These settings are conditional on enabling the device and require site-specific review. All require restart; none accepts a secret. Installation identity and the policy fingerprint must remain compatible with the persistent state. Never delete or replace incompatible state to obtain a safe response.

| Exact key / pattern | Type | Default | Validation and purpose |
|---|---|---|---|
| Safety:StationId | string | empty | Exact administrative station; required when enabled. |
| Safety:Source | string | empty | Local or Cloud; cloud requires active collector and binding. |
| Safety:State:Directory | string | unset | Absolute local persistent path; network UNC paths rejected. |
| Safety:State:InstallationId | GUID | unset | Nonzero installation identity; preserve for this installation. |
| Safety:State:Revision | integer | unset | Positive operator policy revision. |
| Safety:RequiredSensors:SENSOR:MaxAgeSeconds | integer | unset | 1–31536000 seconds; each enabled rule dependency required; stricter store/safety limit wins. |
| Safety:Rules:RULE:Enabled | nullable boolean | unset | Explicit true/false for wind, gust, humidity, dewSpread, rain and lightning; lightning must be false; at least one other rule enabled. |
| Safety:Timing:SilenceSeconds | integer | unset | 1–31536000 seconds. |
| Safety:Timing:EvaluationGapSeconds | integer | unset | Exactly 5 seconds; fixed, not operator tunable. |
| Safety:Timing:DeliverySeconds | integer | unset | Exactly 5 seconds; fixed, not operator tunable. |
| Safety:Timing:ClockToleranceSeconds | integer | unset | 1–31536000 seconds. |
| Safety:Timing:RecoverySeconds | integer | unset | 1–31536000 seconds. |
| Safety:Timing:ClearObservations | integer | unset | 2–4096 observations. |
| Safety:Timing:StorageCheckSeconds | integer | unset | 1–31536000 seconds. |
| Safety:Timing:StorageTimeoutSeconds | integer | unset | 1–31536000 seconds. |
| Safety:Rules:RULE:MinUnsafeSeconds | integer | 0 for integer fields; unset for thresholds | Enabled rule hold: 1–31536000 seconds. |
| Safety:Rules:RULE:RecoverySeconds | integer | 0 for integer fields; unset for thresholds | Enabled rule clear span: 1–31536000 seconds. |
| Safety:Rules:RULE:ClearObservations | integer | 0 for integer fields; unset for thresholds | Enabled rule recovery count: 2–4096. |
| Safety:Rules:RULE:Trip | nullable number | 0 for integer fields; unset for thresholds | Finite nonnegative trip threshold. Wind/gust m/s; humidity percent ≤100; dew spread °C; local rain mm, cloud rain mm/h. |
| Safety:Rules:RULE:Clear | nullable number | 0 for integer fields; unset for thresholds | Distinct safe-side threshold; less than Trip except dew spread greater than Trip and ≤105 °C. |
| Safety:Rules:RULE:Exceedances | integer | 0 for integer fields; unset for thresholds | Gust only: 2–4096; zero for other rules. |
| Safety:Rules:RULE:WindowSeconds | integer | 0 for integer fields; unset for thresholds | Gust only: 1–31536000 seconds; zero for other rules. |
| Safety:Rules:RULE:ImmediateTrip | nullable number | 0 for integer fields; unset for thresholds | Gust only: optional finite threshold greater than Trip; null elsewhere. |
| Safety:Rules:RULE:DailyIncreaseMm | nullable number | 0 for integer fields; unset for thresholds | Local rain only: finite positive mm increment; null elsewhere. |

RULE expands to Wind, Gust, Humidity, DewSpread, Rain and Lightning (case-insensitive). SENSOR can be WindSpeedMph, WindGustMph, TempF, Humidity, HourlyRainIn and, for local rain, DailyRainIn. Wind needs wind speed; Gust needs reported gust; Humidity needs humidity; DewSpread needs matching temperature and humidity; local Rain needs both rain fields and Cloud Rain only hourly rate. Extra required inputs from that supported set also block clearance when absent. Explicitly exclude every unused rule and include all dependencies of enabled rules.

## Complete illustrative bench configuration

The following JSON is a Linux example with a POSIX state directory. On Windows, use the downloadable [Windows safety bench example]({% link examples/safety-bench-windows.json %}), which uses a drive-qualified local directory. `Safety:State:Directory` must be an absolute local path in the syntax of the operating system running ALS; UNC/network paths are rejected. The synthetic policy is a **bench example, not operationally approved thresholds**. The device is left disabled. Do not enable it around equipment until a complete site policy, independent protection and client communication-loss behavior have been reviewed. Change paths and identities privately before any commissioning.

```json
{
  "Api": {
    "HostUrl": "http://127.0.0.1:8091"
  },
  "Weather": {
    "Stations": [
      {
        "Id": "roof-bench",
        "SingleSenderLocal": true
      }
    ]
  },
  "Integrations": {
    "RestApi": {
      "Enabled": true
    },
    "Alpaca": {
      "SafetyMonitor": {
        "Enabled": false,
        "UniqueId": "00000000-0000-4000-8000-000000000001"
      }
    }
  },
  "Safety": {
    "StationId": "roof-bench",
    "Source": "Local",
    "State": {
      "Directory": "/var/lib/als/safety",
      "InstallationId": "00000000-0000-4000-8000-000000000002",
      "Revision": 1
    },
    "Timing": {
      "SilenceSeconds": 150,
      "EvaluationGapSeconds": 5,
      "DeliverySeconds": 5,
      "ClockToleranceSeconds": 2,
      "RecoverySeconds": 120,
      "ClearObservations": 3,
      "StorageCheckSeconds": 10,
      "StorageTimeoutSeconds": 2
    },
    "RequiredSensors": {
      "WindSpeedMph": {
        "MaxAgeSeconds": 150
      },
      "WindGustMph": {
        "MaxAgeSeconds": 150
      },
      "TempF": {
        "MaxAgeSeconds": 150
      },
      "Humidity": {
        "MaxAgeSeconds": 150
      },
      "HourlyRainIn": {
        "MaxAgeSeconds": 150
      },
      "DailyRainIn": {
        "MaxAgeSeconds": 150
      }
    },
    "Rules": {
      "Wind": {
        "Enabled": true,
        "Trip": 9,
        "Clear": 6,
        "MinUnsafeSeconds": 300,
        "RecoverySeconds": 120,
        "ClearObservations": 3
      },
      "Gust": {
        "Enabled": true,
        "Trip": 12,
        "Clear": 8,
        "Exceedances": 2,
        "WindowSeconds": 180,
        "ImmediateTrip": 18,
        "MinUnsafeSeconds": 300,
        "RecoverySeconds": 120,
        "ClearObservations": 3
      },
      "Humidity": {
        "Enabled": true,
        "Trip": 85,
        "Clear": 75,
        "MinUnsafeSeconds": 180,
        "RecoverySeconds": 120,
        "ClearObservations": 3
      },
      "DewSpread": {
        "Enabled": true,
        "Trip": 2,
        "Clear": 4,
        "MinUnsafeSeconds": 180,
        "RecoverySeconds": 120,
        "ClearObservations": 3
      },
      "Rain": {
        "Enabled": true,
        "Trip": 0.1,
        "Clear": 0,
        "DailyIncreaseMm": 0.1,
        "MinUnsafeSeconds": 1800,
        "RecoverySeconds": 300,
        "ClearObservations": 4
      },
      "Lightning": {
        "Enabled": false
      }
    }
  }
}
```

The downloadable [safety-bench.json]({% link examples/safety-bench.json %}) contains the Linux version of this object. See [SafetyMonitor]({% link integrations/safety-monitor.md %}) for persistent state creation, holds, failure behavior and client responsibilities.
