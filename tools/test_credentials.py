"""Run in a Linux network namespace with only loopback. Never print captured data."""
import gzip
import json
import os
import re
import socket
import subprocess
import sys
import tempfile
import threading
import time
import uuid
from http.client import HTTPConnection
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

from urllib.parse import quote, quote_plus
from credential_otlp import inspect as inspect_otlp

HOST = "127.0.0.1"
MARK = "SyntheticCredential" + uuid.uuid4().hex
def credential(kind):
    return kind + '/+"%' + uuid.uuid4().hex


APP, USER, PASSKEY, TOKEN = (credential(k) for k in ("app", "user", "station", "influx"))


def representations(value):
    variants = {value}
    for _ in range(3):
        variants |= {encoded for item in variants for encoded in (
            quote(item, safe=""), quote_plus(item), json.dumps(item)[1:-1],
            item.replace("/", r"\/"))}
    return {item.lower().encode() for item in variants}


NEEDLES = set.union(*(representations(v) for v in (APP, USER, PASSKEY, TOKEN, MARK)))
exports = []
writes = []
errors = []
failed_export = threading.Event()


def check(data, channel):
    lowered = data.lower()
    if any(marker in lowered for marker in NEEDLES):
        raise ValueError("Credential exposure in " + channel)


def weather_series(scrape):
    result = set()
    for line in scrape.decode().splitlines():
        sample = re.fullmatch(r'(ambientweather_api_\w+)\{(.*)\} [^ ]+', line)
        if sample:
            labels = dict(re.findall(r'(\w+)="([^"]*)"', sample[2]))
            if labels.get("source") == "local":
                result.add((sample[1], tuple(sorted(labels.items()))))
    return result


class Receiver(BaseHTTPRequestHandler):
    def do_POST(self):
        try:
            self.receive()
        except Exception as error:
            errors.append(type(error).__name__)
            self.close_connection = True

    def log_message(self, *args):
        pass

    def receive(self):
        if self.headers.get("Transfer-Encoding") == "chunked":
            body = bytearray()
            while True:
                size = int(self.rfile.readline(), 16)
                if not size:
                    break
                body.extend(self.rfile.read(size))
                self.rfile.readline()
        else:
            body = self.rfile.read(int(self.headers["Content-Length"]))
        encoding = self.headers.get("Content-Encoding", "identity").lower()
        if encoding not in ("identity", "gzip"):
            raise ValueError("unsupported content encoding")
        if encoding == "gzip":
            body = gzip.decompress(body)
        if self.path.startswith("/api/v2/write?"):
            assert self.headers.get_all("Authorization") == ["Token " + TOKEN]
            check(self.path.encode(), "Influx target")
            for name, value in self.headers.items():
                if name.lower() != "authorization":
                    check((name + value).encode(), "Influx headers")
            check(body, "Influx payload")
            code = 204 if not writes else 401
            self.send_response(code)
            self.end_headers()
            self.wfile.flush()
            writes.append(code)
            return
        check(self.path.encode() + bytes(self.headers) + body, "telemetry")
        names = set()
        if self.path == "/v1/traces":
            assert self.headers.get_content_type() == "application/x-protobuf"
            names = inspect_otlp(body, check)
        else:
            assert self.path == "/loki/api/v1/push"
        reject = names and self.server.reject_traces
        self.send_response(503 if reject else 200)
        self.send_header("Content-Type", "application/x-protobuf")
        self.end_headers()
        self.wfile.flush()
        exports.append((self.path, bytes(body), names))
        if reject:
            failed_export.set()



def run(work, collector, trace_port, mode, limit):
    with socket.socket() as probe:
        probe.bind((HOST, 0))
        port = probe.getsockname()[1]
    token = work / "token"
    token.write_text(TOKEN)
    token.chmod(0o600)
    config = {
        "Api": {"HostUrl": f"http://{HOST}:{port}"},
        "AmbientWeather": {"EnrichFromAmbientWeatherNetwork": True,
                           "ApplicationKey": APP, "UserApiKey": USER,
                           "PollingFrequencySeconds": 1},
        "Documentation": {"OpenApiEnabled": True},
        "Weather": {"MetricIdentityLimit": limit, "Stations": [{"Id": "fixture", "SingleSenderLocal": True}]},
        "Integrations": {"InfluxDB": {"Enabled": True, "AllowInsecureHttp": True,
                                     "Endpoint": f"http://{HOST}:{collector}", "TokenFile": str(token),
                                     "Org": "fixture", "Bucket": "fixture"},
                         "RestApi": {"Enabled": True}, "Alpaca": {"SafetyMonitor": {"Enabled": True, "UniqueId": str(uuid.uuid4())}}},
        "Observability": {
            "Metrics": {"Enabled": True},
            "Traces": {"Enabled": True, "AgentHost": HOST, "AgentPort": trace_port},
            "Serilog": {
                "Using": ["Serilog.Sinks.Console", "Serilog.Sinks.File", "Serilog.Sinks.Grafana.Loki"],
                "MinimumLevel": "Verbose",
                "WriteTo": [
                    {"Name": "Console"},
                    {"Name": "File", "Args": {"path": "events.json",
                     "formatter": "Serilog.Formatting.Json.JsonFormatter, Serilog"}},
                    {"Name": "GrafanaLoki", "Args": {"uri": f"http://{HOST}:{collector}"}}
                ]
            }
        }
    }
    config["Safety"] = {
        "StationId": "fixture", "Source": "Local",
        "State": {"Directory": str(work), "InstallationId": str(uuid.uuid4()), "Revision": 1},
        "Timing": {"SilenceSeconds": 150, "EvaluationGapSeconds": 5, "DeliverySeconds": 5,
                   "ClockToleranceSeconds": 2, "RecoverySeconds": 120, "ClearObservations": 3,
                   "StorageCheckSeconds": 10, "StorageTimeoutSeconds": 2},
        "RequiredSensors": {"WindSpeedMph": {"MaxAgeSeconds": 150}},
        "Rules": {"Wind": {"Enabled": True, "Trip": 9, "Clear": 6, "MinUnsafeSeconds": 300,
                           "RecoverySeconds": 120, "ClearObservations": 3},
                  **{key: {"Enabled": False} for key in
                     ("Gust", "Humidity", "DewSpread", "Rain", "Lightning")}}
    }
    # Pass only synthetic configuration and a minimal process environment.
    env = {k: os.environ[k] for k in ("HOME", "PATH", "DOTNET_ROOT") if k in os.environ}
    env["ASPNETCORE_ENVIRONMENT"] = "Development"
    env["AmbientWeather_AmbientWeather__UserApiKey"] = USER
    settings = work / "configuration.local.json"
    settings.write_text(json.dumps(config))
    command = ["dotnet", str(Path(sys.argv[1]).resolve())]

    commissioned = subprocess.run(command + ["--commission-safety", "--PreviousGuardSeconds=0"],
                                  cwd=work, env=env, capture_output=True, timeout=15)
    check(commissioned.stdout + commissioned.stderr, "commissioning")
    assert commissioned.returncode == 0

    def get(path, expected):
        client = HTTPConnection(HOST, port, timeout=10)
        try:
            client.request("GET", path, headers={
                "Authorization": "Bearer " + MARK, "Cookie": "id=" + MARK,
                "X-Api-Key": MARK, "User-Agent": MARK, "baggage": "bag=" + MARK,
                "traceparent": "00-" + "a"*32 + "-" + "b"*16 + "-01",
                "tracestate": "state=" + MARK})
            reply = client.getresponse()
            body = reply.read()
            check(bytes(reply.headers) + body, "HTTP response")
            assert reply.status == expected, (expected, reply.status)
            return body
        finally:
            client.close()

    with tempfile.TemporaryFile() as output:
        server = subprocess.Popen(command, cwd=work, env=env, stdout=output, stderr=output)
        try:
            for _ in range(300):
                if server.poll() is not None:
                    raise RuntimeError("API exited during startup")
                try:
                    get("/", 404)
                    break
                except ConnectionRefusedError:
                    time.sleep(0.1)
            else:
                raise TimeoutError("API startup")
            route = "/api/ambientweather/metrics?&PaSsKeY=" + quote(PASSKEY, safe="") + "&apiKey=" + MARK
            get(route + "&tempf=64&stationtype=SYNTHETIC", 200)
            get(route + "&mac=PUBLIC&tempf=65", 200)
            get(route + "&mac=" + quote(PASSKEY, safe="") + "&stationtype=" + quote(PASSKEY, safe="") + "&humidity=50", 200)
            get(route + "&tempf=" + MARK, 400)
            get("/api/ambientweather/metrics?passkey=" + MARK + "&token=" + MARK +
                "&" + MARK + "=ignored&humidity=45", 200)
            get("/" + MARK + "?token=" + MARK, 404)
            get("/swagger/v1/swagger.json?token=" + MARK, 200)
            for number in range(limit):
                get(route + f"&mac=PUBLIC{number}&tempf=65", 200)
            before = weather_series(get("/metrics", 200))
            identities = {(dict(labels)["macAddress"], dict(labels)["stationType"]) for _, labels in before}
            assert len(identities) == limit
            for number in range(limit, limit + 12):
                get(route + f"&mac=PUBLIC{number}&tempf=65", 200)
                get(route + f"&mac=INVALID{number}&tempf=" + MARK, 400)
            assert weather_series(get("/metrics", 200)) == before
            if mode == "reject":
                assert failed_export.wait(15), "no completed OTLP rejection"
            # Allow at least one batch export before exercising the application again.
            time.sleep(6)
            get(route + "&mac=PUBLIC&tempf=66", 200)
            get(route + "&dateutc=" + time.strftime("%Y-%m-%d+%H:%M:%S", time.gmtime()) + "&humidity=55", 200)
            for _ in range(100):
                if writes:
                    break
                time.sleep(0.1)
            assert writes == [204]
            time.sleep(1)
            get(route + "&dateutc=" + time.strftime("%Y-%m-%d+%H:%M:%S", time.gmtime()) + "&humidity=56&windspeedmph=50", 200)
            for _ in range(100):
                if len(writes) >= 2:
                    break
                time.sleep(0.1)
            assert writes == [204, 401]
            status = json.loads(get("/api/v1/status", 200))
            assert status["safetyEvaluation"] == "unsafe"
            get("/api/v1/weather/stations/fixture/current?source=local", 200)
            assert "wind_high" in json.dumps(status["safety"]), [r.get("code") for r in status["safety"]["reasons"]]
            get("/management/v1/configureddevices", 200)
            scrape = get("/metrics", 200)
            assert b'macAddress="none",stationType="SYNTHETIC",source="local"} 64' in scrape
            assert b'macAddress="PUBLIC",stationType="none",source="local"} 66' in scrape
            assert re.search(rb'als_influxdb_events_total\{event="accepted"\} 1(?:\.0)?$', scrape, re.M)
            assert re.search(rb'als_influxdb_events_total\{event="failed"\} 1(?:\.0)?$', scrape, re.M)
            series = [line for line in scrape.splitlines()
                      if line.startswith(b"ambientweather_api_temperature_f{") and b'type="outdoor"' in line]
            identities = set(re.findall(rb'macAddress="([^"]*)",stationType="([^"]*)",source="local"', scrape))
            assert len(identities) == limit
            assert any(b'macAddress="PUBLIC0"' in line for line in series)
            assert all(b"INVALID" not in line for line in series)
            assert b'http_host="rt.ambientweather.net"' in scrape
        finally:
            server.terminate()
            try:
                server.wait(timeout=15)
            except subprocess.TimeoutExpired:
                server.kill()
                server.wait()
                raise
            output.seek(0)
            console = output.read()
            check(console, "console")
        assert server.returncode == 0
        structured = (work / "events.json").read_bytes()
        check(structured, "structured logs")
        for log in (console, structured):
            assert b"AWN Background Collector error" in log
            assert b"HTTP request completed" in log
            assert b"ALS started" in log and b"ALS stopping" in log
    assert not errors, "receiver validation failed"
    assert any(b"AWN Background Collector error" in body for path, body, _ in exports if "loki" in path)
    names = set().union(*(n for _, _, n in exports))
    if mode == "refused":
        assert not names
    else:
        assert {b"ALS.Request", b"AmbientWeather.GetDevices"} <= names

    config["AmbientWeather"]["PollingFrequencySeconds"] = MARK
    settings.write_text(json.dumps(config))
    result = subprocess.run(command, cwd=work, env=env, capture_output=True, timeout=15)
    check(result.stdout + result.stderr, "startup diagnostics")
    assert result.returncode != 0 and b"ALS host failed" in result.stderr
    print("Credential checks passed: HTTP, metrics, console, JSON, Loki, OTLP, cloud failure and startup")


if __name__ == "__main__":
    if not __debug__ or {name for _, name in socket.if_nameindex()} != {"lo"}:
        raise RuntimeError("Use an isolated loopback-only namespace and enable assertions")
    with tempfile.TemporaryDirectory() as work, ThreadingHTTPServer((HOST, 0), Receiver) as receiver:
        threading.Thread(target=receiver.serve_forever, daemon=True).start()
        try:
            for mode, limit in (("healthy", 4), ("reject", 6), ("refused", 4)):
                case = Path(work) / mode
                case.mkdir()
                receiver.reject_traces = mode == "reject"
                failed_export.clear()
                exports.clear()
                writes.clear()
                # A bound, non-listening TCP socket reserves a refused collector port.
                with socket.socket() as refused:
                    refused.bind((HOST, 0))
                    run(case, receiver.server_port,
                        refused.getsockname()[1] if mode == "refused" else receiver.server_port, mode, limit)
        finally:
            receiver.shutdown()
