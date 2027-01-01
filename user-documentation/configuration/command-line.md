---
layout: default
title: Command-line arguments
parent: Configuration
nav_order: 3
---

# Command-line arguments

Start the actual application executable with .NET configuration key/value arguments:

```sh
./als --Api:HostUrl=http://127.0.0.1:8091 --Integrations:RestApi:Enabled=true
```

Windows uses `.\als.exe` with the same arguments. A source build can use `dotnet run --project src/Api -- --Api:HostUrl=http://127.0.0.1:8091`. Nested keys use colons and arrays use numeric indexes, for example `--Weather:Stations:0:Id=example-station`. Use `--Key=Value` to avoid shell parsing ambiguity. Quote URLs/paths as needed. Arguments override file and prefixed environment values. Do not put secrets in command lines visible to process listings or shell history.

ALS does not implement install, start, status, stop, config, version or help management subcommands. Normal process/service tools start and stop it. The one specialized offline mode is `--commission-safety --PreviousGuardSeconds=N`; it creates a safety restart reservation and exits without listeners. Use only the [SafetyMonitor commissioning procedure]({% link integrations/safety-monitor.md %}), with a validated policy and known prior obligation. It does not automatically migrate state or clear holds.
