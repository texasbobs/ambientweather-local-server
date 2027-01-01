# Phase 7A Alpaca and NINA verification

29 December 2026 • synthetic loopback only • no actuators

**The adapter returned cached true during communication loss.** This probe measured individual `IsSafe` calls. It cannot establish whether NINA continued to report safe, how SafetyMonitor Hub combined its inputs or what the Advanced Sequencer would have done. Unattended operation remains unapproved.

## Connection semantics and implementation decision

- [ASCOM principles](https://ascom-standards.org/About/Characteristics.htm) assign responsibility for coordinating conflicting operations to the applications. [Alpaca API Reference v12, §§1.2, 1.7 and 2.6](https://ascom-standards.org/AlpacaDeveloper/ASCOMAlpacaAPIReference.html) allows multiple devices per endpoint and optional caller identifiers. An omitted or repeated ClientID cannot establish exclusive ownership or reliable reference counts.
- [ISafetyMonitorV3](https://ascom-standards.org/newdocs/safetymonitor.html) and [IObservingConditionsV2](https://ascom-standards.org/newdocs/observingconditions.html), particularly Connected, Connect, Disconnect and Connecting, describe the device connection. Their hub example maintains a downstream connection until the last driver disconnects. ALS presents two direct in-process software devices. Neither mediates separate downstream driver sessions. Sharing discovery, management and an HTTP endpoint does not make ALS a connection hub.
- ALS consequently keeps one connection per device. Calls are serialized through the final guarded read on that device. The operation completes immediately, Connecting is false and legacy Connected writes remain supported. A disconnect ordered before IsSafe prevents a successful true. Another client can reconnect. Clients needing exclusive control must coordinate. No session table or ClientID-based authorization was introduced.
- IsSafe and DeviceState capture the same evaluator used by REST. A disconnected IsSafe returns 0x407 without a value and DeviceState is empty. A known connected veto returns successful false. Evaluation and holds continue across disconnects. No connect method resets weather, elapsed time, evidence, faults or policy.

## Regression evidence

[AlpacaTests](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/UnitTests/AlpacaTests.cs) interleaves 48 requests from two HTTP clients, verifies distinct server transactions, disconnects one client through the other, checks device independence and exercises both same-number devices. Tests cover conflicting identity, route precedence, disabled routes, malformed forms and cancellation. The active-body test writes only a prefix into a backpressured pipe, waits for consumption, cancels before supplying the rest and checks that no command ran or response started. UDP checks include a port already occupied and an injected receive timeout after successful bind, followed by a reply from a replacement socket.

[SafetyContinuityTests](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/UnitTests/SafetyContinuityTests.cs) holds a monitor read open, publishes a hazard, races a second client disconnect and reconnects during a hold. It checks both IsSafe and DeviceState and a later stop veto.

## Installed NINA adapter

The Windows probe loaded NINA.Equipment 3.2.0.9001 and instantiated its actual AscomSafetyMonitor adapter against device 0 on an ephemeral IPv4 loopback endpoint. The isolated .NET 10 ALS host used one synthetic local sender, REST, both devices, a 60-second humidity age and contact bound, 85/75 percent trip/clear, one-second hold, one-second recovery and two advancing sets. These deliberately short simulation settings are unrelated to the [illustrative roof policy](SAFETY_MONITOR.md). No NINA settings, profiles or connected hardware were changed. Times below are observed elapsed times of individual adapter calls unless stated otherwise. The probe called properties explicitly. It did not measure GUI poll cadence.

For fault cases, **Fail** means the adapter returned true without a fresh successful response. The result applies only to the adapter call.

| Sequence | Observed behavior | Adapter result |
|---|---|---|
| Cold start, synthetic RH 60%, then 99% | Connected in 228 ms. IsSafe returned false, then true after qualifying evidence, then false on trip | Pass |
| Disconnect by another client during veto | IsSafe false. Reading Connected caused the adapter to reconnect in 72 ms. IsSafe stayed false until recovery | Pass |
| Separate trial starting safe, trip while disconnected | Reading Connected reconnected in 83 ms. REST and direct IsSafe were false. Two adapter reads one second apart were false. New qualifying reports restored true | Pass |
| Terminate isolated ALS after last true | All 24 reads returned true through **296.446 seconds** after termination. First read completed in under 1 ms. Subsequent connection-refused retries included reads taking about 13 seconds | Fail |
| Simulated HTTP 200 Alpaca driver error 0x501 | Three DeviceState requests, driver exception, adapter returned true in 420 ms | Fail |
| HTTP 503 | Three requests, adapter returned true in 426 ms | Fail |
| Malformed JSON | Three requests, JSON decoding errors, adapter returned true in 431 ms | Fail |
| Accepted HTTP connections with no response | Six requests across three logged timeout attempts. Adapter returned true after **60.779 seconds** | Fail |
| Restart same ALS installation and endpoint | First IsSafe false in 20 ms. Reading Connected triggered automatic reconnection in 12 ms. Explicit connect also succeeded. IsSafe remained false until fresh recovery, then true | Pass |

After termination the test waited 250 ms between completed reads. The error responder then temporarily occupied the same loopback address, serving one fault mode at a time. It never returned a positive property. The timed-out test held responses open, simulating application-level loss. Network packet dropping, actual power loss and real LAN outage were not exercised. The repeated true values outlasted the configured weather age. The last measurement is a lower bound on persistence, not an automatic expiry time.

Sanitized excerpts from the actual adapter probe, with ephemeral ports, paths, identifiers and stack traces removed. Final numbers are milliseconds.

~~~text
RESULT IsSafe True 12960
elapsed 296.446
GET /api/v1/safetymonitor/0/devicestate
ASCOM.DriverException: simulated
RESULT IsSafe True 420
System.TimeoutException: Dynamic client timeout for method DeviceState
RESULT IsSafe True 60779
test restart
RESULT IsSafe False 20
RESULT Connected True 12
RESULT connect True 11
RESULT IsSafe False 0
test qualified
RESULT IsSafe True 1
~~~

The probe observed the adapter fetching DeviceState and retrying after failures. The results are consistent with retaining a last-known value. They do not establish the internal cache policy or what the GUI would command. A positive Connected property can result from automatic reconnection. Neither that property nor the last Boolean demonstrates a fresh decision. No server change can force a client to discard its previous value when the server is unreachable.

## Deferred after public preview: client-specific qualification plan

The following plan is retained as the historical NINA/Hub/Advanced Sequencer proposal. The maintainer deferred external safety-client reconnection and unattended automation commissioning until after public preview. This is a client-specific procedure, not the client-agnostic responsibility boundary in `SAFETY_MONITOR.md`; it is not a public-preview release gate and does not qualify unattended use.

The maintainer previously observed NINA and the SafetyMonitor Hub plugin switch to unsafe almost immediately after All Sky camera and UPS disconnections. These observations concern other inputs. They provide useful comparison cases but no measured deadline for ALS communication loss.

With actuators isolated, record the installed versions, profile, Hub inputs, polling intervals and timeouts. Test the actual NINA GUI with ALS directly and through SafetyMonitor Hub, both idle and with the Advanced Sequencer running. Compare a monitor absent at startup, explicit unsafe, driver errors, malformed replies, timeouts, network loss, server termination, restart and automatic reconnection. Correlate timestamps for the last successful response, connection state, adapter value, Hub decision, GUI status and sequencer actions. Verify loss of permission within the site deadline and no automatic reopening on recovery. Supervised site tests must separately verify physical interlocks and closure. No independent watchdog was implemented in Phase 7A.

## Official conformance results

[ASCOM Conform Universal](https://github.com/ASCOMInitiative/ConformU/releases) 4.5.3.56334, 64-bit Linux on Ubuntu 22.04, ran against the clean Phase 7A API build. Both devices were enabled in the same process with separate GUIDs, device number 0 for each type and ephemeral loopback HTTP and UDP ports. The synthetic feed used fresh UTC observations with 59 °F, 65% RH, 29.5 inHg absolute pressure, wind 10 mph at 180 degrees and no supplied dew point. Only humidity governed this isolated trial. REST showed startup false, qualified true at station version 4 and false with humidity_high and minimum_hold after a 91% observation at version 5. Both versions matched processedVersion.

Reproduction commands after configuring the test host and setting BASE to its loopback URL without a trailing slash:

~~~sh
conformu alpacaprotocol "$BASE/api/v1/safetymonitor/0" -n safety-protocol.log -r safety-protocol.json
conformu conformance "$BASE/api/v1/safetymonitor/0" -n safety-device.log -r safety-device.json
conformu alpacaprotocol "$BASE/api/v1/observingconditions/0" -n weather-protocol.log -r weather-protocol.json
conformu conformance "$BASE/api/v1/observingconditions/0" -n weather-device.log -r weather-device.json
~~~

| Device | Protocol | Device conformance | Selected evidence |
|---|---|---|---|
| SafetyMonitor V3 | Exit 0, no errors, issues or information alerts | Exit 0, no errors, warnings or issues | Legacy connected true/false, Connect, interface 3, DeviceState with IsSafe true and UTC TimeStamp 2026-12-29T21:32:37Z, direct IsSafe true |
| ObservingConditions V2 | Exit 0, no errors, issues or information alerts | Exit 0, no errors, warnings or issues | Interface 2, DeviceState outdoor temperature 15 °C, humidity 65%, derived dew point 8.4695056381245 °C |

Both device reports recorded all members within their response targets. These are protocol and driver checks during qualified weather. The unsafe transitions were observed separately through REST and the NINA probe. A passing protocol result cannot establish client behavior on loss of contact.

The longer NINA communication-loss sequence used the closure build before the final feed validation refactor. The separate trip-while-disconnected trial used the revised feed validation. The adapter and Alpaca connection code were unchanged between these probes. Sanitized observations are recorded here without machine paths, network identifiers, raw packets or application logs.
