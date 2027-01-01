#!/usr/bin/env python3
"""Build, package, and execute the native self-contained ALS distribution."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import platform
import re
import shutil
import signal
import socket
import struct
import subprocess
import sys
import tarfile
import tempfile
import time
from urllib.error import URLError
from urllib.parse import urlencode
from urllib.request import urlopen
import zipfile
import xml.etree.ElementTree as ET


RIDS = {
    "win-x64": ("Windows", {"amd64", "x86_64"}, "als.exe", "0x8664"),
    "linux-x64": ("Linux", {"amd64", "x86_64"}, "als", "62"),
    "linux-arm64": ("Linux", {"arm64", "aarch64"}, "als", "183"),
}
APP_VERSION_RE = re.compile(
    r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)"
    r"(?:-(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*)"
    r"(?:\.(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*))*)?\Z")


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def normalized_machine(value: str) -> str:
    return value.strip().lower()


def verify_runner(rid: str, system: str, machine: str) -> None:
    expected_system, expected_machines, _, _ = RIDS[rid]
    if system != expected_system or normalized_machine(machine) not in expected_machines:
        raise RuntimeError(
            f"runner mismatch for {rid}: observed {system}/{machine}; "
            f"expected {expected_system}/{sorted(expected_machines)}"
        )


def verify_binary_header(data: bytes, rid: str) -> None:
    if rid == "win-x64":
        if len(data) < 0x40 or data[:2] != b"MZ":
            raise RuntimeError("Windows apphost is not a PE executable")
        pe_offset = struct.unpack_from("<I", data, 0x3C)[0]
        if data[pe_offset:pe_offset + 4] != b"PE\0\0" or struct.unpack_from("<H", data, pe_offset + 4)[0] != 0x8664:
            raise RuntimeError("Windows apphost is not PE32+ x86-64")
        return

    if len(data) < 20 or data[:4] != b"\x7fELF" or data[4] != 2 or data[5] != 1:
        raise RuntimeError("Linux apphost is not a little-endian ELF64 executable")
    observed_machine = struct.unpack_from("<H", data, 18)[0]
    if observed_machine != int(RIDS[rid][3]):
        raise RuntimeError(f"Linux apphost e_machine mismatch: {observed_machine}")


def safe_member_name(name: str) -> str:
    path = PurePosixPath(name.replace("\\", "/"))
    if path.is_absolute() or not path.parts or any(part in ("", ".", "..") for part in path.parts):
        raise RuntimeError(f"unsafe package member path: {name!r}")
    return str(path)


def app_version(repo: Path) -> str:
    root = ET.parse(repo / "src/Directory.Build.props").getroot()
    properties = root.find("PropertyGroup")
    if properties is None:
        raise RuntimeError("Directory.Build.props has no PropertyGroup")
    if os.environ.get("ALS_VERSION"):
        return os.environ["ALS_VERSION"]
    for child in properties:
        if child.tag == "Version" and child.attrib.get("Condition") == "'$(Version)' == ''":
            return child.text.strip()
    raise RuntimeError("could not determine the expected application version")


def run_checked(command: list[str], repo: Path, timeout: int = 300) -> None:
    print("+ " + subprocess.list2cmdline(command), flush=True)
    subprocess.run(command, cwd=repo, check=True, timeout=timeout)


def archive_publish(publish: Path, archive_path: Path, rid: str) -> None:
    if rid == "win-x64":
        with zipfile.ZipFile(archive_path, "w", compression=zipfile.ZIP_DEFLATED) as archive:
            for file in sorted(publish.rglob("*")):
                if file.is_file():
                    archive.write(file, file.relative_to(publish).as_posix())
    else:
        with tarfile.open(archive_path, "w:gz") as archive:
            for file in sorted(publish.rglob("*")):
                if file.is_file():
                    archive.add(file, arcname=file.relative_to(publish).as_posix(), recursive=False)


def extract_verified(archive_path: Path, destination: Path, rid: str) -> list[str]:
    names: list[str] = []
    if rid == "win-x64":
        with zipfile.ZipFile(archive_path) as archive:
            for info in archive.infolist():
                name = safe_member_name(info.filename)
                if info.is_dir():
                    continue
                names.append(name)
                target = destination.joinpath(*PurePosixPath(name).parts)
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(archive.read(info))
    else:
        with tarfile.open(archive_path, "r:gz") as archive:
            for member in archive.getmembers():
                name = safe_member_name(member.name)
                if member.isdir():
                    destination.joinpath(*PurePosixPath(name).parts).mkdir(parents=True, exist_ok=True)
                    continue
                if not member.isfile():
                    raise RuntimeError(f"unexpected non-file package member: {name}")
                stream = archive.extractfile(member)
                if stream is None:
                    raise RuntimeError(f"could not read package member: {name}")
                names.append(name)
                target = destination.joinpath(*PurePosixPath(name).parts)
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(stream.read())
                target.chmod(member.mode & 0o777)
    return names


def check_package(extracted: Path, names: list[str], rid: str, version: str) -> Path:
    apphost = RIDS[rid][2]
    required = {apphost, "als.dll", "als.deps.json", "als.runtimeconfig.json"}
    required |= {"coreclr.dll", "hostfxr.dll", "hostpolicy.dll"} if rid == "win-x64" else {
        "libcoreclr.so", "libhostfxr.so", "libhostpolicy.so"
    }
    missing = sorted(required.difference(names))
    if missing:
        raise RuntimeError(f"package missing required application/runtime files: {missing}")
    runtime_config = json.loads((extracted / "als.runtimeconfig.json").read_text(encoding="utf-8"))
    if runtime_config.get("runtimeOptions", {}).get("framework") or runtime_config.get("runtimeOptions", {}).get("frameworks"):
        raise RuntimeError("self-contained runtimeconfig unexpectedly requires a shared framework")
    apphost_path = extracted / apphost
    verify_binary_header(apphost_path.read_bytes(), rid)
    assembly = (extracted / "als.dll").read_bytes()
    if version.encode("ascii") not in assembly:
        raise RuntimeError("application assembly does not contain the expected informational version")
    return apphost_path


def retain_package(package: Path, publish: Path, output_directory: Path, rid: str,
                   version: str, revision: str) -> tuple[Path, Path, Path]:
    """Retain the verified distribution archive and a complete content manifest."""
    output_directory.mkdir(parents=True, exist_ok=True)
    archive_name = f"als-{rid}-{version}{''.join(package.suffixes)}"
    retained = output_directory / archive_name
    checksum_path = output_directory / f"{archive_name}.sha256"
    manifest_path = output_directory / f"{archive_name}.manifest.json"
    if any(path.exists() for path in (retained, checksum_path, manifest_path)):
        raise RuntimeError("release output already contains this distribution artifact")

    entries = []
    for path in sorted(publish.rglob("*")):
        if path.is_file():
            entries.append({
                "path": path.relative_to(publish).as_posix(),
                "size": path.stat().st_size,
                "sha256": sha256_file(path),
            })
    if not entries:
        raise RuntimeError("self-contained publish directory is empty")

    shutil.copyfile(package, retained)
    digest = sha256_file(retained)
    checksum_path.write_text(f"{digest}  {archive_name}\n", encoding="ascii")
    manifest_path.write_text(json.dumps({
        "schemaVersion": 1,
        "releaseVersion": version,
        "sourceRevision": revision,
        "rid": rid,
        "archive": archive_name,
        "archiveSha256": digest,
        "fileCount": len(entries),
        "files": entries,
    }, indent=2) + "\n", encoding="utf-8")
    return retained, checksum_path, manifest_path


def reserve_port() -> int:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(("127.0.0.1", 0))
        return listener.getsockname()[1]


def request_json(url: str, timeout: float = 2.0) -> dict:
    with urlopen(url, timeout=timeout) as response:
        return json.loads(response.read())


def request_text(url: str, timeout: float = 2.0) -> str:
    with urlopen(url, timeout=timeout) as response:
        return response.read().decode("utf-8")


def wait_for_ready(base: str, process: subprocess.Popen, deadline: float) -> None:
    while time.monotonic() < deadline:
        if process.poll() is not None:
            raise RuntimeError(f"packaged application failed during startup with code {process.returncode}")
        try:
            status = request_json(base + "/api/v1/status")
            integrations = status["integrations"]
            if integrations["restApi"]["state"] == "active" and integrations["prometheus"]["state"] == "active":
                return
        except (OSError, URLError, ValueError, KeyError):
            pass
        time.sleep(0.25)
    raise RuntimeError("packaged application did not become ready within 60 seconds")


def verify_running(base: str, version: str, process: subprocess.Popen) -> None:
    status = request_json(base + "/api/v1/status")
    integrations = status["integrations"]
    if integrations["restApi"]["state"] != "active" or integrations["prometheus"]["state"] != "active":
        raise RuntimeError("REST or Prometheus did not load from the isolated configuration")

    query = urlencode({
        "stationtype": "ALS-Distribution-Qualification",
        "dateutc": time.strftime("%Y-%m-%d %H:%M:%S", time.gmtime()),
        "tempf": "68", "humidity": "0", "windspeedmph": "0",
    })
    with urlopen(base + "/api/ambientweather/metrics?" + query, timeout=3.0) as response:
        if response.status != 200:
            raise RuntimeError(f"synthetic observation returned HTTP {response.status}")

    snapshot = request_json(base + "/api/v1/weather/stations/distribution-qualification/current?source=local")
    measurements = snapshot["measurements"]
    if (snapshot["stationId"] != "distribution-qualification" or snapshot["source"] != "local"
            or not snapshot["observedUtc"] or abs(float(measurements["outdoor_temperature_c"]) - 20.0) > 1e-6
            or float(measurements["humidity_pct"]) != 0.0 or float(measurements["wind_speed_m_s"]) != 0.0):
        raise RuntimeError("REST snapshot did not return the synthetic observations including zeros")

    metrics = request_text(base + "/metrics")
    if not re.search(r"^ambientweather_api_build_info\{[^}]*version=\"" + re.escape(version) + r"\"", metrics, re.M):
        raise RuntimeError("metrics build-info version did not match the package metadata")
    if process.poll() is not None:
        raise RuntimeError(f"application exited during checks with code {process.returncode}")


def stop_process(process: subprocess.Popen, rid: str) -> None:
    if process.poll() is not None:
        raise RuntimeError(f"application exited before graceful shutdown with code {process.returncode}")
    if rid == "win-x64":
        process.send_signal(signal.CTRL_BREAK_EVENT)
    else:
        process.send_signal(signal.SIGTERM)
    try:
        code = process.wait(timeout=12)
    except subprocess.TimeoutExpired:
        force_cleanup(process, rid)
        raise RuntimeError("application did not stop within the 12-second graceful shutdown deadline")
    if code != 0:
        raise RuntimeError(f"application graceful shutdown returned {code}")


def force_cleanup(process: subprocess.Popen, rid: str) -> None:
    if process.poll() is not None:
        return
    if rid == "win-x64":
        subprocess.run(["taskkill", "/PID", str(process.pid), "/T", "/F"],
                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=5, check=False)
    else:
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
    try:
        process.wait(timeout=5)
    except subprocess.TimeoutExpired:
        raise RuntimeError("force cleanup did not stop the packaged application")
    if process.poll() is None:
        raise RuntimeError("packaged application remained after force cleanup")


def qualify(rid: str, repo: Path, output_directory: Path) -> None:
    system, machine = platform.system(), platform.machine()
    verify_runner(rid, system, machine)
    version = app_version(repo)
    if not APP_VERSION_RE.fullmatch(version):
        raise RuntimeError("application version is not a valid release version")
    output_directory.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=f"als-dist-{rid}-", dir=output_directory) as temp_name:
        work = Path(temp_name)
        publish = work / "publish"
        extracted = work / "extracted"
        extracted.mkdir()
        run_checked(["dotnet", "restore", "src/Api/Api.csproj", "--locked-mode", "-m:1"], repo)
        run_checked(["dotnet", "publish", "src/Api/Api.csproj", "--configuration", "Release", "--runtime", rid,
                     "--no-restore", "--self-contained", "true", "--output", str(publish), "-m:1"], repo)
        suffix = ".zip" if rid == "win-x64" else ".tar.gz"
        package = work / f"als-{rid}{suffix}"
        archive_publish(publish, package, rid)
        digest = sha256_file(package)
        sidecar = package.with_suffix(package.suffix + ".sha256")
        sidecar.write_text(f"{digest}  {package.name}\n", encoding="ascii")
        if sha256_file(package) != sidecar.read_text(encoding="ascii").split()[0]:
            raise RuntimeError("distribution package checksum verification failed")
        names = extract_verified(package, extracted, rid)
        apphost = check_package(extracted, names, rid, version)
        revision = os.environ.get("GITHUB_SHA", "local")
        print(f"revision={revision} runner={system}/{machine} rid={rid} version={version} "
              f"files={len(names)} sha256={digest}", flush=True)

        config = {
            "Api": {"HostUrl": f"http://127.0.0.1:{reserve_port()}"},
            "Observability": {"Metrics": {"Enabled": True}},
            "Weather": {"Stations": [{"Id": "distribution-qualification", "SingleSenderLocal": True}]},
            "Integrations": {
                "RestApi": {"Enabled": True},
                "Alpaca": {"ObservingConditions": {"Enabled": False}, "SafetyMonitor": {"Enabled": False}},
                "InfluxDB": {"Enabled": False},
            },
        }
        (extracted / "configuration.local.json").write_text(json.dumps(config), encoding="utf-8")
        log_path = work / "application.log"
        with log_path.open("wb") as log:
            flags = subprocess.CREATE_NEW_PROCESS_GROUP if rid == "win-x64" else 0
            process = subprocess.Popen([str(apphost)], cwd=extracted, stdout=log, stderr=subprocess.STDOUT,
                                       creationflags=flags, start_new_session=(rid != "win-x64"))
            try:
                base = config["Api"]["HostUrl"]
                wait_for_ready(base, process, time.monotonic() + 60)
                verify_running(base, version, process)
                print("packaged startup, configuration, synthetic ingestion, REST snapshot and metrics passed", flush=True)
                stop_process(process, rid)
                print("graceful shutdown passed", flush=True)
            finally:
                force_cleanup(process, rid)

        retained, checksum, manifest = retain_package(
            package, publish, output_directory, rid, version, revision)
        print(f"release package={retained.name} checksum={checksum.name} manifest={manifest.name}", flush=True)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--rid", choices=sorted(RIDS), required=True)
    parser.add_argument("--output-directory", type=Path, required=True)
    parser.add_argument("--repository", type=Path, default=Path.cwd())
    args = parser.parse_args()
    try:
        qualify(args.rid, args.repository.resolve(), args.output_directory.resolve())
        return 0
    except Exception as error:
        print(f"distribution qualification failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
