"""Run with Python 3 and a built als.dll path. Uses committed fixtures only."""
import json
import math
import os
import re
import socket
import subprocess
import sys
import tempfile
import time
from http.client import HTTPConnection
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

FIXTURES = Path(__file__).resolve().parents[1] / "project-docs/fixtures/runtime"
ROUTE = "/api/ambientweather/metrics"


def replay(request):
    records = (FIXTURES / "hardware/ws5000/observations.jsonl").read_text().splitlines()
    assert len(records) == 16
    fields = {
        "tempf": ("temperature_f", "outdoor"),
        "tempinf": ("temperature_f", "indoor"),
        "temp2f": ("temperature_f", "temp2"),
        "humidity": ("humidity_percent", "outdoor"),
        "windspeedmph": ("windspeed_mph", "wind"),
        "winddir": ("winddirection_deg", "wind"),
        "uv": ("uv_index", "uv"),
        "solarradiation": ("solarradiation_wm2", "solarradiation"),
        "baromrelin": ("baromrelin", "baromrelin"),
    }
    for period in ("daily", "weekly", "monthly", "yearly", "event", "hourly"):
        fields[period + "rainin"] = ("rain_in", period)

    for line in records:
        row = json.loads(line)
        query = parse_qs(urlsplit(row["target"]).query)
        assert request(row["method"], row["target"], row["body"], dict(row["headers"])) == (200, b""), row["sequence"]
        status, data = request("GET", "/metrics")
        assert status == 200
        samples = re.findall(r'^ambientweather_api_(\w+)\{type="([^"]+)",.*source="local"\} (\S+)', data.decode(), re.M)
        values = {(name, label): float(value) for name, label, value in samples}
        for field, key in fields.items():
            if field in query:
                assert math.isclose(values[key], float(query[field][0]), rel_tol=1e-6), (row["sequence"], field)
    print("16 hardware requests and weather scrapes passed")

    for value, expected in [("27", 200), ("5.5", 200), ("0", 200), (None, 200),
                            ("invalid", 400), ("NaN", 400), ("Infinity", 400)]:
        target = ROUTE + "?mac=SYNTH-TEST&tempf=65"
        if value is not None:
            target += "&lightning_distance=" + value
        status, body = request("GET", target)
        assert status == expected, value
        if expected == 400:
            assert "Lightning_Distance" in json.loads(body)["errors"]
    print("7 synthetic distance cases passed")

    cases = json.loads((FIXTURES / "synthetic/requests-responses.json").read_text())["groups"]["online"]
    for case in cases:
        expected = 200 if case["case"] in ("fraction", "distance", "soil1") else case["status"]
        if case["case"] == "duplicate":
            expected = 400
        if case["case"] == "preflight":
            expected = 405
        status, _ = request(case["method"], case["path"], case["requestBody"], case["requestHeaders"])
        assert status == expected, (case["case"], status, expected)
    print(len(cases), "synthetic online statuses passed")
    check_soil(request)


def check_soil(request):
    # A distinct station per case prevents old gauge values from masking missing samples.
    cases = [{i: i * 7} for i in range(1, 11)]
    cases.extend([{}, {1: 21, 4: 48}, {i: 0 for i in range(1, 11)}])
    for index, readings in enumerate(cases):
        station = f"SYNTH-SOIL-{index}"
        path = ROUTE + f"?mac={station}&stationtype=SYNTHETIC"
        path += "".join(f"&soilhum{i}={value}" for i, value in readings.items())
        assert request("GET", path) == (200, b""), index
        status, data = request("GET", "/metrics")
        assert status == 200
        lines = data.decode().splitlines()
        assert "# TYPE ambientweather_api_soilhum gauge" in lines
        assert "# HELP ambientweather_api_soilhum Gauge of Soil Moisture in %" in lines
        actual = {line for line in lines if line.startswith("ambientweather_api_soilhum{")
                  and f'macAddress="{station}"' in line}
        expected = {
            f'ambientweather_api_soilhum{{type="soilhum{i}",macAddress="{station}",'
            f'stationType="SYNTHETIC",source="local"}} {value}'
            for i, value in readings.items()
        }
        assert actual == expected, (index, actual, expected)
    print(len(cases), "soil moisture requests and scrapes passed")


def main():
    if not __debug__:
        raise RuntimeError("Run without -O so assertions are enabled")
    host = "127.0.0.1"
    with socket.socket() as probe:
        probe.bind((host, 0))
        port = probe.getsockname()[1]

    def request(method, path, body=None, headers=None):
        client = HTTPConnection(host, port, timeout=10)
        try:
            client.request(method, path, body, headers or {})
            response = client.getresponse()
            return response.status, response.read()
        finally:
            client.close()

    command = ["dotnet", str(Path(sys.argv[1]).resolve()), "--Api:HostUrl", f"http://{host}:{port}",
               "--Observability:Metrics:Enabled", "true",
               "--AmbientWeatherSettings:EnrichFromAmbientWeatherNetwork", "false"]
    env = {k: v for k, v in os.environ.items() if not k.lower().startswith("ambientweather_")}
    with tempfile.TemporaryDirectory() as work:
        server = subprocess.Popen(command, cwd=work, env=env, stdout=subprocess.DEVNULL)
        try:
            for _ in range(300):
                if server.poll() is not None:
                    raise RuntimeError("API exited during startup")
                try:
                    request("GET", "/")
                    break
                except ConnectionRefusedError:
                    time.sleep(0.1)
            else:
                raise TimeoutError("API startup")
            replay(request)
        finally:
            server.terminate()
            try:
                server.wait(timeout=10)
            except subprocess.TimeoutExpired:
                server.kill()
                server.wait()


if __name__ == "__main__":
    main()
