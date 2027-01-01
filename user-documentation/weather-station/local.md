---
layout: default
title: Local ingestion
parent: Weather Station Setup
nav_order: 1
---

# Local ingestion

ALS accepts GET uploads on `/api/ambientweather/metrics` by default. Local ingestion runs even with REST, cloud and all other integrations disabled. Override Api:IngestionPath using the file, prefixed environment or `--Api:IngestionPath=/weather` and restart. The path must be a literal absolute path without query, fragment, empty/dot segments; avoid integration routes, `/metrics` and `/swagger`.

Use decimal-dot numeric query values. Source `dateutc` is UTC text from local consoles, not a receipt timestamp. Missing or invalid source timing is not replaced with the request time. Recognized duplicate parameters, including duplicated `request.` aliases, return 400. Unsupported fields do not become invented measurements. A 200 response has no body and acknowledges handling, not that every value is usable.

A source can omit a sensor without overwriting its last good value with zero. Invalid, conflicting, duplicate, older and untimed reports have separate diagnostic handling. Source-specific age checks affect diagnostics and safety; the lightweight REST snapshot deliberately retains latest available values without a REST age cutoff. See [measurement semantics]({% link reference/measurements.md %}).

A transport MAC or passkey is not listener authentication. Do not put secrets into public station IDs. ALS imposes no subnet, source-address or destination-address restrictions; administrators protect access to the shared listener.
