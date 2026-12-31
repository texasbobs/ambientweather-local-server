import io
import json
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import patch

from check_image import inspect
from check_tls import main, qualifies, rejection_metrics


class ImageTests(unittest.TestCase):
    def check(self, *entries):
        stream = io.BytesIO()
        with tarfile.open(fileobj=stream, mode="w") as archive:
            for name, data in entries:
                info = tarfile.TarInfo(name)
                info.size = len(data)
                archive.addfile(info, io.BytesIO(data))
        stream.seek(0)
        return inspect(stream, b"example")

    def test_runtime(self):
        entries = ["app/api/Api", "etc/ssl/certs/ca-certificates.crt", "usr/share/dotnet",
                   "usr/share/dotnet/shared/Microsoft.NETCore.App/System.IO.Hashing.dll"]
        self.assertEqual(([], []), self.check(*[(name, b"x") for name in entries],
                                              ("app/configuration.local.json", b"example")))

    def test_prohibited(self):
        for name in ("bin/sh", "usr/bin/bash", "bin/dash", "bin/ash", "bin/busybox",
                     "usr/bin/apt-get", "usr/bin/dpkg", "sbin/apk", "bin/yum", "bin/dnf",
                     "app/api/Api.PDB", "app/.git/config", "app/.env", "app/AGENTS.md",
                     "app/code-review-report.md", "app/api/Api.csproj", "app/entrypoint.sh",
                     "usr/bin/pyroscope", "app/configuration.local.json"):
            with self.subTest(name=name):
                missing, forbidden = self.check((name, b"unexpected"))
                self.assertEqual([name], forbidden)
                self.assertEqual(["app/api/Api", "etc/ssl/certs/ca-certificates.crt"], missing)


class EvidenceTests(unittest.TestCase):
    eof = dict(accepted=1, attempts=1, matched_sni=1, finished=1, authenticated=1,
               failures=0, requests=0, http_started=0, alerts=0, eof_before_request=1,
               http_errors=0, transport_errors=0)

    def test_certificate_alerts(self):
        handshake = dict(self.eof, authenticated=0, failures=1, alerts=1, eof_before_request=0)
        self.assertTrue(qualifies("untrusted", handshake, 1))
        self.assertTrue(qualifies("untrusted", dict(self.eof, alerts=1, http_errors=1, eof_before_request=0), 1))
        self.assertFalse(qualifies("untrusted", dict(handshake, alerts=0), 1))

    def test_sink_evidence(self):
        self.assertTrue(qualifies("untrusted", self.eof, 1))
        for key in self.eof:
            with self.subTest(key=key):
                self.assertFalse(qualifies("untrusted", dict(self.eof, **{key: 1 - self.eof[key]}), 1))
        self.assertFalse(qualifies("untrusted", self.eof, 2))

    def test_writer_evidence(self):
        values = dict(attempt=1, failed=1, dropped=1, accepted=0, retry=0, uncertain=0)

        def check(events):
            return rejection_metrics(f'als_influxdb_events_total{{event="{key}"}} {value}'
                                     for key, value in events.items())

        self.assertTrue(check(values))
        self.assertFalse(check({}))
        for key in values:
            with self.subTest(key=key):
                self.assertFalse(check(dict(values, **{key: 1 - values[key]})))

    def test_eof_without_client_evidence_fails(self):
        with tempfile.TemporaryDirectory() as directory, patch("sys.stdin", io.StringIO("")):
            baseline = Path(directory) / "before"
            snapshot = Path(directory) / "after"
            before = dict.fromkeys(self.eof, 0)
            before["requests"] = 1
            baseline.write_text(json.dumps(before))
            snapshot.write_text(json.dumps(dict(self.eof, requests=1)))
            self.assertEqual(main("untrusted", baseline, snapshot, "assert"), 1)


if __name__ == "__main__":
    unittest.main()
