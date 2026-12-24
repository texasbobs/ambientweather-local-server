# Local weather HTTP capture

Run with Python 3.10 or later on Ubuntu. This utility has no ALS, .NET or third-party dependencies. It accepts GET and POST on `/api/ambientweather/metrics` with an optional trailing slash and returns an empty 200 after writing the sanitized record. It is a diagnostic collector, not an ALS protocol validator. It does not authenticate a station.

For a loopback-only smoke test, run from this directory in WSL.

~~~bash
umask 077
ulimit -c 0
run=$(mktemp -d "$HOME/als-capture.XXXXXXXX")
echo "$run"
python3 -u capture.py --output "$run" >> "$run/listener.log" 2>&1
~~~

The socket binds IPv4 0.0.0.0 on port 8080. Use `--port` for another available port. Only 127.0.0.1 is accepted by default. Add repeatable `--allow` arguments with specific private source addresses or subnets. With WSL NAT, a Windows proxy can replace the source address with the WSL gateway. Restrict the original source at the Windows firewall as well. Never publish a router port, enable public firewall access or use a public tunnel. Verify current addresses after restarts. Keep the foreground WSL session open.

From a second Ubuntu shell, mark every test request explicitly.

~~~bash
curl -i -H 'X-ALS-Synthetic: 1' 'http://127.0.0.1:8080/api/ambientweather/metrics?tempf=68.00&tempf=&humidity=53'
curl -i -H 'X-ALS-Synthetic: 1' --data 'tempf=68.25&soilhum1=32' 'http://127.0.0.1:8080/api/ambientweather/metrics'
~~~

Marked requests go to `synthetic.jsonl`. Other accepted requests go to `observations.jsonl`. An unmarked request alone does not establish WS-5000 provenance. Each stream has its own sequence, field counts and monotonic interval between completed requests in seconds. The first interval is null. UTC timestamps mark receipt of the complete request. The log shows cumulative counts and up to 200 most common field names per stream. Use a fresh directory per run. Existing capture files are never overwritten. Stop with Ctrl+C or send SIGTERM to the PID reported on startup. Monitor disk usage during long captures.

## Data handling

Query and form records retain sanitized wire spelling and ordered decoded name/value pairs. Headers are ordered pairs with most values masked. JSON preserves member order, duplicates and numeric spelling but normalizes whitespace. Unknown text, sensitive identifiers and opaque bodies use per-process keyed aliases. Equal decoded sensitive values share an alias within a run. The random key is never saved. No original request target or raw body is logged. The body limit is 64 KiB. Transfer-encoded requests are unsupported.

This is intended only for weather traffic. Conventional parameter names and numeric readings remain visible. A secret disguised as a measurement or a field name cannot reliably be identified. Keep capture files private, review before sharing, and never check raw station data into Git. No actual packet fixtures ship with this tool.
