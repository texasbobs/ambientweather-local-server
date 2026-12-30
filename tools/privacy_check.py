"""Offline check for common deployment data. Diagnostics never include matched text."""
import argparse
import hashlib
import ipaddress
import json
from pathlib import Path
import re
import subprocess
from urllib.parse import parse_qsl, urlsplit

# Existing assets only. A content change requires private manual review.
BINARY_BASELINE = {
    "src/WebUI/wwwroot/css/open-iconic/font/fonts/open-iconic.eot":
        "38ade9a063e0cca2363733603f4ed731b25adc3cfa512a1487f7214a44af4297",
    "src/WebUI/wwwroot/css/open-iconic/font/fonts/open-iconic.otf":
        "b0352db99004cd6672bff535c65ffd0f77a1c94ebd244f85bc072ee4743efdad",
    "src/WebUI/wwwroot/css/open-iconic/font/fonts/open-iconic.ttf":
        "a7e44ff02577bd12b561b224373ab7acfa358f21133e7474ed42dbf875582fcc",
    "src/WebUI/wwwroot/css/open-iconic/font/fonts/open-iconic.woff":
        "7193ea5654497d2356d0a690e3e50f39767fbff4335e57a3443c1435d648a1f2",
    "src/WebUI/wwwroot/favicon.ico":
        "26dc5ff4bfb9213291735808465e156d4a4691135f3815e3613761243e1f69c3",
}
DOC = tuple(map(ipaddress.ip_network, ("192.0.2.0/24", "198.51.100.0/24",
                                      "203.0.113.0/24", "2001:db8::/32")))
IP = re.compile(r"(?<![\w.])(?:\d{1,3}\.){3}\d{1,3}(?!\w|\.\d)|(?<![\w:])[a-fA-F0-9:]*::[a-fA-F0-9:]*(?!\w)|(?:[a-fA-F0-9]{1,4}:){7}[a-fA-F0-9]{1,4}")
RULES = {
    "private key": r"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----|ssh-(?:rsa|ed25519) [a-z0-9+/]{24}",
    "personal path": r"(?:^|[\s\"'(`=]|[a-z]:)[/\\]+(?:home|Users|mnt[/\\][a-z][/\\]users)[/\\]+[\w.-]+",
    "email": r"[\w.+-]+@(?!(?:example\.(?:org|net|com)|[\w.-]+\.invalid)\b)[\w.-]+\.[a-z]{2,}",
    "local name": r"\b[\w-]+\.(?:lan|home\.arpa|internal|localdomain|(?-i:local))(?![.\w])\b|\bssh\s+[\w.-]+@",
    "location": r"""\b(?:lat(?:itude)?|lon(?:gitude)?|lng)["']?\s*[:=]\s*["']?-?\d+\.\d+|\b\d{1,5} +[a-z]+ +(?:street|avenue|road|boulevard)\b""",
    "credential": r"""\b(?:passkey|password|(?:user)?api[_-]?key|applicationkey|token|client_secret|access_token)["']?\s*[:=]\s*["']?(?!fixture-only\b|synthetic\b|redacted\b|example-)[a-z0-9_+/.=-]{12,}|\b(?:gh[pousr]_|github_pat_|AKIA)[a-z0-9_]{16,}|\b(?:Bearer|Basic|Token) +[a-z0-9+/=_-]{24,}|https?://[^/\s]+:[^/@\s]+@""",
    "literal credential": r"""(?i)["'](?:password|(?:user)?apikey|applicationkey|passkey|token|client_secret)["']\s*:\s*["'](?!example-|synthetic|redacted|<|\$)[^"']+["']""",
    "serial": r"""\b(?:serial(?:number)?|hardwareid)["']?\s*[:=]\s*["']?[\w-]{5,}""",
}
RULES = {k: re.compile(v, re.I) for k, v in RULES.items()}
MAC = re.compile(r"(?i)(?:[a-f\d]{2}[:-]){5}[a-f\d]{2}")
FIELDS = set("""tempf humidity windspeedmph windspdmph_avg10m windgustmph maxdailygust winddir
winddir_avg10m uv solarradiation hourlyrainin eventrainin dailyrainin weeklyrainin
monthlyrainin yearlyrainin battout battrain tempinf humidityin baromrelin baromabsin
battin temp2f batt2 lightning_day lightning_time lightning_distance batt_lightning""".split())


def hardware(line):
    try:
        obj = json.loads(line)
        url = urlsplit(obj["target"])
        pairs = parse_qsl(url.query[1:], keep_blank_values=True, strict_parsing=True)
        return (set(obj) == {"sequence", "receivedUtc", "interval_seconds", "method", "target", "body", "headers"}
                and obj["headers"] == [["Host", "fixture.invalid"], ["Connection", "close"], ["User-Agent", "REDACTED-CLIENT"]]
                and obj["body"] == "" and obj["method"] == "GET"
                and obj["target"].startswith("/api/ambientweather/metrics?&") and not url.fragment
                and type(obj["sequence"]) is int and type(obj["interval_seconds"]) in (int, float)
                and re.fullmatch(r"2002-\d\d-\d\dT[\d:.]+Z", obj["receivedUtc"])
                and pairs[:2] == [("PASSKEY", "FIXTURE-ONLY"), ("stationtype", "MODEL-REDACTED")]
                and pairs[2][0] == "dateutc" and re.fullmatch(r"2002-\d\d-\d\d \d\d:\d\d:\d\d", pairs[2][1])
                and all(k in FIELDS and re.fullmatch(r"-?\d+(?:\.\d+)?", v) for k, v in pairs[3:]))
    except (IndexError, ValueError, KeyError, TypeError):
        return False


def scan(path, data):
    if any(RULES[k].search(path) for k in ("email", "credential", "personal path")) or MAC.search(path) or IP.search(path):
        yield 0, "filename"
    if re.search(r"(?i)(?:^|/)(?:\.env|id_rsa|id_ed25519|influxdb-token|configuration\.local\.json|api\.configuration\.json)$|\.(?:pcapng?|pem|pfx|key)$", path):
        yield 0, "private file"
    if data.startswith((b"\xff\xfe", b"\xfe\xff")):
        data = data.decode("utf-16").encode()
    if b"\0" in data:
        if hashlib.sha256(data).hexdigest() != BINARY_BASELINE.get(path):
            yield 0, "binary review"
        return
    for n, line in enumerate(data.decode("utf8", "replace").splitlines(), 1):
        for label, rule in RULES.items():
            match = rule.search(line)
            if not match:
                continue
            if label == "local name" and match[0] == "App.Internal":
                continue
            if label == "credential" and path.endswith(".cs"):
                # Variable references and short negative test strings.
                if re.search(r"=\s+(?:Encoding\.|settings\.AmbientWeatherSettings\.|_?options\.|configuration\.|applicationKey\b)", match[0], re.I):
                    continue
                if path.startswith("src/UnitTests/") and (
                        re.search("synthetic|sentinel", match[0], re.I)
                        or (path.endswith("/IngestionEndpointTests.cs") and "&request.PASSKEY=" in line
                            and len(match[0].split("=")[-1]) == 21)):
                    continue
            yield n, label
        for m in IP.finditer(line):
            try:
                ip = ipaddress.ip_address(m[0])
            except ValueError:
                continue
            if ip.is_loopback or ip.is_unspecified or any(ip in net for net in DOC):
                continue
            if path in ("tools/packet-capture/capture.py", "tools/privacy_check.py") and m[0] + line[m.end():].split('"')[0] in (
                    "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16"):
                continue
            prefix = line[:m.start()]
            if path.endswith(".css") and line[m.start():].startswith("::" + "deep "):
                continue
            if path == "docs/Gemfile.lock" and prefix.endswith(" ("):
                continue
            if path == "docs/BASELINE_REPORT.md" and re.search(r"(?:Version=|System.Runtime |NUnit Adapter )$", prefix):
                continue
            if path == "docs/UPSTREAM_ISSUE_REVIEW.md" and "[Bump " in line:
                continue
            if path.endswith(".prom") and prefix.endswith('version="'):
                continue
            yield n, "address"
        for mac in MAC.findall(line.lower()):
            compact = re.sub("[:-]", "", mac)
            if not (compact.startswith("00005e0053") or compact in "0123456789abcdef"):
                yield n, "hardware identity"
        if path.endswith("observations.jsonl") and not hardware(line):
            yield n, "hardware record"
        if path.startswith("grafana/") and re.search(r'"uid"\s*:\s*"(?!\$|grafana"|-- Grafana --")', line):
            yield n, "dashboard identity"
        if path.endswith((".md", ".json")):
            if re.search(r'(?i)"(?:org|bucket|stationid|devicename)"\s*:\s*"(?!example|synthetic|garden"|roof-bench"|\$|<)[^"]+"', line):
                yield n, "installation setting"
            for uid in re.findall(r"(?i)\b[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}\b", line):
                if len(set(uid)) > 6:
                    yield n, "device identity"


def git(*args):
    return subprocess.check_output(["git", *args], stderr=subprocess.DEVNULL)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--staged", action="store_true", help="check the complete Git index")
    staged = parser.parse_args().staged
    args = ["--stage"] if staged else ["-co", "--exclude-standard"]
    files = git("ls-files", "-z", *args).split(b"\0")[:-1]
    count = 0
    for i, item in enumerate(files, 1):
        if staged:
            meta, name = item.split(b"\t", 1)
            data = git("cat-file", "blob", meta.split()[1].decode())
        else:
            name = item
            p = Path(name.decode())
            if p.is_symlink():
                raise ValueError()
            if not p.exists():
                continue
            data = p.read_bytes()
        for n, kind in scan(name.decode(), data):
            print(f"File #{i}, line {n}, {kind}")
            count += 1
    print(f"{len(files)} entries checked, {count} findings")
    return int(count != 0)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.SubprocessError):
        raise SystemExit("Privacy check incomplete. Review repository and file access privately.")
