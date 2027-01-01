#!/usr/bin/env python3
"""Validate a locally generated user documentation website."""

from __future__ import annotations

import argparse
import hashlib
from html import unescape
from html.parser import HTMLParser
from pathlib import Path, PurePosixPath
import posixpath
import re
import sys
from urllib.parse import unquote, urlsplit


class PageParser(HTMLParser):
    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.anchors: set[str] = set()
        self.links: list[str] = []
        self.nav_depth = 0
        self.nav_links = 0
        self._captures: list[tuple[str, list[str]]] = []
        self.identities: set[str] = set()

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        values = dict(attrs)
        if tag in {"h1", "title"}:
            self._captures.append((tag, []))
        if "id" in values and values["id"]:
            self.anchors.add(values["id"] or "")
        if tag == "a" and values.get("name"):
            self.anchors.add(values["name"] or "")
        if tag == "nav":
            self.nav_depth += 1
        for attribute in ("href", "src", "poster", "xlink:href"):
            value = values.get(attribute)
            if value:
                self.links.append(value)
                if tag == "a" and self.nav_depth:
                    self.nav_links += 1
        srcset = values.get("srcset")
        if srcset:
            self.links.extend(part.strip().split()[0] for part in srcset.split(",") if part.strip())

    def handle_endtag(self, tag: str) -> None:
        if tag == "nav" and self.nav_depth:
            self.nav_depth -= 1
        for index in range(len(self._captures) - 1, -1, -1):
            capture_tag, pieces = self._captures[index]
            if capture_tag == tag:
                identity = normalize_identity(" ".join(pieces))
                if identity:
                    self.identities.add(identity)
                del self._captures[index]
                break

    def handle_data(self, data: str) -> None:
        for _, pieces in self._captures:
            pieces.append(data)


def normalize_identity(value: str) -> str:
    return " ".join(value.split()).casefold()


def markdown_heading_text(value: str) -> str:
    value = re.sub(r"!\[([^]]*)\]\([^)]*\)", r"\1", value)
    value = re.sub(r"\[([^]]+)\]\([^)]*\)", r"\1", value)
    value = re.sub(r"[`*_~]", "", value)
    return unescape(value)


def source_identities(project_docs: Path) -> dict[str, str]:
    identities: dict[str, str] = {}
    for source in project_docs.rglob("*.md"):
        content = source.read_text(encoding="utf-8")
        candidates: list[str] = []
        front_matter = re.match(r"^---\s*\n(.*?)\n---\s*\n", content, re.DOTALL)
        if front_matter:
            match = re.search(r"^title:\s*(.*?)\s*$", front_matter.group(1), re.MULTILINE)
            if match:
                candidates.append(markdown_heading_text(match.group(1).strip().strip("\"'")))
        heading = re.search(r"^#\s+(.+?)\s*#*\s*$", content, re.MULTILINE)
        if heading:
            candidates.append(markdown_heading_text(heading.group(1)))
        for candidate in candidates:
            identity = normalize_identity(candidate)
            if identity:
                identities[identity] = source.relative_to(project_docs).as_posix()
    return identities


def fixture_content_hashes(project_docs: Path) -> set[str]:
    fixtures = project_docs / "fixtures"
    if not fixtures.is_dir():
        return set()
    return {
        hashlib.sha256(path.read_bytes()).hexdigest()
        for path in fixtures.rglob("*") if path.is_file()
    }


def is_external(url: str) -> bool:
    parsed = urlsplit(url)
    return bool(parsed.scheme or parsed.netloc) or url.startswith(("//", "data:", "javascript:", "mailto:", "tel:"))


def candidate_paths(path: str) -> list[str]:
    if not path:
        return []
    if path.endswith("/"):
        return [posixpath.join(path, "index.html")]
    suffix = PurePosixPath(path).suffix
    if suffix:
        return [path]
    return [path + ".html", posixpath.join(path, "index.html")]


def resolve_site_url(site: Path, current: str, url: str, baseurl: str) -> tuple[Path | None, str]:
    parsed = urlsplit(url)
    fragment = unquote(parsed.fragment)
    if is_external(url):
        return None, fragment
    path = unquote(parsed.path)
    if path.startswith("/"):
        prefix = baseurl.rstrip("/")
        if prefix and (path == prefix or path.startswith(prefix + "/")):
            path = path[len(prefix):]
        path = path.lstrip("/")
        if not path:
            path = "index.html"
    elif path:
        path = posixpath.normpath(posixpath.join(posixpath.dirname(current), path))
    else:
        path = current
    for candidate in candidate_paths(path):
        resolved = (site / candidate).resolve()
        if resolved.is_relative_to(site.resolve()) and resolved.is_file():
            return resolved, fragment
    return None, fragment


def validate_site(
    site: Path,
    baseurl: str = "",
    engineering_identities: dict[str, str] | None = None,
    fixture_hashes: set[str] | None = None,
) -> list[str]:
    errors: list[str] = []
    if not site.is_dir():
        return [f"generated site directory does not exist: {site}"]
    html_files = sorted(site.rglob("*.html"))
    if not html_files:
        return ["generated site contains no HTML pages"]

    relative_html = {p.relative_to(site).as_posix(): p for p in html_files}
    pages: dict[str, PageParser] = {}
    for relative, path in relative_html.items():
        parser = PageParser()
        parser.feed(path.read_text(encoding="utf-8"))
        parser.close()
        pages[relative] = parser
        if parser.nav_links == 0:
            errors.append(f"page has no linked navigation element: {relative}")
        for identity in parser.identities:
            source = (engineering_identities or {}).get(identity)
            if source:
                errors.append(f"engineering record is present: {relative} matches project-docs/{source}")

    for path in (p for p in site.rglob("*") if p.is_file()):
        relative = path.relative_to(site).as_posix()
        lowered = relative.lower()
        name = PurePosixPath(lowered).name
        if "project-docs/" in lowered or "/fixtures/" in "/" + lowered:
            errors.append(f"engineering documentation or fixture path is present: {relative}")
        if name in {"observations.jsonl", "requests-responses.json", "online-final.prom", "offline-complete.prom"}:
            errors.append(f"test fixture is present: {relative}")
        if fixture_hashes and hashlib.sha256(path.read_bytes()).hexdigest() in fixture_hashes:
            errors.append(f"test fixture content is present: {relative}")

    def check_url(current: str, url: str) -> None:
        if is_external(url):
            return
        target, fragment = resolve_site_url(site, current, url, baseurl)
        if target is None:
            errors.append(f"broken link or asset in {current}: {url}")
            return
        target_relative = target.relative_to(site.resolve()).as_posix()
        if fragment and target_relative in pages and fragment not in pages[target_relative].anchors:
            errors.append(f"missing anchor in {current}: {url}")

    for relative, parser in pages.items():
        for url in parser.links:
            check_url(relative, url)

    css_url = re.compile(r"url\(\s*(['\"]?)(.*?)\1\s*\)", re.IGNORECASE)
    css_import = re.compile(r"@import\s+(?:url\(\s*)?['\"]?([^'\"\s;)]+)", re.IGNORECASE)
    for path in site.rglob("*.css"):
        relative = path.relative_to(site).as_posix()
        content = path.read_text(encoding="utf-8", errors="replace")
        for _, url in css_url.findall(content):
            if url and not url.startswith("#"):
                check_url(relative, url)
        for url in css_import.findall(content):
            if url and not url.startswith("#"):
                check_url(relative, url)

    return errors


def validate_readme(readme: Path, repository_root: Path, site: Path, baseurl: str) -> list[str]:
    errors: list[str] = []
    text = readme.read_text(encoding="utf-8")
    for target in re.findall(r"\]\(([^)\s]+)(?:\s+[^)]*)?\)", text):
        parsed = urlsplit(target)
        if is_external(target) or not parsed.path:
            continue
        source = (repository_root / unquote(parsed.path)).resolve()
        if not source.is_file() or not source.is_relative_to(repository_root.resolve()):
            errors.append(f"README link does not resolve in the repository: {target}")
            continue
        prefix = "user-documentation/"
        if parsed.path.startswith(prefix) and parsed.path.lower().endswith(".md"):
            relative = unquote(parsed.path)[len(prefix):]
            if relative.endswith("index.md"):
                route = posixpath.dirname(relative) + "/"
            else:
                route = relative[:-3]
            url = (baseurl.rstrip("/") + "/" if baseurl else "/") + route
            if parsed.fragment:
                url += "#" + parsed.fragment
            target_page, fragment = resolve_site_url(site, "index.html", url, baseurl)
            if target_page is None:
                errors.append(f"README user documentation link is absent from generated site: {target}")
            elif fragment:
                parser = PageParser()
                parser.feed(target_page.read_text(encoding="utf-8"))
                if fragment not in parser.anchors:
                    errors.append(f"README user documentation anchor is missing: {target}")
    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--site", type=Path, required=True)
    parser.add_argument("--baseurl", default="")
    parser.add_argument("--readme", type=Path, default=Path("README.md"))
    parser.add_argument("--repository-root", type=Path, default=Path("."))
    args = parser.parse_args(argv)
    site = args.site.resolve()
    root = args.repository_root.resolve()
    project_docs = root / "project-docs"
    engineering = source_identities(project_docs) if project_docs.is_dir() else {}
    fixture_hashes = fixture_content_hashes(project_docs)
    errors = validate_site(site, args.baseurl, engineering, fixture_hashes)
    errors.extend(validate_readme(args.readme.resolve(), root, site, args.baseurl))
    if errors:
        for error in errors:
            print(f"FAIL: {error}")
        return 1
    print(f"PASS: validated {len(list(site.rglob('*.html')))} HTML pages and referenced assets")
    print("PASS: generated site excludes project documentation and test fixtures")
    print("PASS: root README documentation links resolve")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
