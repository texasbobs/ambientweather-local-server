#!/usr/bin/env python3
"""Validate a locally generated user documentation website."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from html import unescape
from html.parser import HTMLParser
from pathlib import Path, PurePosixPath
import posixpath
import re
import sys
from urllib.parse import unquote, urlsplit


# Source discovery must not depend on where Bundler installed its gems.
NON_DOCUMENTATION_DIRECTORIES = frozenset({
    "vendor", "bundle", "node_modules", "_site", "site", "build", "dist", "coverage",
    "script", "lib", "bin",
    "tmp", "temp", "cache", "__pycache__", "fixtures", "tests",
})


def non_documentation_directory(name: str) -> bool:
    return name.startswith(".") or name.casefold() in NON_DOCUMENTATION_DIRECTORIES


def authored_sources(source_root: Path, suffixes: set[str]):
    """Walk project sources, pruning dependencies/build outputs before descent.

    Do not filter the generated site with this function: excluded source trees
    must still be rejected if accidentally copied to public output.
    """
    for directory, children, files in os.walk(source_root, followlinks=False):
        children[:] = sorted(name for name in children if not non_documentation_directory(name))
        for name in sorted(files):
            source = Path(directory) / name
            if source.suffix.lower() in suffixes:
                yield source


def documentation_pages(source_root: Path):
    for source in authored_sources(source_root, {".md"}):
        # Jekyll template/data/assets trees are audited as source, not pages.
        parents = source.relative_to(source_root).parts[:-1]
        if not any(name.startswith("_") or name in {"assets", "images"} for name in parents):
            yield source


class PageParser(HTMLParser):
    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.anchors: set[str] = set()
        self.links: list[str] = []
        self.elements: dict[str, tuple[str, dict[str, str | None]]] = {}
        self.table_count = 0
        self.nav_depth = 0
        self.nav_links = 0
        self._captures: list[tuple[str, list[str]]] = []
        self.identities: set[str] = set()

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        values = dict(attrs)
        if values.get("id"):
            self.elements[values["id"]] = (tag, values)
        if tag == "table":
            self.table_count += 1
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
        for index, directory in enumerate(path.relative_to(site).parts[:-1]):
            # The theme's bundled search runtime is an intentional public asset.
            native_search_vendor = index == 2 and path.relative_to(site).parts[:3] == ("assets", "js", "vendor")
            if non_documentation_directory(directory) and not native_search_vendor:
                errors.append(f"non-documentation output is present: {relative}")
                break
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


def validate_markdown_tables(source_root: Path, site: Path, baseurl: str = "") -> list[str]:
    """Check pipe-table boundaries and require corresponding rendered tables.

    Fenced code examples are excluded. Routes follow this manual's Jekyll
    defaults; custom permalinks require extending this mapping when introduced.
    """
    errors: list[str] = []
    separator = re.compile(r"^\s*\|?\s*:?-+:?\s*(?:\|\s*:?-+:?\s*)+\|?\s*$")
    for source in documentation_pages(source_root):
        lines = source.read_text(encoding="utf-8").splitlines()
        fence = None
        expected = 0
        for index, line in enumerate(lines):
            marker = re.match(r"^\s*(`{3,}|~{3,})", line)
            if marker:
                if fence is None:
                    fence = marker.group(1)[0]
                elif marker.group(1)[0] == fence:
                    fence = None
                continue
            if fence or not separator.fullmatch(line) or index == 0 or "|" not in lines[index - 1]:
                continue
            expected += 1
            if index > 1 and lines[index - 2].strip():
                errors.append(f"table requires a blank line before header: {source}:{index}")
            width = len(lines[index - 1].strip().removeprefix("|").removesuffix("|").split("|"))
            for row in lines[index + 1:]:
                if not row.strip() or "|" not in row:
                    break
                if len(row.strip().removeprefix("|").removesuffix("|").split("|")) != width:
                    errors.append(f"inconsistent table row: {source}: {row}")
        if not expected:
            continue
        relative = source.relative_to(source_root).as_posix()
        route = relative[:-3] + ".html"
        if relative.endswith("index.md"):
            route = relative[:-8] + "index.html"
        target, _ = resolve_site_url(site, "index.html", baseurl.rstrip("/") + "/" + route, baseurl)
        if target is None:
            errors.append(f"table page missing from generated site: {relative}")
            continue
        page = PageParser()
        page.feed(target.read_text(encoding="utf-8"))
        if page.table_count != expected:
            errors.append(f"rendered table count mismatch: {relative}: expected {expected}, found {page.table_count}")
    return errors


PROJECT_REPOSITORY = "https://github.com/texasbobs/ambientweather-local-server"
UPSTREAM_REPOSITORY = "https://github.com/philosowaffle/ambientweather-local-server"


def validate_repository_references(text: str, attribution_allowed: bool = False) -> list[str]:
    if attribution_allowed:
        text = text.replace("original [Ambient Weather Local Server](" + UPSTREAM_REPOSITORY + ")", "original ALS project attribution")
    references = re.findall(r"([a-z0-9_.-]+)/ambientweather-local-server", unescape(text).lower())
    return ["unintended upstream or other ALS repository reference" for owner in references if owner != "texasbobs"]


def validate_presentation_sources(root: Path) -> list[str]:
    errors = []
    sources = [root / "README.md"] + list(authored_sources(root / "user-documentation", {".md", ".yml", ".yaml", ".html", ".svg", ".js", ".scss"}))
    for source in sources:
        for error in validate_repository_references(source.read_text(encoding="utf-8"), source == root / "README.md"):
            errors.append(f"{source.relative_to(root)}: {error}")
    return errors


def validate_presentation(root: Path, site: Path, baseurl: str, edit_branch: str) -> list[str]:
    errors = validate_presentation_sources(root)
    for source in documentation_pages(root / "user-documentation"):
        relative = source.relative_to(root / "user-documentation").as_posix()
        route = relative[:-3] + ".html"
        target, _ = resolve_site_url(site, "index.html", baseurl.rstrip("/") + "/" + route, baseurl)
        if target is None:
            errors.append(f"presentation page missing: {relative}")
            continue
        text = target.read_text(encoding="utf-8")
        errors.extend(f"{relative}: {error}" for error in validate_repository_references(text))
        page = PageParser()
        page.feed(text)
        expected = f"{PROJECT_REPOSITORY}/edit/{edit_branch}/user-documentation/{relative}"
        if page.elements.get("edit-this-page", (None, {}))[1].get("href") != expected:
            errors.append(f"incorrect edit link: {relative}")
        for link in page.links:
            prefix = PROJECT_REPOSITORY + "/blob/"
            if link.startswith(prefix):
                branch, _, source_path = unquote(urlsplit(link).path[len("/texasbobs/ambientweather-local-server/blob/"):]).partition("/")
                resolved = (root / source_path).resolve()
                if branch != edit_branch or not resolved.is_relative_to(root.resolve()) or not resolved.is_file():
                    errors.append(f"incorrect repository source link: {relative}: {link}")
        for element in ("main-header", "search-input", "search-results", "appearance-light", "appearance-dark"):
            if element not in page.elements:
                errors.append(f"missing presentation control {element}: {relative}")
        for value in ("light", "dark"):
            tag, attrs = page.elements.get("appearance-" + value, (None, {}))
            if tag != "button" or attrs.get("type") != "button" or attrs.get("aria-pressed") != str(value == "light").lower():
                errors.append(f"invalid appearance button {value}: {relative}")
        if "als-development-notice" in text or "show_development_notice" in text:
            errors.append(f"obsolete development banner: {relative}")
        if not any("ambient weather local server" in identity for identity in page.identities):
            errors.append(f"incorrect site title: {relative}")
    for path in ("assets/css/just-the-docs-default.css", "assets/css/just-the-docs-dark.css", "assets/js/appearance.js", "assets/js/just-the-docs.js", "assets/js/search-data.json"):
        if not (site / path).is_file():
            errors.append(f"missing presentation asset: {path}")
    search = site / "assets/js/search-data.json"
    if search.is_file():
        try:
            data = json.loads(search.read_text(encoding="utf-8"))
            if not data:
                errors.append("empty search index")
        except (ValueError, OSError):
            errors.append("invalid search index")
    # Scan metadata, search indexes and other text outputs as well as page links.
    for output in site.rglob("*"):
        if output.is_file() and output.suffix in {".json", ".xml", ".css", ".js", ".svg", ".html"}:
            errors.extend(f"{output.relative_to(site)}: {e}" for e in validate_repository_references(output.read_text(encoding="utf-8")))
    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--site", type=Path, required=True)
    parser.add_argument("--baseurl", default="")
    parser.add_argument("--edit-branch", choices=("main", "develop"), default="main")
    parser.add_argument("--readme", type=Path, default=Path("README.md"))
    parser.add_argument("--repository-root", type=Path, default=Path("."))
    args = parser.parse_args(argv)
    site = args.site.resolve()
    root = args.repository_root.resolve()
    project_docs = root / "project-docs"
    engineering = source_identities(project_docs) if project_docs.is_dir() else {}
    fixture_hashes = fixture_content_hashes(project_docs)
    errors = validate_site(site, args.baseurl, engineering, fixture_hashes)
    errors.extend(validate_presentation(root, site, args.baseurl, args.edit_branch))
    errors.extend(validate_markdown_tables(root / "user-documentation", site, args.baseurl))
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
