#!/usr/bin/env python3
"""Fail release qualification if current NuGet advisory data is missing or reports a finding."""

from __future__ import annotations

import argparse
from pathlib import Path
import re
import subprocess
import sys


UNAVAILABLE = re.compile(r"\bNU1900\b|unable to load the service index|advisory data.*(?:unavailable|failed)", re.I)
VULNERABLE = re.compile(r"\bNU190[1-4]\b|has the following vulnerable packages|^\s*vulnerable packages found\b", re.I | re.M)


def verify(solution: Path, dotnet: str = "dotnet") -> None:
    restore = subprocess.run([dotnet, "restore", str(solution), "--locked-mode", "-m:1"],
                             check=False, capture_output=True, text=True)
    restore_output = restore.stdout + "\n" + restore.stderr
    if restore.returncode != 0:
        raise RuntimeError("locked solution restore failed during the NuGet advisory scan")
    if UNAVAILABLE.search(restore_output):
        raise RuntimeError("NuGet advisory data was unavailable; release dry run requires a current scan")
    if VULNERABLE.search(restore_output):
        raise RuntimeError("NuGet advisory scan reported one or more vulnerable packages")
    command = [dotnet, "list", str(solution), "package", "--vulnerable", "--include-transitive", "--no-restore"]
    result = subprocess.run(command, check=False, capture_output=True, text=True)
    output = result.stdout + "\n" + result.stderr
    if result.returncode != 0:
        raise RuntimeError("NuGet vulnerability scan command failed")
    if UNAVAILABLE.search(output):
        raise RuntimeError("NuGet advisory data was unavailable; release dry run requires a current scan")
    if VULNERABLE.search(output):
        raise RuntimeError("NuGet vulnerability scan reported one or more vulnerable packages")
    print("Current NuGet advisory scan passed for the complete solution, including transitive packages")


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--solution", type=Path, default=Path("src/AmbientWeatherLocalServer.sln"))
    parser.add_argument("--dotnet", default="dotnet")
    args = parser.parse_args(argv)
    try:
        verify(args.solution, args.dotnet)
        return 0
    except (OSError, RuntimeError) as error:
        print(f"NuGet advisory qualification failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
