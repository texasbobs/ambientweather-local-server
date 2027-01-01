# ALS Phase 0 completion review

**December 24, 2026 · Original ALS 1.2.0 · 49a4b48d7b3c8dd3ad03351ae761a6c1c5efc4a1**

The Phase 0 evidence checklist is complete. **Original ALS is incompatible with this WS-5000 packet shape.** Passing the existing suite does not qualify hardware support. No fixes, migration, dependency upgrades or Git publication are included.

| Evidence | Outcome |
|---|---|
| [Initial audit](INITIAL_AUDIT.md) | Architecture, integration risks and GPL obligations recorded |
| [Build, tests and dependencies](BASELINE_REPORT.md) | Windows and Linux .NET 6 builds reproduced. Windows test loading blocked by Application Control. Linux rerun discovered and passed 16/16, no failures or skips. Original advisory check identified five advisories affecting six solution package versions |
| [Synthetic runtime baseline](RUNTIME_BASELINE.md) | Configuration precedence, endpoint behavior, Prometheus labels, malformed values, credential-free operation and offline cold start recorded |
| [Hardware capture and replay](WS5000_CAPTURE.md) | 1,160 observations, 18 h 48 min 48.764 s of receipt time. All replays rejected lightning_distance=27. Diagnostic omissions restored success. Rain fields were absent together for 58 packets |
| [Capture tooling](https://github.com/philosowaffle/ambientweather-local-server/blob/main/tools/packet-capture/README.md) | Separate standard-library collector. Only 16 hardware-derived requests selected. Synthetic traffic remains separate |

## Outstanding limitations

- One operator-identified console and one observation window. The masked model string and exact firmware were not recovered. A single longer gap cannot prove packet loss. The initial receiver clock discrepancy has no confirmed cause.
- No new strike, battery transition, nonzero daily rain or lightning rollover was observed. Verify local distance units, battery polarity, event timestamp semantics, detector health and rain continuity against additional hardware observations.
- Confirm the native customized path and delimiter before changing defaults. Preserve legacy clients and explicit settings. Retain disabled-by-default Prometheus.
- The NUnit suite covers configuration. Add hardware regression coverage in a separately authorized implementation phase. Windows test restrictions, ARM64, authenticated cloud behavior, endurance, deferred security fixes and broader package/image audits remain open.
- No full capture, original identifiers, host credentials, machine policy ID, build outputs, package cache, TRX files or raw logs belong in the proposed change. Review the exact timestamps and retained weather values for publication suitability before public distribution. Sensitive query names remain as schema with inert values. Capture files outside the repository remain private.

## Proposed commit set for maintainer review

All 14 paths below are currently untracked. Naming them does not stage or commit them.

- `AGENTS.md`
- `project-docs/ROADMAP.md`
- `CHANGELOG.md`
- `project-docs/INITIAL_AUDIT.md`
- `project-docs/BASELINE_REPORT.md`
- `project-docs/RUNTIME_BASELINE.md`
- `project-docs/WS5000_CAPTURE.md`
- `project-docs/PHASE0_COMPLETION.md`
- `project-docs/fixtures/runtime/hardware/ws5000/observations.jsonl`
- `project-docs/fixtures/runtime/synthetic/requests-responses.json`
- `project-docs/fixtures/runtime/synthetic/online-final.prom`
- `project-docs/fixtures/runtime/synthetic/offline-complete.prom`
- `tools/packet-capture/capture.py`
- `tools/packet-capture/README.md`
