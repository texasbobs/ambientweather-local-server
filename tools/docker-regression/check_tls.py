"""Correlate one ALS delivery attempt with one connection to the test sink."""

import json
from pathlib import Path
import re
import sys
import time


def rejection_metrics(lines):
    # InfluxWriter.Send marks ordinary transport failures uncertain and retries.
    # SecureConnectionError instead drops the batch on the first attempt.
    expected = dict(attempt=1, failed=1, dropped=1, accepted=0, retry=0, uncertain=0)
    observed = {}
    for line in lines:
        match = re.fullmatch(r'als_influxdb_events_total\{event="(\w+)"\}\s+(\S+)', line.strip())
        if match and match[1] in expected:
            if match[1] in observed:
                return False
            observed[match[1]] = float(match[2])
    print(f"InfluxDB delivery counters {observed}")
    return observed == expected


def qualifies(case, delta, total_requests):
    if any(delta[key] != 1 for key in ("accepted", "attempts", "matched_sni", "finished")):
        return False
    if total_requests != 1 or delta["transport_errors"]:
        return False
    if delta["broken_pipe_before_request"]:
        return (case == "untrusted" and delta["broken_pipe_before_request"] == 1
                and delta["authenticated"] == 1
                and not any(delta[k] for k in ("http_started", "requests", "failures", "alerts",
                                               "eof_before_request", "http_errors")))
    if case == "trusted":
        return (delta["authenticated"] == delta["http_started"] == delta["requests"] == 1
                and not any(delta[k] for k in ("alerts", "failures", "http_errors", "eof_before_request")))
    if case != "untrusted" or delta["requests"] or delta["http_started"]:
        return False
    if delta["alerts"] == 1:
        return (delta["failures"] == 1 and not delta["authenticated"]) or (
            delta["authenticated"] == 1 and delta["http_errors"] == 1)
    # .NET can reject the chain after the server finishes authentication.
    # Also require the ALS counters and independent chain checks in run.sh.
    return (delta["authenticated"] == delta["eof_before_request"] == 1
            and not any(delta[k] for k in ("failures", "alerts", "http_errors")))


def main(case, baseline, snapshot, stage):
    before = json.loads(Path(baseline).read_text())
    deadline = time.monotonic() + 2
    while True:
        after = json.loads(Path(snapshot).read_text())
        delta = {key: after[key] - value for key, value in before.items()}
        if delta["finished"] or time.monotonic() >= deadline:
            break
        time.sleep(0.05)
    print(f"{case} {stage} baseline={before} delta={delta}")
    if case == "untrusted" and stage == "assert" and not rejection_metrics(sys.stdin):
        return 1
    return int(not qualifies(case, delta, after["requests"]))


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:]))
