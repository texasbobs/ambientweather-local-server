"""Inspect docker export without disclosing file contents."""

import json
from pathlib import Path, PurePosixPath
import sys
import tarfile

REQUIRED = {"app/api/Api", "etc/ssl/certs/ca-certificates.crt"}
PROHIBITED = {
    ".git", "agents.md", "code-review-report.md", ".env", "configuration.local.json",
    "pyroscope", "entrypoint.sh", "sh", "bash", "dash", "ash", "busybox", "zsh", "ksh",
    "apt", "apt-get", "apt-cache", "dpkg", "dpkg-deb", "apk", "yum", "dnf", "rpm",
}


def inspect(stream, example):
    missing = REQUIRED.copy()
    prohibited = set()
    with tarfile.open(fileobj=stream, mode="r|") as archive:
        for member in archive:
            path = PurePosixPath(member.name.lstrip("/"))
            name = str(path)
            missing.discard(name)
            # docker export can expose the underlying COPY beneath the config mount.
            if name == "app/configuration.local.json" and member.isfile() and member.size == len(example):
                if archive.extractfile(member).read() == example:
                    continue
            if any(part in PROHIBITED or part.startswith(".env.") or
                   part.endswith((".pdb", ".csproj", ".sln", ".slnx"))
                   for part in name.lower().split("/")):
                prohibited.add(name)
    return sorted(missing), sorted(prohibited)


if __name__ == "__main__":
    missing, prohibited = inspect(sys.stdin.buffer, Path("api.configuration.example.json").read_bytes())
    if missing:
        print("Image inspection missing required entries: " + json.dumps(missing), file=sys.stderr)
    if prohibited:
        print("Image inspection found prohibited entries: " + json.dumps(prohibited), file=sys.stderr)
    sys.exit(int(bool(missing or prohibited)))
