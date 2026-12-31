"""Evaluate both ALS Trivy scans for one architecture. Never log report contents."""
import argparse
from datetime import date, datetime, timezone
import json
from pathlib import Path
import re
import sys

IMAGES = {"app": "ci", "sdk-build": "sdk-build"}
ARCHES = ("amd64", "arm64")
SCOPE = ("image", "manifest", "target", "package", "installed", "fixed")
COMMON = set(SCOPE) | {"expires", "rationale"}


def require(condition):
    if not condition:
        raise ValueError("invalid evidence or policy")


def unique_object(pairs):
    obj = dict(pairs)
    require(len(obj) == len(pairs))
    return obj


def parse(raw):
    return json.loads(raw.decode("utf-8"), object_pairs_hook=unique_object,
                      parse_constant=lambda _: require(False))


def read(path):
    return parse(path.read_bytes())


def string(value):
    return isinstance(value, str) and value and value == value.strip() and value.isprintable()


def manifests():
    dockerfile = Path("docker/Dockerfile").read_text()
    result = {}
    for image, repo in (("app", "aspnet"), ("sdk-build", "sdk")):
        pattern = rf"^FROM (?:--platform=\S+ )?mcr\.microsoft\.com/dotnet/{repo}:\S+@(sha256:[a-f0-9]{{64}}) AS "
        digest, = re.findall(pattern, dockerfile, re.MULTILINE)
        result[image] = digest
    return result


def key(record, arch, cve):
    return (arch, cve, *(record[field] for field in SCOPE))


def rules(policy, pins, today):
    require(isinstance(policy, dict) and set(policy) == {"exceptions", "unavailable"})
    exceptions, unavailable = {}, set()
    for kind, records in policy.items():
        require(isinstance(records, list))
        approval = kind == "exceptions"
        extra = {"arch", "cve", "severity", "approval"} if approval else {"architectures", "cves"}
        for r in records:
            require(isinstance(r, dict) and set(r) == COMMON | extra)
            require(all(string(r[k]) for k in r.keys() - {"fixed", "architectures", "cves"}))
            require(r["image"] in pins and re.fullmatch(r"sha256:[a-f0-9]{64}", r["manifest"]))
            require(string(r["fixed"]) or (approval and r["fixed"] == ""))
            require(re.fullmatch(r"\d{4}-\d\d-\d\d", r["expires"]))
            require(date.fromisoformat(r["expires"]) >= today)
            current = r["manifest"] == pins[r["image"]]
            if approval:
                require(current)
                require(re.fullmatch(r"maintainer-approved PR #[1-9][0-9]*", r["approval"]))
                require(r["severity"] in ("LOW", "MEDIUM", "HIGH", "CRITICAL"))
            arches = [r["arch"]] if approval else r["architectures"]
            cves = [r["cve"]] if approval else r["cves"]
            require(isinstance(arches, list) and arches and isinstance(cves, list) and cves)
            for arch in arches:
                require(arch in ARCHES)
                for cve in cves:
                    require(re.fullmatch(r"CVE-[0-9]{4}-[0-9]{4,}", cve))
                    scope = key(r, arch, cve)
                    if approval:
                        require(scope not in exceptions)
                        exceptions[scope] = r["severity"]
                    elif current:
                        require(scope not in unavailable)
                        unavailable.add(scope)
    return exceptions, unavailable


def disposition(v, scope, exceptions, unavailable):
    severity = v["Severity"]
    if severity not in ("LOW", "MEDIUM", "HIGH", "CRITICAL"):
        return "block-unknown"
    status = v.get("Status")
    fixed = v.get("FixedVersion")
    if status == "fixed" and string(fixed) and all(part.strip() for part in fixed.split(",")):
        needs_fix_review = scope not in unavailable
    elif status in ("affected", "will_not_fix", "fix_deferred", "end_of_life") and "FixedVersion" not in v:
        needs_fix_review = False
    else:
        return "block-indeterminate"
    if severity in ("HIGH", "CRITICAL") or needs_fix_review:
        if exceptions.get(scope) == severity:
            return "approved"
        return "block-approval" if severity in ("HIGH", "CRITICAL") else "block-fix"
    return "disclose"


def check_structure(report):
    # Validate the pinned JSON layout before writing anything eligible for upload.
    require(set(report) <= {"SchemaVersion", "Trivy", "ReportID", "CreatedAt", "ArtifactID",
                            "ArtifactName", "ArtifactType", "Metadata", "Results"})
    require(isinstance(report["Results"], list))
    for result in report["Results"]:
        require(set(result) <= {"Target", "Class", "Type", "Packages", "Secrets", "Vulnerabilities"})
        require(isinstance(result.get("Secrets", []), list))
        require(isinstance(result.get("Vulnerabilities", []), list))


def evaluate(report, image, arch, pin, revision, policy):
    exceptions, unavailable = policy
    pending = {s for s in exceptions if s[0] == arch and s[2] == image}
    archive = f"/scan/als-{image}-image.tar"
    require(type(report["SchemaVersion"]) is int and report["SchemaVersion"] == 2 and report["ArtifactType"] == "container_image")
    require(report["ArtifactName"] == archive and string(report["Trivy"]["Version"]))
    metadata = report["Metadata"]
    require(metadata["ImageConfig"]["architecture"] == arch)
    require(metadata["RepoTags"] == [f"als:{IMAGES[image]}-{arch}-{revision}"])
    check_structure(report)
    decisions = []
    targets = set()
    types = set()
    for result in report["Results"]:
        require(string(result["Target"]) and result["Class"] in ("os-pkgs", "lang-pkgs", "secret"))
        require(result["Target"] not in targets)
        targets.add(result["Target"])
        packages = {}
        if result["Class"] != "secret":
            require(isinstance(result["Packages"], list) and result["Packages"])
            for pkg in result["Packages"]:
                require(string(pkg["Name"]) and string(pkg["Version"]) and string(pkg["ID"]))
                require(pkg["ID"] not in packages)
                version = pkg["Version"]
                if pkg.get("Release"):
                    version += "-" + pkg["Release"]
                if pkg.get("Epoch"):
                    version = f'{pkg["Epoch"]}:{version}'
                packages[pkg["ID"]] = (pkg["Name"], version)
            if result["Class"] == "os-pkgs":
                require(result["Type"] == "ubuntu" and "ubuntu" not in types)
            else:
                require(result["Type"] in ("dotnet-core", "nuget"))
            types.add(result["Type"])
        secrets = result.get("Secrets", [])
        findings = result.get("Vulnerabilities", [])
        require(result["Class"] != "secret" or secrets)
        if secrets:
            decisions.append({"decision": "block-secret", "count": len(secrets)})
        for v in findings:
            require(all(string(v[k]) for k in ("VulnerabilityID", "PkgName", "InstalledVersion", "Severity")))
            require(packages[v["PkgID"]] == (v["PkgName"], v["InstalledVersion"]))
            record = dict(image=image, manifest=pin, target=result["Target"], package=v["PkgName"],
                          installed=v["InstalledVersion"], fixed=v.get("FixedVersion", ""))
            require(isinstance(record["fixed"], str))
            scope = key(record, arch, v["VulnerabilityID"])
            decision = disposition(v, scope, exceptions, unavailable)
            if decision == "approved":
                pending.discard(scope)
            if scope in unavailable and decision != "block-indeterminate":
                record["availability"] = "reviewed-unavailable"
            elif record["fixed"]:
                record["availability"] = "published-fix-requires-review-or-remediation"
            decisions.append(dict(record, cve=v["VulnerabilityID"], severity=v["Severity"], decision=decision))
    require({"ubuntu", "dotnet-core"} <= types)
    require(image != "sdk-build" or "nuget" in types)
    if pending:
        decisions.append({"decision": "block-mismatched-exception"})
    return decisions


def check_execution(status, log, sbom_log, db, report):
    require(status == "0 0")
    require(type(db["Version"]) is int and db["Version"] == 2)
    timestamp = re.sub(r"\.\d+Z$", "Z", db["UpdatedAt"])
    updated = datetime.fromisoformat(timestamp.replace("Z", "+00:00"))
    require(updated.tzinfo and updated.year > 2000)
    # Trivy omits empty finding arrays. Reconcile the inventory with both runs
    # before treating omitted fields as evidence of a clean scan.
    results = report["Results"]
    os_result, = [r for r in results if r["Class"] == "os-pkgs"]
    languages = [r for r in results if r["Class"] == "lang-pkgs"]
    for evidence in (log, sbom_log):
        require(not re.search(r"\b(?:ERROR|FATAL|WARN)\b|(?:database|advisory|vulndb).*?(?:unavailable|failed)",
                              evidence, re.I))
        require(re.search(r'Detected OS\s+family="ubuntu"', evidence))
        counts = re.findall(r"Number of language-specific files\s+num=(\d+)\b", evidence)
        require(counts == [str(len(languages))])
    counts = re.findall(r"\[ubuntu\] Detecting vulnerabilities[^\n]*?pkg_num=(\d+)\b", log)
    require(counts == [str(len(os_result["Packages"]))])
    for marker in ("[vuln] Vulnerability scanning is enabled", "[secret] Secret scanning is enabled"):
        require(marker in log)
    for result in languages:
        require(f'[{result["Type"]}] Detecting vulnerabilities' in log)


def check_sbom(sbom, image):
    require(sbom["bomFormat"] == "CycloneDX" and string(sbom["specVersion"]))
    require(sbom["metadata"]["component"]["name"] == f"/scan/als-{image}-image.tar")
    require(isinstance(sbom["components"], list) and sbom["components"])
    require(all(string(c["name"]) and string(c["type"]) for c in sbom["components"]))


def retain(report, destination, original):
    redacted = False
    check_structure(report)
    for result in report["Results"]:
        for secret in result.get("Secrets", []):
            require(isinstance(secret, dict))
            for field in list(secret):
                if field not in ("RuleID", "Category", "Severity", "Title", "StartLine", "EndLine", "Layer"):
                    del secret[field]
                    redacted = True
    if redacted:
        destination.write_text(json.dumps(report, indent=2) + "\n")
    else:
        destination.write_bytes(original)


def main(directory, arch, revision, policy_path=Path("tools/container_policy.json")):
    failed = False
    for image in IMAGES:
        prefix = directory / f"als-{arch}-{image}"
        path = Path(f"{prefix}-scan.json")
        stage = "report"
        try:
            original = Path(f"{path}.private").read_bytes()
            report = parse(original)
            retain(report, path, original)
            stage = "execution-or-advisories"
            database = directory / "trivy-cache/db"
            with (database / "trivy.db").open("rb") as stream:
                require(stream.read(1))
            check_execution(Path(f"{path}.status").read_text().strip(),
                            Path(f"{path}-scan.stderr.log").read_text(),
                            Path(f"{path}-sbom.stderr.log").read_text(),
                            read(database / "metadata.json"), report)
            stage = "sbom"
            check_sbom(read(Path(f"{prefix}.cdx.json")), image)
            stage = "policy"
            pins = manifests()
            policy = rules(read(policy_path), pins, datetime.now(timezone.utc).date())
            stage = "report"
            decisions = evaluate(report, image, arch, pins[image], revision, policy)
        except (ValueError, KeyError, TypeError, AttributeError, OSError, RecursionError):
            decisions = [{"decision": f"block-invalid-{stage}"}]
        Path(f"{prefix}-policy.json").write_text(json.dumps(decisions, indent=2) + "\n")
        blocked = sum(d["decision"].startswith("block") for d in decisions)
        print(f"{arch} {image} — {len(decisions)} decisions, {blocked} blocking")
        failed |= bool(blocked)
    return int(failed)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("arch", choices=ARCHES)
    parser.add_argument("revision")
    args = parser.parse_args()
    sys.exit(main(args.directory, args.arch, args.revision))
