---
layout: default
title: Alpaca protocol reference
parent: Reference
nav_order: 3
---

# Alpaca protocol reference

ALS provides IPv4 UDP discovery v1 and Alpaca API v1. An `alpacadiscovery1` request receives an AlpacaPort response for the actual HTTP port. Devices share discovery but have independent connection state. Use stable distinct GUIDs and explicit device numbers. Discovery does not traverse every broadcast/NAT/container boundary; direct address entry remains useful.

GET common members: name, description, driverinfo, driverversion, interfaceversion, supportedactions, connected, connecting, devicestate. PUT connect/disconnect and legacy connected change device-wide shared connection state. No custom actions are supported. ObservingConditions interface version is 2 and SafetyMonitor is 3; application version is separate.

ObservingConditions provides temperature, dewpoint, humidity, pressure, windspeed, winddirection and cloud rainrate when valid evidence exists. averageperiod is 0 hours; PUT accepts only zero. sensordescription and timesincelastupdate accept SensorName. Windgust, local rainrate, cloudcover, skybrightness, skyquality, skytemperature and starfwhm have no supported mapping. Refresh cannot force a new station upload. See the dedicated guide for exact units/provenance.

SafetyMonitor exposes issafe and devicestate. It is experimental; consult its guide before enabling. Clients must treat communication loss as unsafe.

Send unsigned client and transaction IDs; use a fresh transaction ID per request. GET query keys are case-insensitive; PUT uses specified form casing. Request bodies are limited to 16 KiB. HTTP 200 still requires ErrorNumber=0. Envelopes echo ClientTransactionID, assign ServerTransactionID and include Value for successful reads. Unsupported/void/error calls can omit Value.

| ErrorNumber | Meaning |
|---|---|
| 1024 | Unsupported member/property |
| 1025 | Unknown sensor or unsupported averaging |
| 1031 | Connect first |
| 1280 | Supported measurement without usable current evidence |

Bad method/device/parameters may return HTTP 400; unexpected failures can return 500. DeviceState omits unavailable readings, and includes a common TimeStamp only when its returned readings share trusted timing. Separate requests can see different observations.
