"""Synthetic container policy checks. Run from the repository root."""
from datetime import date
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import container_policy as cp

TODAY = date(2030, 1, 2)
PINS = {"app": "sha256:" + "a"*64, "sdk-build": "sha256:" + "b"*64}
CVE = "CVE-2030-1234"
SBOM_LOG = 'Detected OS family="ubuntu"\nNumber of language-specific files num=1'
LOG = SBOM_LOG + """
[vuln] Vulnerability scanning is enabled
[secret] Secret scanning is enabled
[ubuntu] Detecting vulnerabilities... pkg_num=1
[dotnet-core] Detecting vulnerabilities..."""
DB = {"Version": 2, "UpdatedAt": "2030-01-01T00:00:00Z"}


def finding(severity="MEDIUM", **changes):
    return dict({"VulnerabilityID": CVE, "PkgID": "sample@1", "PkgName": "sample", "InstalledVersion": "1",
                 "Status": "affected", "Severity": severity}, **changes)


def report(*findings, image="app", arch="amd64"):
    data = {
        "Trivy": {"Version": "test"}, "SchemaVersion": 2, "ArtifactType": "container_image",
        "ArtifactName": f"/scan/als-{image}-image.tar",
        "Metadata": {"ImageConfig": {"architecture": arch},
                     "RepoTags": [f"als:{cp.IMAGES[image]}-{arch}-test"]},
        "Results": [
            {"Class": "os-pkgs", "Type": "ubuntu", "Packages": [{"ID": "sample@1", "Name": "sample", "Version": "1"}],
             "Target": "sample-os", "Vulnerabilities": list(findings)},
            {"Class": "lang-pkgs", "Type": "dotnet-core", "Packages": [{"ID": "test@1", "Name": "test", "Version": "1"}],
             "Target": "sample-tool"}
        ]
    }
    if image == "sdk-build":
        data["Results"].append(dict(data["Results"][1], Type="nuget", Target="sample-project"))
    return data


def approval(**changes):
    return dict({"image": "app", "arch": "amd64", "manifest": PINS["app"], "target": "sample-os",
                 "package": "sample", "installed": "1", "fixed": "", "severity": "HIGH",
                 "cve": CVE, "rationale": "Synthetic review", "approval": "maintainer-approved PR #1",
                 "expires": "2030-01-02"}, **changes)


def decisions(data, exceptions=(), unavailable=(), arch="amd64", image="app"):
    rules = cp.rules({"exceptions": list(exceptions), "unavailable": list(unavailable)}, PINS, TODAY)
    return [d["decision"] for d in cp.evaluate(data, image, arch, PINS[image], "test", rules)]


class PolicyTests(unittest.TestCase):
    def test_clean_and_unresolved(self):
        self.assertEqual(decisions(report()), [])
        self.assertEqual(decisions(report(finding(), finding("LOW"))), ["disclose"]*2)
        for severity in ("HIGH", "CRITICAL"):
            self.assertEqual(decisions(report(finding(severity))), ["block-approval"])

    def test_published_fix_and_scoped_availability(self):
        data = report(finding("LOW", Status="fixed", FixedVersion="2"))
        self.assertEqual(decisions(data), ["block-fix"])
        self.assertEqual(decisions(data, [approval(severity="LOW", fixed="2")]), ["approved"])
        review = approval(fixed="2")
        for field in ("arch", "cve", "approval", "severity"):
            del review[field]
        review.update(architectures=["amd64"], cves=[CVE])
        self.assertEqual(decisions(data, unavailable=[review]), ["disclose"])
        for changes in (dict(fixed="3"), dict(architectures=["arm64"])):
            self.assertEqual(decisions(data, unavailable=[review | changes]), ["block-fix"])
        for severity in ("HIGH", "CRITICAL"):
            data["Results"][0]["Vulnerabilities"][0]["Severity"] = severity
            self.assertEqual(decisions(data, unavailable=[review]), ["block-approval"])
        for candidate in (data, report()):
            with self.assertRaises(ValueError):
                decisions(candidate, unavailable=[review | {"expires": "2030-01-01"}])

    def test_indeterminate(self):
        for changes in (dict(Status="unknown"), dict(Status="fixed"), dict(FixedVersion="2"),
                        dict(Status="fixed", FixedVersion=" "), dict(Status=None)):
            self.assertIn("block-indeterminate", decisions(report(finding("HIGH", **changes)), [approval()]))
        for severity in ("UNKNOWN", "other"):
            self.assertIn("block-unknown", decisions(report(finding(severity)), [approval()]))

    def test_exception_validation(self):
        data = report(finding("HIGH"))
        self.assertEqual(decisions(data, [approval()]), ["approved"])
        for field in approval():
            bad = approval()
            del bad[field]
            with self.assertRaises(ValueError):
                decisions(data, [bad])
        for changes in (dict(expires="2030-01-01"), dict(expires="2030-02-30"), dict(approval="yes"),
                        dict(cve="*"), dict(rationale=" "), dict(manifest=PINS["sdk-build"]), dict(extra=True)):
            with self.assertRaises(ValueError):
                decisions(data, [approval(**changes)])
        with self.assertRaises(ValueError):
            decisions(data, [approval(), approval()])

    def test_mismatch(self):
        for changes in (dict(package="other"), dict(installed="2"), dict(fixed="2"), dict(target="other"),
                        dict(cve="CVE-2030-5678"), dict(severity="CRITICAL")):
            self.assertEqual(decisions(report(finding("HIGH")), [approval(**changes)]),
                             ["block-approval", "block-mismatched-exception"])
        self.assertEqual(decisions(report(), [approval()]), ["block-mismatched-exception"])
        for image, arch in (("sdk-build", "amd64"), ("app", "arm64")):
            data = report(finding("HIGH"), image=image, arch=arch)
            self.assertEqual(decisions(data, [approval()], arch=arch, image=image), ["block-approval"])

    def test_reports_and_secrets(self):
        for results in (None, [], {}, [dict(report()["Results"][0], Vulnerabilities={})]):
            with self.assertRaises(ValueError):
                decisions(report() | {"Results": results})
        for data in (report(arch="arm64"), report(image="sdk-build"), report(finding(PkgName=""))):
            with self.assertRaises(ValueError):
                decisions(data)
        data = report()
        data["Results"].append({"Class": "secret", "Target": "sample", "Secrets": [
            {"RuleID": "sample", "Match": "synthetic", "Code": {"Lines": []}}]})
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "report"
            cp.retain(data, path, json.dumps(data).encode())
            self.assertEqual(cp.read(path)["Results"][-1]["Secrets"], [{"RuleID": "sample"}])
            self.assertEqual(decisions(cp.read(path)), ["block-secret"])

    def test_unrecognized_secret_field_is_never_uploaded(self):
        data = report()
        data["Results"][0]["secrets"] = [{"Match": "synthetic"}]
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "report"
            with self.assertRaises(ValueError):
                cp.retain(data, path, json.dumps(data).encode())
            self.assertFalse(path.exists())

    def test_invalid_sbom(self):
        data = {"bomFormat": "CycloneDX", "specVersion": "1.6",
                "metadata": {"component": {"name": "/scan/als-app-image.tar"}}, "components": []}
        for image in cp.IMAGES:
            with self.assertRaises(ValueError):
                cp.check_sbom(data, image)

    def test_malformed_inventory(self):
        for item in (finding(PkgID="absent"), finding(InstalledVersion="2"), finding(PkgName="wrong")):
            with self.assertRaises((ValueError, KeyError)):
                decisions(report(item))
        for change in ({"Vulnerabilites": []}, {"secrets": []}, {"Secrets": None}, {"Type": "other"}):
            data = report()
            data["Results"][0].update(change)
            with self.assertRaises(ValueError):
                decisions(data)
        with self.assertRaises(ValueError):
            decisions(report() | {"SchemaVersion": 2.0})

    def test_execution_and_advisories(self):
        data = report()
        del data["Results"][0]["Vulnerabilities"]
        cp.check_execution("0 0", LOG, SBOM_LOG, DB, data)
        for status in ("1 0", "0 1", "", "0", "0 0 0"):
            with self.assertRaises(ValueError):
                cp.check_execution(status, LOG, SBOM_LOG, DB, data)
        for db in ({}, {"Version": 2}, DB | {"UpdatedAt": "invalid"}, DB | {"Version": 1}):
            with self.assertRaises((KeyError, ValueError)):
                cp.check_execution("0 0", LOG, SBOM_LOG, db, data)
        for log in ("", LOG + "\nWARN unavailable DB", LOG.replace("pkg_num=1", "pkg_num=2"),
                    LOG.replace("[secret]", ""), LOG.replace("[vuln]", ""), LOG.replace("[dotnet-core]", "")):
            with self.assertRaises(ValueError):
                cp.check_execution("0 0", log, SBOM_LOG, DB, data)
        for log in ("", SBOM_LOG + "\nFATAL", SBOM_LOG.replace("num=1", "num=2")):
            with self.assertRaises(ValueError):
                cp.check_execution("0 0", LOG, log, DB, data)

    @patch("builtins.print")
    def test_independent_images_and_missing_evidence(self, output):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            policy = root / "policy.json"
            policy.write_text('{"exceptions": [], "unavailable": []}')
            db = root / "trivy-cache/db/metadata.json"
            db.parent.mkdir(parents=True)
            db.write_text(json.dumps(DB))
            database = db.with_name("trivy.db")
            database.write_bytes(b"synthetic")
            for arch in cp.ARCHES:
                for image in cp.IMAGES:
                    prefix = root / f"als-{arch}-{image}"
                    sbom = {"bomFormat": "CycloneDX", "specVersion": "1.6",
                            "metadata": {"component": {"name": f"/scan/als-{image}-image.tar"}},
                            "components": [{"name": "sample", "type": "library"}]}
                    Path(f"{prefix}.cdx.json").write_text(json.dumps(sbom))
                    Path(f"{prefix}-scan.json.status").write_text("0 0")
                    scan_log, sbom_log = LOG, SBOM_LOG
                    if image == "sdk-build":
                        scan_log = LOG.replace("files num=1", "files num=2") + "\n[nuget] Detecting vulnerabilities"
                        sbom_log = SBOM_LOG.replace("files num=1", "files num=2")
                    Path(f"{prefix}-scan.json-scan.stderr.log").write_text(scan_log)
                    Path(f"{prefix}-scan.json-sbom.stderr.log").write_text(sbom_log)
                    Path(f"{prefix}-scan.json.private").write_text(json.dumps(report(image=image, arch=arch)))
                self.assertEqual(cp.main(root, arch, "test", policy), 0)
                app = root / f"als-{arch}-app-scan.json.private"
                self.assertEqual(app.read_bytes(), app.with_suffix("").read_bytes())
                for evidence in [db, database, *root.glob(f"als-{arch}-*.log"),
                                 *root.glob(f"als-{arch}-*.status"), *root.glob(f"als-{arch}-*.cdx.json"),
                                 *root.glob(f"als-{arch}-*.private")]:
                    saved = evidence.read_bytes()
                    evidence.unlink()
                    self.assertEqual(cp.main(root, arch, "test", policy), 1)
                    evidence.write_bytes(b"")
                    self.assertEqual(cp.main(root, arch, "test", policy), 1)
                    evidence.write_bytes(saved)
                for image in cp.IMAGES:
                    raw_report = root / f"als-{arch}-{image}-scan.json.private"
                    saved = raw_report.read_bytes()
                    raw_report.write_text(json.dumps(report(finding("HIGH"), arch=arch, image=image)))
                    self.assertEqual(cp.main(root, arch, "test", policy), 1)
                    raw_report.write_bytes(saved)
                app.unlink()
                for raw in (None, "{", '{"Results":[],"Results":[]}'):
                    if raw:
                        app.write_text(raw)
                    self.assertEqual(cp.main(root, arch, "test", policy), 1)
                    self.assertEqual(cp.read(root / f"als-{arch}-sdk-build-policy.json"), [])
                app.write_text(json.dumps(report(arch=arch)))
                Path(f"{prefix}-scan.json.status").write_text("0 2")
                self.assertEqual(cp.main(root, arch, "test", policy), 1)
                self.assertEqual(cp.read(root / f"als-{arch}-app-policy.json"), [])


if __name__ == "__main__":
    unittest.main()
