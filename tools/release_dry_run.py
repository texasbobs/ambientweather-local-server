#!/usr/bin/env python3
"""Validate release inputs and the complete nonpublishing workflow evidence bundle."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import sys
import tarfile
import zipfile

from extract_release_notes import extract_release_notes


SEMVER_NUMBER = r"(?:0|[1-9][0-9]*)"
SEMVER_PRERELEASE_ID = r"(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*)"
TAG_VERSION = re.compile(
    rf"v?({SEMVER_NUMBER}\.{SEMVER_NUMBER}\.{SEMVER_NUMBER}"
    rf"(?:-{SEMVER_PRERELEASE_ID}(?:\.{SEMVER_PRERELEASE_ID})*)?)\Z")
FULL_SHA = re.compile(r"[0-9a-f]{40}\Z")
RIDS = ("win-x64", "linux-x64", "linux-arm64")
ARCHES = ("amd64", "arm64")


def normalize_tag(tag: str) -> str:
    match = TAG_VERSION.fullmatch(tag)
    if match is None:
        raise ValueError("release version must be a Docker-tag-safe semantic version, optionally prefixed with v")
    return match.group(1)


def normalize_version(version: str) -> str:
    return normalize_tag(version)


def resolve_qualification(mode: str, revision: str, *, tag: str = "", version: str = "",
                          candidate_sha: str = "", qualified_sha: str = "") -> tuple[str, str]:
    """Validate an unambiguous candidate-SHA or final-tag qualification request."""
    if not FULL_SHA.fullmatch(revision):
        raise ValueError("resolved source revision must be a full lowercase commit SHA")
    if mode == "candidate":
        if tag or qualified_sha:
            raise ValueError("candidate mode accepts only a version and candidate SHA")
        if not FULL_SHA.fullmatch(candidate_sha) or candidate_sha != revision:
            raise ValueError("candidate SHA must be a full SHA matching the checked-out commit")
        if not version:
            raise ValueError("candidate mode requires a release version")
        return normalize_version(version), revision
    if mode == "tag":
        if version or candidate_sha:
            raise ValueError("tag mode accepts a tag and its previously qualified SHA")
        if not tag or not FULL_SHA.fullmatch(qualified_sha):
            raise ValueError("tag mode requires a tag and full previously qualified SHA")
        if revision != qualified_sha:
            raise ValueError("release tag does not resolve to the qualified candidate SHA")
        return normalize_tag(tag), revision
    raise ValueError("qualification mode must be candidate or tag")


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def stream_identity(stream) -> tuple[int, str]:
    digest = hashlib.sha256()
    size = 0
    for block in iter(lambda: stream.read(1024 * 1024), b""):
        size += len(block)
        digest.update(block)
    return size, digest.hexdigest()


def check_release_inputs(tag: str, changelog: Path, notes_output: Path) -> str:
    version = normalize_tag(tag)
    notes = extract_release_notes(changelog.read_text(encoding="utf-8"), tag)
    notes_output.parent.mkdir(parents=True, exist_ok=True)
    notes_output.write_text(notes, encoding="utf-8")
    return version


def archive_entries(path: Path) -> dict[str, tuple[int, str]]:
    result: dict[str, tuple[int, str]] = {}
    if path.name.endswith(".zip"):
        with zipfile.ZipFile(path) as archive:
            for info in archive.infolist():
                if info.is_dir():
                    continue
                name = info.filename
                if name in result:
                    raise ValueError("release package contains a duplicate path")
                with archive.open(info) as stream:
                    result[name] = stream_identity(stream)
    elif path.name.endswith(".tar.gz"):
        with tarfile.open(path, "r:gz") as archive:
            for member in archive.getmembers():
                if member.isdir():
                    continue
                if not member.isfile():
                    raise ValueError("release archive contains an unsupported entry")
                stream = archive.extractfile(member)
                if stream is None:
                    raise ValueError("release archive entry cannot be read")
                if member.name in result:
                    raise ValueError("release package contains a duplicate path")
                result[member.name] = stream_identity(stream)
    else:
        raise ValueError("release package has an unsupported archive extension")
    if not result:
        raise ValueError("release package is empty")
    for name in result:
        member = PurePosixPath(name.replace("\\", "/"))
        if member.is_absolute() or ".." in member.parts:
            raise ValueError("release package contains an unsafe member path")
    return result


def verify_distribution(directory: Path, rid: str, version: str, revision: str) -> list[str]:
    prefix = f"als-{rid}-{version}"
    candidates = [directory / f"{prefix}.zip", directory / f"{prefix}.tar.gz"]
    packages = [path for path in candidates if path.is_file()]
    if len(packages) != 1:
        raise ValueError(f"expected exactly one package for {rid}")
    package = packages[0]
    checksum_path = directory / f"{package.name}.sha256"
    manifest_path = directory / f"{package.name}.manifest.json"
    if not checksum_path.is_file() or not manifest_path.is_file():
        raise ValueError(f"checksum or manifest is missing for {rid}")
    digest = sha256(package)
    if checksum_path.read_text(encoding="ascii") != f"{digest}  {package.name}\n":
        raise ValueError(f"package checksum sidecar mismatch for {rid}")
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    if (manifest.get("schemaVersion") != 1 or manifest.get("releaseVersion") != version
            or manifest.get("sourceRevision") != revision or manifest.get("rid") != rid
            or manifest.get("archive") != package.name or manifest.get("archiveSha256") != digest):
        raise ValueError(f"package identity metadata mismatch for {rid}")
    actual = archive_entries(package)
    expected = {}
    for entry in manifest.get("files", []):
        name = entry.get("path")
        if not isinstance(name, str) or name in expected:
            raise ValueError(f"package manifest has invalid or duplicate paths for {rid}")
        expected[name] = (entry.get("size"), entry.get("sha256"))
    if len(actual) != manifest.get("fileCount") or actual != expected:
        raise ValueError(f"package contents do not match the file manifest for {rid}")
    required = {"Api.dll", "Api.deps.json", "Api.runtimeconfig.json"}
    required |= {"Api.exe", "coreclr.dll", "hostfxr.dll", "hostpolicy.dll"} if rid == "win-x64" else {
        "Api", "libcoreclr.so", "libhostfxr.so", "libhostpolicy.so"
    }
    if not required.issubset(actual):
        raise ValueError(f"package is missing required application/runtime files for {rid}")
    return [package.name, checksum_path.name, manifest_path.name]


def verify_docker(directory: Path, arch: str, version: str, revision: str) -> list[str]:
    evidence_path = directory / f"als-docker-{arch}-{version}.json"
    evidence = json.loads(evidence_path.read_text(encoding="utf-8"))
    if (evidence.get("schemaVersion") != 1 or evidence.get("architecture") != arch
            or evidence.get("releaseVersion") != version or evidence.get("sourceRevision") != revision
            or evidence.get("platform") != f"linux/{arch}"
            or evidence.get("imageTag") != f"ambientweather-local-server:{version}"
            or not re.fullmatch(r"sha256:[0-9a-f]{64}", str(evidence.get("imageId", "")))
            or not re.fullmatch(r"[0-9a-f]{64}", str(evidence.get("savedImageSha256", "")))
            or not re.fullmatch(r"[0-9a-f]{64}", str(evidence.get("ociArchiveSha256", "")))
            or evidence.get("runtimeRegressionPassed") is not True
            or evidence.get("securityPolicyPassed") is not True
            or evidence.get("ociProvenanceVerified") is not True
            or evidence.get("ociSbomVerified") is not True):
        raise ValueError(f"Docker identity or qualification evidence mismatch for {arch}")
    files = [evidence_path.name]
    evidence_names: set[str] = set()
    for record in evidence.get("evidenceFiles", []):
        name = record.get("path")
        if (not isinstance(name, str) or PurePosixPath(name).name != name
                or "\\" in name or name in (".", "..") or name in evidence_names
                or not re.fullmatch(r"[0-9a-f]{64}", str(record.get("sha256", "")))):
            raise ValueError(f"Docker evidence file entry is invalid for {arch}")
        evidence_names.add(name)
        path = directory / name
        if not path.is_file() or sha256(path) != record["sha256"]:
            raise ValueError(f"Docker evidence file is missing or changed for {arch}")
        files.append(name)
    image_archive = directory / f"als-docker-{arch}-{version}.image.tar"
    oci_archive = directory / f"als-docker-{arch}-{version}.oci.tar"
    if (not image_archive.is_file() or not oci_archive.is_file()
            or sha256(image_archive) != evidence["savedImageSha256"]
            or sha256(oci_archive) != evidence["ociArchiveSha256"]
            or image_archive.name not in evidence_names or oci_archive.name not in evidence_names):
        raise ValueError(f"Docker image artifact identity mismatch for {arch}")
    attestations = verify_oci_attestations(oci_archive, version, revision, f"linux/{arch}")
    if not attestations["provenance"] or not attestations["sbom"]:
        raise ValueError(f"Docker OCI attestations are incomplete for {arch}")
    required_evidence = {
        f"als-{arch}-app.cdx.json", f"als-{arch}-sdk-build.cdx.json",
        f"als-{arch}-app-policy.json", f"als-{arch}-sdk-build-policy.json",
        f"als-{arch}-app-scan.json", f"als-{arch}-sdk-build-scan.json",
        f"als-{arch}-app-scan.json.status", f"als-{arch}-sdk-build-scan.json.status",
        f"als-{arch}-app-scan.json-scan.stderr.log", f"als-{arch}-app-scan.json-sbom.stderr.log",
        f"als-{arch}-sdk-build-scan.json-scan.stderr.log", f"als-{arch}-sdk-build-scan.json-sbom.stderr.log",
        f"als-{arch}-trivy-db-metadata.json", f"als-docker-{arch}-{version}-attestations.json",
        f"image-inputs-{arch}.txt", f"als-{arch}-app-image-inspect.json",
        f"als-{arch}-app-image-history.txt", f"als-{arch}-sdk-image-inspect.json",
        f"als-{arch}-sdk-image-history.txt",
        f"als-docker-{arch}-{version}.image.tar", f"als-docker-{arch}-{version}.oci.tar",
    }
    if not required_evidence.issubset(evidence_names):
        raise ValueError(f"Docker SBOM or policy evidence is incomplete for {arch}")
    return files


def verify_oci_attestations(path: Path, version: str, revision: str,
                            expected_platform: str) -> dict[str, bool]:
    """Check BuildKit's OCI index and in-toto statements for SBOM/provenance attestations."""
    with tarfile.open(path, "r:") as archive:
        members = {member.name: member for member in archive.getmembers() if member.isfile()}
        index_member = members.get("index.json")
        if index_member is None:
            raise ValueError("BuildKit OCI output has no index.json")
        index_stream = archive.extractfile(index_member)
        if index_stream is None:
            raise ValueError("BuildKit OCI index cannot be read")
        index = json.loads(index_stream.read())
        annotations = index.get("annotations", {})
        if (annotations.get("org.opencontainers.image.version") != version
                or annotations.get("org.opencontainers.image.revision") != revision):
            raise ValueError("BuildKit OCI version or source revision annotation mismatch")
        os_name, architecture = expected_platform.split("/", 1)
        image_descriptors = [item for item in index.get("manifests", [])
                             if item.get("annotations", {}).get("vnd.docker.reference.type") != "attestation-manifest"]
        expected_images = [item for item in image_descriptors
                           if item.get("platform", {}).get("os") == os_name
                           and item.get("platform", {}).get("architecture") == architecture]
        if not expected_images:
            raise ValueError("BuildKit OCI output does not contain the expected platform")
        image_digests = {item.get("digest") for item in expected_images}
        descriptors = [item for item in index.get("manifests", [])
                       if item.get("annotations", {}).get("vnd.docker.reference.type") == "attestation-manifest"]
        if not descriptors:
            raise ValueError("BuildKit OCI output has no attestation manifest")
        predicates: set[str] = set()
        for descriptor in descriptors:
            referenced_digest = descriptor.get("annotations", {}).get("vnd.docker.reference.digest")
            if referenced_digest not in image_digests:
                raise ValueError("OCI attestation does not reference the expected platform image")
            digest = descriptor.get("digest", "")
            if not re.fullmatch(r"sha256:[0-9a-f]{64}", digest):
                raise ValueError("OCI attestation descriptor digest is invalid")
            blob_member = members.get(f"blobs/sha256/{digest.removeprefix('sha256:')}")
            if blob_member is None:
                raise ValueError("OCI attestation manifest blob is missing")
            blob_stream = archive.extractfile(blob_member)
            if blob_stream is None:
                raise ValueError("OCI attestation manifest cannot be read")
            manifest_payload = blob_stream.read()
            if hashlib.sha256(manifest_payload).hexdigest() != digest.removeprefix("sha256:"):
                raise ValueError("OCI attestation manifest digest mismatch")
            manifest = json.loads(manifest_payload)
            for layer in manifest.get("layers", []):
                annotations = layer.get("annotations", {})
                predicate = annotations.get("in-toto.io/predicate-type", "")
                if predicate:
                    predicates.add(predicate.lower())
                layer_digest = layer.get("digest", "")
                if not re.fullmatch(r"sha256:[0-9a-f]{64}", layer_digest):
                    continue
                statement_member = members.get(f"blobs/sha256/{layer_digest.removeprefix('sha256:')}")
                if statement_member is None:
                    continue
                statement_stream = archive.extractfile(statement_member)
                if statement_stream is None:
                    continue
                statement_payload = statement_stream.read()
                if hashlib.sha256(statement_payload).hexdigest() != layer_digest.removeprefix("sha256:"):
                    raise ValueError("OCI attestation statement digest mismatch")
                statement = json.loads(statement_payload)
                statement_type = statement.get("predicateType")
                if isinstance(statement_type, str):
                    predicates.add(statement_type.lower())
        has_provenance = any("slsa.dev/provenance" in value for value in predicates)
        has_sbom = any("spdx.dev/document" in value or "cyclonedx" in value for value in predicates)
        if not has_provenance or not has_sbom:
            raise ValueError("BuildKit OCI output is missing an SBOM or SLSA provenance predicate")
        return {"provenance": True, "sbom": True}


def verify_bundle(directory: Path, version: str, revision: str, changelog: Path,
                  tag: str = "", qualified_sha: str = "") -> list[str]:
    version = normalize_version(version)
    identity_path = directory / "qualification.json"
    identity = json.loads(identity_path.read_text(encoding="utf-8"))
    expected_mode = "tag" if tag else "candidate"
    if (identity.get("schemaVersion") != 1 or identity.get("mode") != expected_mode
            or identity.get("releaseVersion") != version or identity.get("sourceRevision") != revision
            or identity.get("tag") != (tag or None)):
        raise ValueError("qualification evidence does not match the selected mode, version and source revision")
    if tag:
        resolved_version, resolved_revision = resolve_qualification(
            "tag", revision, tag=tag, qualified_sha=qualified_sha)
        if resolved_version != version or resolved_revision != revision:
            raise ValueError("final tag identity differs from the qualified version or commit")
    notes = directory / "release-notes.md"
    if not notes.is_file() or notes.read_text(encoding="utf-8") != extract_release_notes(
            changelog.read_text(encoding="utf-8"), version):
        raise ValueError("release notes do not match the selected tagged changelog section")
    files = [notes.name, identity_path.name]
    for rid in RIDS:
        files.extend(verify_distribution(directory, rid, version, revision))
    for arch in ARCHES:
        files.extend(verify_docker(directory, arch, version, revision))
    actual = {path.name for path in directory.iterdir() if path.is_file()}
    if any(path.is_dir() for path in directory.iterdir()) or actual != set(files):
        raise ValueError("release artifact bundle is incomplete or contains unexpected files")
    return files


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser()
    subparsers = parser.add_subparsers(dest="command", required=True)
    prepare = subparsers.add_parser("prepare")
    prepare.add_argument("tag")
    prepare.add_argument("--changelog", type=Path, default=Path("CHANGELOG.md"))
    prepare.add_argument("--notes-output", type=Path, required=True)
    candidate = subparsers.add_parser("prepare-candidate")
    candidate.add_argument("version")
    candidate.add_argument("--revision", required=True)
    candidate.add_argument("--candidate-sha", required=True)
    candidate.add_argument("--changelog", type=Path, default=Path("CHANGELOG.md"))
    candidate.add_argument("--notes-output", type=Path, required=True)
    candidate.add_argument("--evidence-output", type=Path, required=True)
    tag_prepare = subparsers.add_parser("prepare-tag")
    tag_prepare.add_argument("tag")
    tag_prepare.add_argument("--qualified-sha", required=True)
    tag_prepare.add_argument("--revision", required=True)
    tag_prepare.add_argument("--changelog", type=Path, default=Path("CHANGELOG.md"))
    tag_prepare.add_argument("--notes-output", type=Path, required=True)
    tag_prepare.add_argument("--evidence-output", type=Path, required=True)
    verify = subparsers.add_parser("verify")
    verify.add_argument("version")
    verify.add_argument("--revision", required=True)
    verify.add_argument("--tag", default="")
    verify.add_argument("--qualified-sha", default="")
    verify.add_argument("--directory", type=Path, required=True)
    verify.add_argument("--changelog", type=Path, default=Path("CHANGELOG.md"))
    oci = subparsers.add_parser("verify-oci")
    oci.add_argument("archive", type=Path)
    oci.add_argument("--output", type=Path, required=True)
    oci.add_argument("--version", required=True)
    oci.add_argument("--revision", required=True)
    oci.add_argument("--platform", required=True)
    args = parser.parse_args(argv)
    try:
        if args.command == "prepare":
            version = check_release_inputs(args.tag, args.changelog, args.notes_output)
            print(f"tag={args.tag} applicationVersion={version} releaseNotes={args.notes_output}")
        elif args.command in ("prepare-candidate", "prepare-tag"):
            if args.command == "prepare-candidate":
                version, revision = resolve_qualification(
                    "candidate", args.revision, version=args.version, candidate_sha=args.candidate_sha)
                tag = ""
            else:
                version, revision = resolve_qualification(
                    "tag", args.revision, tag=args.tag, qualified_sha=args.qualified_sha)
                tag = args.tag
            notes = extract_release_notes(args.changelog.read_text(encoding="utf-8"), version)
            args.notes_output.parent.mkdir(parents=True, exist_ok=True)
            args.notes_output.write_text(notes, encoding="utf-8")
            evidence = {"schemaVersion": 1, "mode": "candidate" if not tag else "tag",
                        "releaseVersion": version, "sourceRevision": revision, "tag": tag or None}
            args.evidence_output.parent.mkdir(parents=True, exist_ok=True)
            args.evidence_output.write_text(json.dumps(evidence, indent=2) + "\n", encoding="utf-8")
            print(f"mode={evidence['mode']} tag={tag or '-'} applicationVersion={version} revision={revision}")
        elif args.command == "verify":
            files = verify_bundle(args.directory, args.version, args.revision, args.changelog,
                                  tag=args.tag, qualified_sha=args.qualified_sha)
            print(f"Verified release dry-run bundle: version={args.version} revision={args.revision} files={len(files)}")
            for name in files:
                print(name)
        else:
            result = verify_oci_attestations(args.archive, args.version, args.revision, args.platform)
            args.output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
            print("Verified BuildKit OCI SBOM and provenance attestations")
        return 0
    except (OSError, ValueError, KeyError, TypeError, AttributeError, json.JSONDecodeError,
            tarfile.TarError, zipfile.BadZipFile) as error:
        print(f"release dry-run validation failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
