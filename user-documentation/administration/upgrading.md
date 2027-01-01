---
layout: default
title: Upgrading ALS
parent: Administration
nav_order: 4
---

# Upgrading ALS

1. Read the target version's changelog for required settings, public-contract and persistent-state compatibility changes.
2. Stop the existing process/container and confirm exit.
3. Download and verify the matching package/image, deploy the new version and preserve supported configuration and persistent application data.
4. Start ALS and verify version, observations, enabled outputs and safety veto/recovery behavior as applicable.

Do not run old and new ALS versions concurrently against the same data. Administrator service registration, release-directory organization, backups and rollback are outside ALS orchestration. No particular service manager, symlink scheme or virtualization platform is required.

ALS does not automatically migrate configuration or incompatible safety state. Preserve the prior file and all known obligations; use the reviewed offline commissioning procedure only when policy replacement is necessary. Never delete state, reduce PreviousGuardSeconds or reuse an unrelated installation identity to obtain a safe result. Restarts require new weather evidence and retained guard periods; downtime does not earn recovery credit.

The lightweight current-weather REST response uses stationId/source/observedUtc/measurements. Consumers expecting the older detailed current/fields response must update; per-sensor diagnostics remain at /health. Optional integrations default disabled for a new installation; preserve intentional existing enable settings.
