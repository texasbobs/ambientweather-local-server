---
title: Phase 7A SafetyMonitor
---

# Experimental SafetyMonitor

The Alpaca `driverversion` reports the ALS application version. `interfaceversion` remains the ASCOM SafetyMonitor interface version 3.

**No lightning protection.** Lightning detector field qualification and any lightning safety implementation are deferred until after public preview. The Phase 7B [physical verification](PHASE7_ARCHITECTURE.md#6-phase-7b-lightning--physical-prerequisite) and separate approval remain prerequisites. A request to enable lightning invalidates the policy. No lightning safety behavior is represented as qualified. Never use ALS alone to protect equipment. Commission with actuators isolated, independent interlocks and a verified procedure for revoking permission on disconnect, timeout, stale responses or errors. Do not automate reopening.

SafetyMonitor is disabled by default. No evaluator, queue or state access is needed when disabled. REST, ObservingConditions, cloud polling and Prometheus are independent. Use a trusted, restricted network. Anyone with HTTP access can inject observations or disconnect clients. Check station placement, acquisition cadence, upload delay, source time accuracy, closure time and worst-case loss detection independently.

**Historical adapter evidence.** The installed NINA adapter continued returning the last true after server termination, repeated connection failures and invalid responses. This is client-specific evidence only. External-client reconnection and unattended automation commissioning are deferred until after public preview. Safety clients must treat ALS communication loss as unsafe, invalidate previously reported safe status and initiate their configured procedures. See [failure measurements and limitations](PHASE7A_ALPACA_VERIFICATION.md). A safety system must independently require a fresh successful response within a site-qualified deadline, interlock roof movement and inhibit automatic reopening.

## Illustrative roll-off roof observatory policy

This complete **illustrative bench policy has no operational approval**. It covers wind, repeated and severe gusts, humidity, calculated dew spread and both local rain channels. Lightning is explicitly excluded. All numbers are synthetic. Do not deploy these thresholds.

Assume one isolated MAC-less console and a simulator representing a roll-off roof. Keep real drives disconnected. Test initial inhibition, sustained clear readings, each trip, lost contact, restart and blocked recovery. In this example a second gust at or above 12 m/s within 180 seconds trips the monitor, as does one gust at or above 18 m/s. Startup owes at least 1,800 seconds plus recovery. A clear reading does not command roof motion. A site operator must separately verify mount clearance, obstacle and position interlocks, independent rain and lightning protection, closure time and a supervised return. Do not derive sensing or closure deadlines from this example. Physical power-loss testing and certification of storage hardware, power supplies and virtualization infrastructure are outside ALS application qualification; this does not change ALS software persistence or fail-unsafe requirements.

Merge into configuration.local.json, select an existing restricted persistent local directory and generate separate stable GUIDs. The device name defaults to ALS Safety Monitor, its number to 0 and the shared UDP discovery port to 32227. No safety policy defaults can arm the monitor.

~~~json
{
  "Api": { "HostUrl": "http://127.0.0.1:8091" },
  "Weather": { "Stations": [ { "Id": "roof-bench", "SingleSenderLocal": true } ] },
  "Integrations": {
    "RestApi": { "Enabled": true },
    "Alpaca": { "SafetyMonitor": {
      "Enabled": true, "UniqueId": "00000000-0000-4000-8000-000000000001"
    } }
  },
  "Safety": {
    "StationId": "roof-bench", "Source": "Local",
    "State": {
      "Directory": "/var/lib/als/safety",
      "InstallationId": "00000000-0000-4000-8000-000000000002", "Revision": 1
    },
    "Timing": {
      "SilenceSeconds": 150, "EvaluationGapSeconds": 5, "DeliverySeconds": 5,
      "ClockToleranceSeconds": 2, "RecoverySeconds": 120, "ClearObservations": 3,
      "StorageCheckSeconds": 10, "StorageTimeoutSeconds": 2
    },
    "RequiredSensors": {
      "WindSpeedMph": { "MaxAgeSeconds": 150 }, "WindGustMph": { "MaxAgeSeconds": 150 },
      "TempF": { "MaxAgeSeconds": 150 }, "Humidity": { "MaxAgeSeconds": 150 },
      "HourlyRainIn": { "MaxAgeSeconds": 150 }, "DailyRainIn": { "MaxAgeSeconds": 150 }
    },
    "Rules": {
      "Wind": { "Enabled": true, "Trip": 9, "Clear": 6, "MinUnsafeSeconds": 300, "RecoverySeconds": 120, "ClearObservations": 3 },
      "Gust": { "Enabled": true, "Trip": 12, "Clear": 8, "Exceedances": 2, "WindowSeconds": 180, "ImmediateTrip": 18,
        "MinUnsafeSeconds": 300, "RecoverySeconds": 120, "ClearObservations": 3 },
      "Humidity": { "Enabled": true, "Trip": 85, "Clear": 75, "MinUnsafeSeconds": 180, "RecoverySeconds": 120, "ClearObservations": 3 },
      "DewSpread": { "Enabled": true, "Trip": 2, "Clear": 4, "MinUnsafeSeconds": 180, "RecoverySeconds": 120, "ClearObservations": 3 },
      "Rain": { "Enabled": true, "Trip": 0.1, "Clear": 0, "DailyIncreaseMm": 0.1,
        "MinUnsafeSeconds": 1800, "RecoverySeconds": 300, "ClearObservations": 4 },
      "Lightning": { "Enabled": false }
    }
  }
}
~~~

The example binds loopback for synthetic uploads. Use the exact Weather station ID. SingleSenderLocal requires an isolated MAC-less sender. Otherwise configure LocalMac. Cloud requires CloudMac, explicit Source Cloud and a separately configured enabled collector. Cloud production qualification remains open. No source fallback occurs. Command line overrides prefixed environment variables and then the file, for example `--Safety:Rules:Gust:Exceedances=3` and `AmbientWeather_Safety__Rules__Gust__Exceedances=3`. Restart and migrate state after changing the policy.

Explicitly enable or exclude every rule. Enable at least one. List every dependency in RequiredSensors. Additional presence checks can use any of the six illustrated channels, excluding DailyRainIn for cloud. The stricter of store and safety freshness applies. Age includes upstream delay. Silence bounds receipt age independently. Invalid, conflicting, untimed, skewed or expired input blocks clearance. Omissions never renew a reading. Exact expiry is unsafe.

| Rule | Interpretation |
|---|---|
| Wind | WindSpeedMph normalized to m/s. |
| Gust | Native WindGustMph in m/s. Count distinct observations at or above Trip in the trailing WindowSeconds, excluding the left endpoint. A low between them does not erase earlier highs. Omit ImmediateTrip to disable the independent severe trigger. A single ordinary high cannot trip a clear rule. Verify the source aggregation window, especially for cloud. |
| Humidity | Outdoor RH in percent, 0–100. |
| DewSpread | Outdoor temperature minus calculated dew point in °C. Trip at or below Trip and clear at or above Clear. A supplied dew point never replaces the required pair. |
| Rain | Local HourlyRainIn amount in mm and increase between consecutive DailyRainIn totals in mm. Unknown positive baseline, reset or decrease blocks. Require stable subsequent totals and clear hourly readings. Cloud uses HourlyRainIn rate in mm/h alone. Remove DailyIncreaseMm and DailyRainIn for cloud. Independently protect against drizzle, gauge lag and increments below the selected threshold. |

Upper limits trip at or above Trip and clear at or below Clear. Use distinct finite nonnegative thresholds with Clear on the safe side. Counts are integers from 2 through 4096. `EvaluationGapSeconds` and `DeliverySeconds` must both be exactly 5; these fixed safety limits are not operator-tunable. The single evaluator path reevaluates time-dependent state with a maximum one-second idle sleep. ClockToleranceSeconds bounds divergence between UTC and monotonic elapsed time. Verify UTC independently. No configuration bypasses integrity checks.

Each trip starts or extends MinUnsafeSeconds. Require complete new clear sets strictly after the hold, spanning RecoverySeconds and reaching ClearObservations for each rule and the global gate. Hysteresis preserves a clear rule inside its band and interrupts unfinished recovery. A stalled worker, missed update, invalid clock or uncertainty about coverage revokes permission. The 64-entry feed never waits on disk. Overruns require a full new guard. A pending version can transiently return false.

## Offline commissioning and migration

1. Stop the instance and physically isolate automation. Verify ownership, local durable storage and clock. Keep state off temporary, shared or disposable filesystems. In Docker use a dedicated persistent volume. Keep an independent record of revision and guard.
2. In the configuration directory, using the same service identity and overrides as normal startup, run `dotnet /path/to/Api.dll --commission-safety --PreviousGuardSeconds=0` **only for a verified first installation**. This mode creates a new als-safety.bin and exits without starting listeners. It cannot overwrite an existing file. Verify both file and directory durability on the target platform.
3. For migration preserve the old file offline. Verify the prior maximum obligation from the approved record, use a new empty directory, increment Revision and pass that full prior bound as PreviousGuardSeconds. Never substitute zero for an unknown obligation. If the prior history cannot be established, keep automation isolated pending supervised requalification. Never delete a file to clear a hold.
4. Start ALS normally. Both 4096-byte checksummed slots must match the effective policy and have adjacent generations. Every restart waits the greater of the previous guard, all rule minimum holds and the gust window, then requires new evidence and recovery. Downtime earns no credit. The worker flushes and verifies changes in held causes and checks integrity periodically and before clearance. Repeated hazards with unchanged causes share the existing full restart reservation. Storage failures require supervised repair and restart. No network operation clears the file.

## Client contract

Safety clients must treat loss of communication with ALS as an unsafe condition. A previously reported safe state is invalid after communication loss. ALS reports safety status while operational; each external safety client is responsible for detecting communication failure and initiating its configured safety procedures. This boundary is client-agnostic. Client reconnection and unattended automation commissioning are deferred until after public preview, and unattended use remains blocked until those client behaviors are qualified.

Use [Alpaca management and discovery](ALPACA.md). Under /api/v1/safetymonitor/0/ use PUT connect or disconnect, legacy PUT connected, GET connected, connecting, issafe and devicestate. The [V3 interface](https://ascom-standards.org/newdocs/safetymonitor.html) starts disconnected. All clients of one device share its connection. Disconnecting another client revokes its access, while the other device and evaluation continue. A disconnected IsSafe returns ASCOM 0x407. Connected vetoes return false. DeviceState carries IsSafe and a trusted decision TimeStamp when available. No custom actions.

REST status provides safety.isSafe, reasons, enabledRules, excludedRules, lightningAvailable (always false), calculatedDewPoint and decision metadata when available. An addressable device with an invalid policy stays unsafe. Invalid identity, duplicate GUID or route collision prevents registration. Missing or corrupt storage, unavailable evidence and remaining holds appear as machine-readable vetoes. Remaining seconds are lower bounds. Read [the decision contract](PHASE7_ARCHITECTURE.md#7-interfaces-and-failure-semantics) for reason categories. A positive response covers only enabled checks at capture time.

## Verification and remaining limits

See the [Phase 7A completion report](PHASE7A_COMPLETION.md) and [ASCOM and NINA verification](PHASE7A_ALPACA_VERIFICATION.md). The NINA adapter measurements are historical client-specific evidence, not client-agnostic communication-loss qualification. Neither software checks nor the illustrative configuration qualify a site. Physical Raspberry Pi qualification and external-client commissioning are deferred until after public preview; lightning remains unavailable. Physical power-loss and infrastructure certification are outside ALS application qualification.
