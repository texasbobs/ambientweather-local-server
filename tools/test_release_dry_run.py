import hashlib
import io
import json
from pathlib import Path
import re
import tempfile
import tarfile
import unittest
import zipfile

import release_dry_run as dry_run


class ReleaseDryRunTests(unittest.TestCase):
    @staticmethod
    def docker_evidence_names(arch, version):
        return [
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
        ]

    @staticmethod
    def write_oci_archive(path, version, revision, arch="amd64"):
        predicates = ("https://spdx.dev/Document", "https://slsa.dev/provenance/v1")
        statements = [json.dumps({"predicateType": predicate}).encode() for predicate in predicates]
        layers = []
        for predicate, payload in zip(predicates, statements):
            digest = hashlib.sha256(payload).hexdigest()
            layers.append({"digest": f"sha256:{digest}",
                           "annotations": {"in-toto.io/predicate-type": predicate}})
        manifest_payload = json.dumps({"schemaVersion": 2, "layers": layers}).encode()
        manifest_digest = hashlib.sha256(manifest_payload).hexdigest()
        index_payload = json.dumps({"schemaVersion": 2,
            "annotations": {"org.opencontainers.image.version": version,
                            "org.opencontainers.image.revision": revision},
            "manifests": [{"digest": "sha256:" + "b" * 64,
                           "platform": {"os": "linux", "architecture": arch}},
                          {"digest": f"sha256:{manifest_digest}",
                           "annotations": {"vnd.docker.reference.type": "attestation-manifest",
                                           "vnd.docker.reference.digest": "sha256:" + "b" * 64}}]}).encode()
        entries = {"index.json": index_payload,
                   f"blobs/sha256/{manifest_digest}": manifest_payload}
        entries.update({f"blobs/sha256/{hashlib.sha256(payload).hexdigest()}": payload
                        for payload in statements})
        with tarfile.open(path, "w") as archive:
            for name, payload in entries.items():
                info = tarfile.TarInfo(name)
                info.size = len(payload)
                archive.addfile(info, io.BytesIO(payload))

    def test_normalizes_supported_tag_forms(self):
        self.assertEqual(dry_run.normalize_tag("v1.2.3-rc.1"), "1.2.3-rc.1")
        self.assertEqual(dry_run.normalize_tag("1.2.3"), "1.2.3")
        for invalid in ("", "Unreleased", "1.2", "release-v1.2.3", "v1.2.3/",
                        "01.2.3", "1.2.3-..", "1.2.3-01", "1.2.3+build.4"):
            with self.subTest(tag=invalid), self.assertRaises(ValueError):
                dry_run.normalize_tag(invalid)

    def test_candidate_and_final_tag_inputs_are_unambiguous_and_same_commit(self):
        revision = "a" * 40
        self.assertEqual(dry_run.resolve_qualification(
            "candidate", revision, version="1.0.0-preview.1", candidate_sha=revision),
            ("1.0.0-preview.1", revision))
        self.assertEqual(dry_run.resolve_qualification(
            "tag", revision, tag="v1.0.0-preview.1", qualified_sha=revision),
            ("1.0.0-preview.1", revision))
        invalid = (
            ("candidate", revision, {"version": "1.0.0-preview.1"}),
            ("candidate", revision, {"version": "1.0.0-preview.1", "candidate_sha": "short"}),
            ("candidate", revision, {"version": "1.0.0-preview.1", "candidate_sha": "b" * 40}),
            ("candidate", revision, {"version": "1.0.0-preview.1", "candidate_sha": revision,
                                      "tag": "v1.0.0-preview.1"}),
            ("tag", revision, {"tag": "v1.0.0-preview.1", "qualified_sha": "b" * 40}),
            ("tag", revision, {"tag": "v1.0.0-preview.1", "qualified_sha": revision,
                               "version": "1.0.0-preview.1"}),
        )
        for mode, checked_out, values in invalid:
            with self.subTest(mode=mode, values=values), self.assertRaises(ValueError):
                dry_run.resolve_qualification(mode, checked_out, **values)

    def test_workflow_is_read_only_pinned_and_separate_from_disabled_publisher(self):
        root = Path(__file__).resolve().parent.parent
        workflow = (root / ".github/workflows/release-dry-run.yml").read_text(encoding="utf-8")
        publisher = (root / ".github/workflows/release.yml").read_text(encoding="utf-8")
        action_refs = re.findall(r"^\s*- uses:\s*([^\s]+)", workflow, re.M)
        self.assertGreater(len(action_refs), 0)
        self.assertTrue(all(re.search(r"@[0-9a-f]{40}$", ref) for ref in action_refs))
        self.assertIn("permissions:\n  contents: read", workflow)
        self.assertIn("push: true", publisher)
        self.assertIn("if: false # Re-enable only in a separately approved public-release change.", publisher)
        self.assertNotIn("contents: write", workflow)
        self.assertNotIn("docker/login-action", workflow)
        self.assertNotIn("ncipollo/release-action", workflow)
        self.assertNotIn("docker push", workflow)
        self.assertIn("IMAGE_TAG: ambientweather-local-server:${{ needs.prepare.outputs.app_version }}", workflow)
        self.assertNotIn(":latest", workflow)
        self.assertIn("workflow_call:", workflow)
        self.assertIn("candidate_sha:", workflow)
        self.assertIn("qualified_sha:", workflow)
        self.assertIn("refs/tags/{0}", workflow)
        self.assertIn("release-qualification:", (root / ".github/workflows/pr_check.yml").read_text(encoding="utf-8"))

    def test_prepare_requires_exact_nonempty_version_section(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            changelog = root / "CHANGELOG.md"
            changelog.write_text("## [Unreleased]\n\nDraft\n\n## [1.2.3]\n\nReviewed release notes.\n",
                                 encoding="utf-8")
            output = root / "release-notes.md"
            self.assertEqual(dry_run.check_release_inputs("v1.2.3", changelog, output), "1.2.3")
            self.assertEqual(output.read_text(encoding="utf-8"), "Reviewed release notes.\n")
            with self.assertRaises(ValueError):
                dry_run.check_release_inputs("v1.2.4", changelog, output)

    def test_distribution_verification_rejects_inconsistent_identity_and_contents(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            package_name = "als-win-x64-1.2.3.zip"
            package_path = root / package_name
            content = {
                "Api.exe": b"exe",
                "Api.dll": b"dll",
                "Api.deps.json": b"deps",
                "Api.runtimeconfig.json": b"runtimeconfig",
                "coreclr.dll": b"coreclr",
                "hostfxr.dll": b"hostfxr",
                "hostpolicy.dll": b"hostpolicy",
            }
            with zipfile.ZipFile(package_path, "w") as archive:
                for name, payload in content.items():
                    archive.writestr(name, payload)
            digest = hashlib.sha256(package_path.read_bytes()).hexdigest()
            (root / f"{package_name}.sha256").write_text(f"{digest}  {package_name}\n", encoding="ascii")
            (root / f"{package_name}.manifest.json").write_text(json.dumps({
                "schemaVersion": 1,
                "releaseVersion": "1.2.3",
                "sourceRevision": "abc123",
                "rid": "win-x64",
                "archive": package_name,
                "archiveSha256": digest,
                "fileCount": len(content),
                "files": [{"path": name, "size": len(payload), "sha256": hashlib.sha256(payload).hexdigest()}
                          for name, payload in content.items()],
            }), encoding="utf-8")

            self.assertEqual(dry_run.verify_distribution(root, "win-x64", "1.2.3", "abc123"),
                             [package_name, f"{package_name}.sha256", f"{package_name}.manifest.json"])
            with self.assertRaises(ValueError):
                dry_run.verify_distribution(root, "win-x64", "1.2.3", "bad-revision")

    def test_oci_attestation_verification_requires_sbom_and_provenance(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "image.oci.tar"
            self.write_oci_archive(path, "1.2.3", "abc123")
            self.assertEqual(dry_run.verify_oci_attestations(path, "1.2.3", "abc123", "linux/amd64"),
                             {"provenance": True, "sbom": True})
            with self.assertRaises(ValueError):
                dry_run.verify_oci_attestations(path, "1.2.4", "abc123", "linux/amd64")

    def test_docker_evidence_verification_requires_complete_hashed_evidence(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            version, revision, arch = "1.2.3", "abc123", "amd64"
            evidence_names = self.docker_evidence_names(arch, version)
            for name in evidence_names:
                path = root / name
                if name.endswith(".oci.tar"):
                    self.write_oci_archive(path, version, revision)
                else:
                    path.write_bytes(name.encode())
            record = {
                "schemaVersion": 1, "architecture": arch, "releaseVersion": version,
                "sourceRevision": revision, "platform": "linux/amd64", "imageId": "sha256:" + "a" * 64,
                "imageTag": f"ambientweather-local-server:{version}",
                "savedImageSha256": dry_run.sha256(root / f"als-docker-{arch}-{version}.image.tar"),
                "ociArchiveSha256": dry_run.sha256(root / f"als-docker-{arch}-{version}.oci.tar"),
                "runtimeRegressionPassed": True, "securityPolicyPassed": True,
                "ociProvenanceVerified": True, "ociSbomVerified": True,
                "evidenceFiles": [{"path": name, "sha256": dry_run.sha256(root / name)}
                                  for name in evidence_names],
            }
            evidence_path = root / f"als-docker-{arch}-{version}.json"
            evidence_path.write_text(json.dumps(record), encoding="utf-8")
            self.assertIn(evidence_path.name, dry_run.verify_docker(root, arch, version, revision))
            (root / evidence_names[0]).write_bytes(b"modified")
            with self.assertRaises(ValueError):
                dry_run.verify_docker(root, arch, version, revision)

    def test_complete_five_target_bundle_verifies_exact_tag_notes_and_all_artifacts(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            assets = root / "assets"
            assets.mkdir()
            version, revision, tag = "1.2.3", "a" * 40, "v1.2.3"
            changelog = root / "CHANGELOG.md"
            changelog.write_text("## [Unreleased]\n\nDraft.\n\n## [1.2.3]\n\nApproved notes.\n",
                                 encoding="utf-8")
            (assets / "release-notes.md").write_text("Approved notes.\n", encoding="utf-8")
            (assets / "qualification.json").write_text(json.dumps({
                "schemaVersion": 1, "mode": "candidate", "releaseVersion": version,
                "sourceRevision": revision, "tag": None,
            }), encoding="utf-8")

            for rid in dry_run.RIDS:
                suffix = ".zip" if rid == "win-x64" else ".tar.gz"
                name = f"als-{rid}-{version}{suffix}"
                required = {"Api.dll", "Api.deps.json", "Api.runtimeconfig.json"}
                required |= {"Api.exe", "coreclr.dll", "hostfxr.dll", "hostpolicy.dll"} if rid == "win-x64" else {
                    "Api", "libcoreclr.so", "libhostfxr.so", "libhostpolicy.so"
                }
                payloads = {path: f"{rid}:{path}".encode() for path in required}
                archive_path = assets / name
                if suffix == ".zip":
                    with zipfile.ZipFile(archive_path, "w") as archive:
                        for path, payload in payloads.items():
                            archive.writestr(path, payload)
                else:
                    with tarfile.open(archive_path, "w:gz") as archive:
                        for path, payload in payloads.items():
                            info = tarfile.TarInfo(path)
                            info.size = len(payload)
                            archive.addfile(info, io.BytesIO(payload))
                digest = dry_run.sha256(archive_path)
                (assets / f"{name}.sha256").write_text(f"{digest}  {name}\n", encoding="ascii")
                (assets / f"{name}.manifest.json").write_text(json.dumps({
                    "schemaVersion": 1, "releaseVersion": version, "sourceRevision": revision,
                    "rid": rid, "archive": name, "archiveSha256": digest, "fileCount": len(payloads),
                    "files": [{"path": path, "size": len(payload), "sha256": hashlib.sha256(payload).hexdigest()}
                              for path, payload in payloads.items()],
                }), encoding="utf-8")

            for arch in dry_run.ARCHES:
                names = self.docker_evidence_names(arch, version)
                for name in names:
                    target = assets / name
                    if name.endswith(".oci.tar"):
                        self.write_oci_archive(target, version, revision, arch)
                    else:
                        target.write_bytes(name.encode())
                (assets / f"als-docker-{arch}-{version}-attestations.json").write_text(
                    '{"provenance":true,"sbom":true}\n', encoding="utf-8")
                evidence = {
                    "schemaVersion": 1, "architecture": arch, "releaseVersion": version,
                    "sourceRevision": revision, "platform": f"linux/{arch}",
                "imageTag": f"ambientweather-local-server:{version}",
                    "imageId": "sha256:" + "c" * 64,
                    "savedImageSha256": dry_run.sha256(assets / f"als-docker-{arch}-{version}.image.tar"),
                    "ociArchiveSha256": dry_run.sha256(assets / f"als-docker-{arch}-{version}.oci.tar"),
                    "runtimeRegressionPassed": True, "securityPolicyPassed": True,
                    "ociProvenanceVerified": True, "ociSbomVerified": True,
                    "evidenceFiles": [{"path": name, "sha256": dry_run.sha256(assets / name)} for name in names],
                }
                (assets / f"als-docker-{arch}-{version}.json").write_text(json.dumps(evidence), encoding="utf-8")

            verified = dry_run.verify_bundle(assets, version, revision, changelog)
            self.assertEqual(len(verified), len({path.name for path in assets.iterdir()}))
            self.assertEqual(len(verified), 2 + 3 * 3 + 2 * (1 + len(self.docker_evidence_names("amd64", version))))
            identity_path = assets / "qualification.json"
            identity_path.write_text(json.dumps({
                "schemaVersion": 1, "mode": "tag", "releaseVersion": version,
                "sourceRevision": revision, "tag": tag,
            }), encoding="utf-8")
            self.assertIn("qualification.json", dry_run.verify_bundle(
                assets, version, revision, changelog, tag=tag, qualified_sha=revision))
            with self.assertRaises(ValueError):
                dry_run.verify_bundle(assets, version, revision, changelog,
                                      tag=tag, qualified_sha="b" * 40)
            identity_path.write_text(json.dumps({
                "schemaVersion": 1, "mode": "candidate", "releaseVersion": version,
                "sourceRevision": revision, "tag": None,
            }), encoding="utf-8")
            (assets / "unexpected.txt").write_text("partial bundle", encoding="utf-8")
            with self.assertRaises(ValueError):
                dry_run.verify_bundle(assets, version, revision, changelog)


if __name__ == "__main__":
    unittest.main()
