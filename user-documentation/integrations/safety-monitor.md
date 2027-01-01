---
layout: default
title: SafetyMonitor
parent: Integrations
nav_order: 5
---

# SafetyMonitor

**Experimental, disabled by default and not qualified for unattended safety automation.** ALS alone cannot guarantee equipment safety. No lightning protection is implemented; enabling the lightning rule invalidates the policy. Use independent protection and commission with automation isolated. Do not automate reopening based on this preview.

## Client communication boundary

Safety clients must treat loss of communication with ALS as unsafe. A previously reported safe state is invalid after communication loss. ALS reports safety while operational; external clients detect communication failure and initiate their configured safety procedures. Reconnection cannot clear a veto. Check the actual client's behavior before any unattended use.

## Configuration and prerequisites

Use an administrative station binding, a distinct stable device GUID, a reviewed complete [Safety configuration]({% link configuration/safety.md %}), reliable UTC and writable persistent local storage. Enable Integrations:Alpaca:SafetyMonitor:Enabled only after reviewing every rule, source, threshold, recovery time and dependency. The supplied bench example stays disabled and its thresholds are not operating recommendations. Cloud safety also requires separately enabled, compatible cloud collection. Device identity and discovery settings are in the general configuration reference.

## Offline reservation creation

Stop ALS and isolate equipment before commissioning. For a verified first installation with no previous obligations, use the same working directory, configuration and service identity as normal startup:

```sh
./Api --commission-safety --PreviousGuardSeconds=0
```

On Windows use `.\Api.exe` with the same arguments. This mode validates the policy, creates als-safety.bin in the configured empty state directory and exits without starting listeners. It cannot overwrite an existing file. Do not commission with the disabled example unchanged: a valid enabled SafetyMonitor policy is required.

For a reviewed policy replacement, preserve the prior state offline, use a new empty directory and increment Revision. PreviousGuardSeconds must cover the complete known prior obligation. Unknown history requires supervised review, not an invented zero. No automatic migration is provided. An incompatible or corrupt file must keep the device unsafe; do not delete it to clear a hold.

## Operation and verification

After startup, connect through Alpaca and read issafe. Initialization, absent/stale/untrusted required inputs, pending evaluations, storage faults and recovery holds all veto safety. Each restart preserves outstanding obligations and requires new observations; downtime earns no recovery credit. Valid clear observations must satisfy both rule-specific and global duration/count gates. Delivery and evaluator progress limits are fixed at five seconds; a slow worker cannot be made safe by increasing a configuration threshold.

The state file uses two checksummed durable slots. Keep the directory persistent across replacement and accessible to the same identity. In containers place it under mounted /app/data. Required outstanding persistence prevents safe responses. Storage errors need supervised repair and restart.

With REST enabled, status exposes reasons, enabledRules, excludedRules, lightningAvailable=false and available decision metadata. Under `/api/v1/safetymonitor/0/`, PUT connect/disconnect and legacy connected control the shared client connection; GET connected, connecting, issafe and devicestate return Alpaca envelopes. A disconnected read returns error 1031; connected vetoes return false. Configured device number may differ from 0.

## Troubleshooting and limits

Check policy validation, correct station/source, sensor ages, receipt silence, host clock, retained holds, permissions and storage integrity. Invalid policy can leave an addressable device unsafe; invalid registration identity or route collision can prevent registration entirely. Never treat an empty reason or disconnected result as safe. A positive response covers only explicitly enabled checks at capture time. Sensor placement, physical lightning behavior and external-client unattended commissioning remain your responsibility and are not qualified by this preview.
