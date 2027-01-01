---
layout: default
title: Alpaca ObservingConditions
nav_order: 5
---

# Alpaca ObservingConditions

ALS can publish one ASCOM ObservingConditions V2 device over Alpaca v1. It reads the outdoor channels of one explicitly bound station and source. It works with REST and Prometheus disabled. It never starts cloud polling or evaluates safety. The independent [Phase 7A SafetyMonitor](SAFETY_MONITOR.md) shares management and discovery.

## Configure the device

The device is **off by default**. With it off, ALS registers no Alpaca routes or UDP service. To try it locally, merge this example into `configuration.local.json` in the working directory. Generate a new GUID once with `[guid]::NewGuid()` in PowerShell or `uuidgen` on Linux and replace the placeholder. Restart ALS.

```json
{
  "Api": { "HostUrl": "http://127.0.0.1:8091" },
  "Weather": {
    "Stations": [
      { "Id": "garden", "SingleSenderLocal": true }
    ]
  },
  "Integrations": {
    "Alpaca": {
      "DiscoveryPort": 32227,
      "ObservingConditions": {
        "Enabled": true,
        "StationId": "garden",
        "Source": "Local",
        "UniqueId": "REPLACE-WITH-YOUR-OWN-GUID",
        "DeviceNumber": 0,
        "Name": "Garden weather"
      }
    }
  }
}
```

- The example uses a loopback-only listener for local testing. For station uploads and remote clients choose an accessible IPv4 HTTP address and free port. Keep the existing listener settings when adding Alpaca to a running installation. All HTTP integrations share the same host.
- `StationId` must exactly match an administrative `Weather:Stations` entry. Use `SingleSenderLocal` only for one anonymous local sender. For a sender reporting a MAC replace that flag with its private `LocalMac` binding. For `Cloud`, supply the corresponding `CloudMac` and configure Ambient Weather polling separately. A station may have both bindings. Never use a passkey as a binding.
- `Source` must be `Local` or `Cloud`, case-insensitive. ALS never switches sources or selects another channel when a reading is missing. A valid device can connect with no observations, including when cloud polling is off.
- `UniqueId` is a required public nonzero hyphenated GUID. Keep it stable across restarts, network changes and renumbering. Give distinct devices different GUIDs. `Name` defaults to `ALS Observing Conditions` and accepts 1–64 printable ASCII characters. `DeviceNumber` defaults to 0 and accepts unsigned 32-bit integers. Some clients have smaller ranges. Use 0 for widest compatibility.
- `Integrations:Alpaca:DiscoveryPort` defaults to UDP 32227 and accepts 1–65535. Keep the default unless clients use another port. For example, override the enable switch with `AmbientWeather_Integrations__Alpaca__ObservingConditions__Enabled=true` or `--Integrations:Alpaca:ObservingConditions:Enabled=true`. Command line takes precedence over prefixed environment variables and then the file.
- Invalid bindings, identity, port or upload route conflicts disable the affected device with a startup warning. Keep ingestion outside `/management`, `/setup` and `/api/v1/observingconditions`. As elsewhere in ALS, unknown integration keys or malformed enable switches fail startup. On UDP failure ALS retries with delays from one to thirty seconds. Direct HTTP remains available. When REST is enabled, `GET /api/v1/status` reports registration and discovery status independently of weather freshness.

## Network access and NINA

**SafetyMonitor client boundary.** Historical [NINA adapter testing](PHASE7A_ALPACA_VERIFICATION.md) observed a previously reported true during communication failure; it is client-specific evidence, not a general client qualification. Every external safety client must treat ALS communication loss as unsafe and invalidate a previously reported safe state. Client reconnection and unattended automation commissioning are deferred until after public preview. Connections are shared within each direct device. Reconnection cannot clear a safety veto.

**Use only on a trusted network.** The default ALS HTTP listener exposes every interface on TCP 8080. There is no built-in authentication or encryption on HTTP. Anyone with access can read weather and device metadata, change the shared connection state and potentially inject station uploads. Station binding cannot authenticate a sender. Keep public names and IDs free of secrets. Restrict TCP and UDP to trusted hosts with a firewall. Never forward these ports to the public internet.

ALS answers IPv4 UDP discovery v1 with the actual HTTP port, using a shared UDP socket. The client sends the 16 ASCII bytes `alpacadiscovery1` and receives a unicast JSON object such as `{"AlpacaPort":8091}`. Loopback HTTP limits discovery to loopback. Use a single IPv4 HTTP listener for discovery. IPv6 multicast and HTTPS-only discovery are unsupported. Broadcasts may not cross VLANs, NAT or Docker bridges. Use the same internal and external HTTP port, allow UDP broadcast traffic on the trusted LAN, or use a client with direct address entry.

1. Check `/management/v1/configureddevices` from the NINA computer. Confirm the expected name and number. Ensure the selected station is reporting fresh, dated values.
2. In a [NINA version with native Alpaca support](https://nighttime-imaging.eu/docs/master/site/requirements.html), enable Alpaca discovery if disabled. Open **Equipment → Weather**, refresh the device list, choose the advertised ObservingConditions name and connect.
3. Compare temperature, humidity and wind with the selected outdoor source. Unsupported properties may appear blank or as NaN in the client. If the device is missing, check the discovery port, subnet and firewall. If connected with missing readings, check the binding, source, station clock and update ages. Disconnect when done. This device cannot establish safe conditions.

## Requests and responses

GET `/management/apiversions`, `/management/v1/description` and `/management/v1/configureddevices` provide API versions, server details and the device registration. GET `/setup` and `/setup/v1/observingconditions/0/setup` show setup guidance. Edit configuration on the host. Browser writes are unavailable.

Use lower-case paths under `/api/v1/observingconditions/{number}/`. GET query keys are case-insensitive. PUT uses URL-encoded form data with the specified key casing. Send positive unsigned 32-bit client IDs and transaction IDs. Use a new transaction ID per request.

```sh
base=http://127.0.0.1:8091/api/v1/observingconditions/0
curl -X PUT -d 'ClientID=42&ClientTransactionID=1' "$base/connect"
curl "$base/devicestate?ClientID=42&ClientTransactionID=2"
curl "$base/timesincelastupdate?SensorName=Temperature&ClientID=42&ClientTransactionID=3"
curl -X PUT -d 'AveragePeriod=0&ClientID=42&ClientTransactionID=4' "$base/averageperiod"
curl -X PUT -d 'ClientID=42&ClientTransactionID=5' "$base/disconnect"
```

HTTP 200 requires checking `ErrorNumber` and `ErrorMessage`. Success has code 0 and an empty message. The JSON envelope echoes `ClientTransactionID` (0 when omitted), assigns `ServerTransactionID` and includes `Value` for successful reads. Errors and void calls omit `Value`. Invalid device numbers, methods and malformed parameters on the Alpaca API return HTTP 400. Unexpected server errors return HTTP 500. Request bodies are limited to 16 KiB.

| Code | Meaning |
|---|---|
| 1024 (0x400) | Unsupported property or method |
| 1025 (0x401) | Unknown sensor or unavailable averaging period |
| 1031 (0x407) | Connect first |
| 1280 (0x500) | Implemented reading without usable current evidence, including missing, invalid, conflicting, stale or untrusted timing |

## Device members

GET `name`, `description`, `driverinfo`, `driverversion`, `interfaceversion` (2) and `supportedactions` (empty) expose metadata. `driverversion` and the management `ManufacturerVersion` report the ALS application version; `interfaceversion` remains the ASCOM ObservingConditions interface version. PUT `connect` and `disconnect` change one shared logical connection to the in-process store. The device starts disconnected. Operations finish immediately, so GET `connecting` returns false. GET `connected` reads the state and legacy PUT accepts `Connected=true` or `false`. Repeated calls are idempotent. Connection state says nothing about station contact. PUT `action`, `commandblind`, `commandbool` and `commandstring` are unsupported.

GET the lower-case property name for an individual reading. All values use the store's validated canonical units. A valid zero is preserved. Missing or unusable current data never causes substitution of historical readings, indoor values or zero.

| Property | Source field and meaning | Output |
|---|---|---|
| Temperature | Outdoor tempf | °C from (°F − 32) × 5/9 |
| DewPoint | Trusted supplied outdoor dew point when available, otherwise calculated Magnus from matching TempF and Humidity. SensorDescription identifies provenance | °C |
| Humidity | Outdoor humidity | % |
| Pressure | baromabsin, absolute station pressure only | hPa from inHg × 33.86389 |
| WindSpeed | windspeedmph | m/s from mph × 0.44704 |
| WindDirection | winddir with speed at the same observation time | Degrees clockwise from north, 360 normalized to 0, calm reported as 0 |
| RainRate | Cloud hourlyrainin only | mm/h from in/h × 25.4 |

Local hourlyrainin is an amount with an unverified window. WindGust requires a three-second peak over two minutes, which the available gust fields do not establish. CloudCover, SkyBrightness, SkyQuality, SkyTemperature and StarFWHM have no verified mapping. Solar irradiance cannot stand in for sky brightness.

- GET `devicestate` uses one immutable station view and one freshness evaluation. Its array of `Name` and `Value` pairs omits unavailable properties. A common observation time appears as ISO 8601 UTC `TimeStamp` only when all returned readings share it. No readings yields an empty list.
- GET `sensordescription?SensorName=Humidity` describes a supported mapping even when disconnected. It does not certify installed hardware. Names are case-insensitive.
- GET `timesincelastupdate?SensorName=Humidity` returns seconds since the last valid dated field observation, including its age at arrival and monotonic elapsed time. A stale reading can have a known age. An invalid update does not reset it. Use an empty `SensorName=` for the most recent supported sensor. Negative means no known age. Receipt time never substitutes for observation time.
- GET `averageperiod` returns 0 hours. PUT accepts only `AveragePeriod=0`. ALS supplies the latest usable observation without additional averaging and retains no rolling series. PUT `refresh` is unsupported because ALS cannot force a station upload or an immediate cloud reading.

## Specification baseline

- [ASCOM Alpaca API Reference v12, 23 February 2026](https://ascom-standards.org/AlpacaDeveloper/ASCOMAlpacaAPIReference.html), especially §§2.2–2.8, 4 and 5 for casing, transactions, errors, management and discovery v1. The specific PUT rule in §2.2.3 and ConformU govern form casing where the online overview generalizes about parameter names.
- [Alpaca Device API v1](https://ascom-standards.org/api/AlpacaDeviceAPI_v1.yaml) and [Management API v1](https://ascom-standards.org/api/AlpacaManagementAPI_v1.yaml), OpenAPI 3.1.1, also available in the [interactive definitions](https://ascom-standards.org/api/).
- [ASCOM Master Interfaces 1.1.0, IObservingConditionsV2](https://ascom-standards.org/newdocs/observingconditions.html), [DeviceState rules](https://ascom-standards.org/newdocs/readall-faq.html) and [TimeStamp rules](https://ascom-standards.org/newdocs/timestamp-faq.html). The Alpaca wire parameter for the two sensor methods is `SensorName`.
