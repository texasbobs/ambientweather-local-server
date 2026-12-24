"""Run in a Linux network namespace with only loopback. Never print captured data."""
import gzip
import json
import os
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

HOST = "127.0.0.1"
MARK = "SyntheticCredential" + uuid.uuid4().hex
exports = []


def check(data, channel):
    if MARK.lower().encode() in data.lower():
        raise RuntimeError("Credential exposure in " + channel)


class Receiver(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_POST(self):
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
        if self.headers.get("Content-Encoding") == "gzip":
            body = gzip.decompress(body)
        exports.append((self.path, bytes(self.headers), bytes(body)))
        self.send_response(200)
        self.send_header("Content-Type", "application/x-protobuf")
        self.end_headers()


def run(work, collector):
    with socket.socket() as probe:
        probe.bind((HOST, 0))
        port = probe.getsockname()[1]
    config = {
        "Api": {"HostUrl": f"http://{HOST}:{port}"},
        "AmbientWeather": {"EnrichFromAmbientWeatherNetwork": True,
                           "ApplicationKey": MARK + "App", "UserApiKey": MARK + "User",
                           "PollingFrequencySeconds": 1},
        "Observability": {
            "Metrics": {"Enabled": True},
            "Traces": {"Enabled": True, "AgentHost": HOST, "AgentPort": collector},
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
    # Pass only synthetic configuration and a minimal process environment.
    env = {k: os.environ[k] for k in ("HOME", "PATH", "DOTNET_ROOT") if k in os.environ}
    env["ASPNETCORE_ENVIRONMENT"] = "Development"
    env["AmbientWeather_AmbientWeather__UserApiKey"] = MARK + "User"
    settings = work / "configuration.local.json"
    settings.write_text(json.dumps(config))
    command = ["dotnet", str(Path(sys.argv[1]).resolve())]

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
            route = "/api/ambientweather/metrics?&PaSsKeY=" + MARK + "&apiKey=" + MARK
            get(route + "&tempf=64&stationtype=SYNTHETIC", 200)
            get(route + "&mac=PUBLIC&tempf=65", 200)
            get(route + "&mac=" + MARK + "&stationtype=" + MARK + "&humidity=50", 200)
            get(route + "&tempf=" + MARK, 400)
            get("/api/ambientweather/metrics?passkey=" + MARK + "&token=" + MARK +
                "&" + MARK + "=ignored&humidity=45", 200)
            get("/" + MARK + "?token=" + MARK, 404)
            get("/swagger/v1/swagger.json?token=" + MARK, 200)
            time.sleep(6)
            scrape = get("/metrics", 200)
            assert b'macAddress="none",stationType="SYNTHETIC",source="local"} 64' in scrape
            assert b'macAddress="PUBLIC",stationType="none",source="local"} 65' in scrape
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
    for path, headers, body in exports:
        check(path.encode() + headers + body, "OTLP" if path == "/v1/traces" else "Loki")
    assert any(b"AWN Background Collector error" in b for p, _, b in exports if "loki" in p)
    otlp = b"".join(b for p, _, b in exports if p == "/v1/traces")
    assert b"ALS.Request" in otlp and b"AmbientWeather.GetDevices" in otlp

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
            run(Path(work), receiver.server_port)
        finally:
            receiver.shutdown()
