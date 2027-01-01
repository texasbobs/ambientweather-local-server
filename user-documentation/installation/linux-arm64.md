---
layout: default
title: Linux ARM64 and Raspberry Pi
parent: Installation
nav_order: 3
---

# Linux ARM64 and Raspberry Pi

## Prerequisites

Use a supported 64-bit glibc Linux linux-arm64 host and a user account that can read configuration and write application data. Download `als-linux-arm64-1.0.0-preview.1.tar.gz`, its `.sha256` sidecar and the [minimal configuration]({% link examples/minimal-local.json %}) to a private working directory. Obtain release files from [GitHub Releases](https://github.com/texasbobs/ambientweather-local-server/releases) once published. Do not install the SDK for this procedure.

Raspberry Pi 4 and 5 require a supported 64-bit OS. A 32-bit OS cannot run the ARM64 package. Physical Pi compatibility and performance remain unverified; native ARM64 support is not a hardware certification.

## Extract and configure

The checksum command must print OK. Stop on mismatch or missing sidecar. The configuration example is downloaded separately; it is not assumed to be included in the application package. Replace the example path where necessary.

```sh
sha256sum -c als-linux-arm64-1.0.0-preview.1.tar.gz.sha256
mkdir -p als
tar -xzf als-linux-arm64-1.0.0-preview.1.tar.gz -C als
cd als
cp ../minimal-local.json configuration.local.json
chmod u+x Api
```

The application reads `configuration.local.json` from its process working directory. Edit it before starting, select listener address/port and configure station identity. Keep secret values and files private. Persistent data defaults relative to the working directory; an enabled SafetyMonitor requires its explicitly configured persistent state directory.

## Configure your weather station

Follow [console configuration]({% link installation/setup-ambientweather-console.md %}). Set the receiver's reachable address and configured port. Configure only one anonymous sender for the minimal example.

## Start, verify and stop

```sh
./Api
```

Keep this foreground terminal open. Visit `http://127.0.0.1:8080/api/v1/status` and follow [first-observation verification]({% link getting-started.md %}). Expected status has `apiVersion: "v1"`; weather is unavailable until a source reports. Logging output depends on your configured sinks. Press Ctrl+C for graceful shutdown and wait for process exit. Do not treat a missing log line alone as a startup failure.

For an upgrade, stop ALS, deploy the new package, preserve supported configuration and persistent data, then start it. Read [upgrade guidance]({% link administration/upgrading.md %}) and release notes. Administrator service registration and backups are optional deployment choices.

If startup fails, check architecture, executable/file permissions, OS libraries, current directory, occupied ports and malformed configuration. A refused HTTP connection usually means ALS is not listening at that address. A 404 on `/api/v1/status` can mean REST is disabled.
