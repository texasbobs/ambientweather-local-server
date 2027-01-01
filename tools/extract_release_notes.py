"""Extract a reviewed, version-specific section from CHANGELOG.md."""

from pathlib import Path
import re
import sys


NUMBER = r"(?:0|[1-9][0-9]*)"
PRERELEASE_ID = r"(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*)"
VERSION = re.compile(
    rf"v?{NUMBER}\.{NUMBER}\.{NUMBER}"
    rf"(?:-{PRERELEASE_ID}(?:\.{PRERELEASE_ID})*)?\Z")


def extract_release_notes(changelog: str, requested_version: str) -> str:
    if not VERSION.fullmatch(requested_version):
        raise ValueError("release version must be a semantic version")

    version = requested_version.removeprefix("v")
    lines = changelog.splitlines()
    headings = [i for i, line in enumerate(lines) if line == f"## [{version}]"]
    if len(headings) != 1:
        raise ValueError("release version must have exactly one changelog section")

    start = headings[0] + 1
    end = next((i for i in range(start, len(lines)) if lines[i].startswith("## ")), len(lines))
    body = "\n".join(lines[start:end]).strip()
    if not body:
        raise ValueError("release changelog section must not be empty")
    return body + "\n"


def main(argv: list[str]) -> int:
    if len(argv) != 3:
        print("usage: extract_release_notes.py VERSION OUTPUT", file=sys.stderr)
        return 2

    try:
        body = extract_release_notes(Path("CHANGELOG.md").read_text(encoding="utf-8"), argv[1])
        Path(argv[2]).write_text(body, encoding="utf-8")
    except (OSError, ValueError) as error:
        print(f"release notes extraction failed: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
