---
layout: default
title: Security and credentials
parent: Administration
nav_order: 3
---

# Security and credentials

The shared HTTP listener has no built-in authentication, authorization, request throttling or default transport encryption. Reachable clients can submit weather and interact with enabled services. Keep it off the public Internet. Administrators choose firewall, routing, listener and optional proxy controls; ALS imposes no IP/subnet/VLAN policy or required network topology.

Public IDs, names, REST output, metric labels and screenshots must contain no secrets. A station binding selects a source but does not authenticate it. Query passkeys are not an access-control boundary. Keep private configuration and captures outside source control.

InfluxDB requires a private token file, read only at startup; use a bucket-write-only token and HTTPS with a trusted certificate. On Unix use owner-only permissions and avoid symlinks. On Windows restrict ACLs to the operating account and administrators. In containers the token must be readable by UID 1017. Protect parent directories and the configured destination. Rotate credentials and restart ALS; never print token contents for troubleshooting.

Cloud credentials are supported as private configuration/environment settings, not through an invented key-file option. Trace exporters and remote logs may contain host metadata. Review their retention and access controls independently.

ALS makes a best-effort release availability request after startup; failure does not stop local ingestion. The current checker still targets the original project's release feed, so do not rely on its update metric to identify releases for this fork. Use [this project's Releases](https://github.com/texasbobs/ambientweather-local-server/releases) manually. The checker endpoint has no public configuration switch in this version.

Report security issues through the repository's [security policy](https://github.com/texasbobs/ambientweather-local-server/security/policy). Do not include secrets or private deployments in a public issue.
