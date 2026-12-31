import io
import json
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import Mock, patch

from check_image import inspect
from check_tls import main, qualifies, rejection_metrics
from https_test_server import Sink


class ImageTests(unittest.TestCase):
    def check(self, *entries):
        stream = io.BytesIO()
        with tarfile.open(fileobj=stream, mode="w") as archive:
            for entry in entries:
                if isinstance(entry, tarfile.TarInfo):
                    archive.addfile(entry)
                    continue
                name, data = entry
                info = tarfile.TarInfo(name)
                info.size = len(data)
                archive.addfile(info, io.BytesIO(data))
        stream.seek(0)
        return inspect(stream, b"example")

    @staticmethod
    def member(path, kind, mode=0o644, target=""):
        item = tarfile.TarInfo(path)
        item.type, item.mode, item.linkname = kind, mode, target
        return item

    def test_dpkg_provenance(self):
        directories = ["etc/dpkg", "etc/dpkg/origins", "var/lib/dpkg"]
        files = ["etc/dpkg/origins/debian", "etc/dpkg/origins/ubuntu", "var/lib/dpkg/status"]
        entries = [self.member(n, tarfile.DIRTYPE, 0o755) for n in directories]
        entries.extend(self.member(n, tarfile.REGTYPE) for n in files)
        for target in ("ubuntu", "/etc/dpkg/origins/ubuntu"):
            default = self.member("etc/dpkg/origins/default", tarfile.SYMTYPE, 0o777, target)
            self.assertEqual([], self.check(*entries, default)[1])

    def test_dpkg_metadata_cannot_hide_tools(self):
        for item in (
            self.member("etc/dpkg", tarfile.REGTYPE),
            self.member("etc/dpkg/origins/debian", tarfile.DIRTYPE),
            self.member("etc/dpkg/origins/ubuntu", tarfile.REGTYPE, 0o755),
            self.member("etc/dpkg/origins/default", tarfile.REGTYPE),
            self.member("etc/dpkg/origins/default", tarfile.SYMTYPE, target="../../bin/tool"),
            self.member("var/lib/dpkg/status", tarfile.REGTYPE, 0o701),
            self.member("var/lib/dpkg/status", tarfile.LNKTYPE, target="app/api/Api"),
            self.member("var/lib/dpkg/extra", tarfile.REGTYPE, 0o755),
            self.member("opt/tools/dpkg", tarfile.REGTYPE, 0o755),
            self.member("opt/tools/dpkg-deb", tarfile.REGTYPE, 0o755),
            self.member("opt/tools/alias", tarfile.SYMTYPE, target="/usr/bin/dpkg"),
            self.member("opt/tools/alias", tarfile.SYMTYPE, target="../../bin/sh"),
        ):
            with self.subTest(path=item.name, target=item.linkname):
                self.assertEqual([item.name], self.check(item)[1])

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
               http_errors=0, transport_errors=0, broken_pipe_before_request=0)
    pipe = dict(eof, eof_before_request=0, broken_pipe_before_request=1)

    def test_only_initial_read_broken_pipe_is_classified(self):
        sink = object.__new__(Sink)
        sink.server = Mock()
        sink.rfile = Mock()
        sink.rfile.peek.side_effect = BrokenPipeError()
        sink.handle_one_request()
        sink.server.record.assert_called_once_with("broken_pipe_before_request")
        self.assertTrue(sink.close_connection)
        sink.server.reset_mock()
        sink.rfile.peek.side_effect = ConnectionResetError()
        with self.assertRaises(ConnectionResetError):
            sink.handle_one_request()
        sink.rfile.peek.side_effect = None
        sink.rfile.peek.return_value = b"P"
        sink.rfile.readline.side_effect = BrokenPipeError()
        with self.assertRaises(BrokenPipeError):
            sink.handle_one_request()
        sink.server.record.assert_not_called()

    def test_pipe_requires_complete_untrusted_evidence(self):
        self.assertTrue(qualifies("untrusted", self.pipe, 1))
        self.assertFalse(qualifies("trusted", self.pipe, 1))
        self.assertFalse(qualifies("untrusted", self.pipe, 2))
        for key in self.pipe:
            with self.subTest(key=key):
                self.assertFalse(qualifies("untrusted", dict(self.pipe, **{key: 1 - self.pipe[key]}), 1))
        generic = dict(self.pipe, broken_pipe_before_request=0, http_errors=1)
        self.assertFalse(qualifies("untrusted", generic, 1))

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

    def test_disconnect_requires_client_evidence(self):
        with tempfile.TemporaryDirectory() as directory, patch("sys.stdin", io.StringIO("")):
            baseline = Path(directory) / "before"
            snapshot = Path(directory) / "after"
            before = dict.fromkeys(self.eof, 0)
            before["requests"] = 1
            baseline.write_text(json.dumps(before))
            for case in (self.eof, self.pipe):
                snapshot.write_text(json.dumps(dict(case, requests=1)))
                self.assertEqual(main("untrusted", baseline, snapshot, "assert"), 1)
                metrics = "".join(f'als_influxdb_events_total{{event="{key}"}} {value}\n'
                                  for key, value in dict(attempt=1, failed=1, dropped=1,
                                                         accepted=0, retry=0, uncertain=0).items())
                with patch("sys.stdin", io.StringIO(metrics)):
                    self.assertEqual(main("untrusted", baseline, snapshot, "assert"), 0)


if __name__ == "__main__":
    unittest.main()
