import contextlib
import io
import json
import unittest
from unittest.mock import patch

import privacy_check as check


class PrivacyTests(unittest.TestCase):
    def test_examples_and_protocol_defaults(self):
        examples = "127.0.0.1 ::1 localhost 0.0.0.0 :: 192.0.2.5 198.51.100.1 203.0.113.1 2001:db8::1"
        self.assertEqual([], list(check.scan("example.md", examples.encode())))
        self.assertEqual([], list(check.scan("config.json", b'{"TokenFile":"/run/secrets/example"}')))

    def test_synthetic_rejections(self):
        cases = [
            ".".join(["10", "252", "249", "247"]) + "/24",
            ".".join(["99", "98", "97", "96"]),
            "fd00" + ":" * 2 + "42",
            ":".join(["02", "34", "56", "78", "9a", "bc"]),
            "test-device" + ".internal",
            "fixture" + "@example.test",
            "/home/" + "sample-user/file",
            "Latitude=" + "12.345",
            "serial=" + "dummy1234",
            "ssh " + "tester@example.invalid",
            "PASSKEY=" + "x" * 32,
            "-----BEGIN " + "OPENSSH PRIVATE KEY-----",
            json.dumps({"Bucket": "fixture-private"}),
            json.dumps({"Pass" + "word": "dummy"}),
            json.dumps({"uid": "sample-uid"}),
            "12345678" + "-1234-5678-9abc-123456789abc",
        ]
        for i, text in enumerate(cases):
            with self.subTest(case=i):
                self.assertTrue(list(check.scan("grafana/test.json", text.encode())))

    def test_binary_requires_review(self):
        self.assertEqual([(0, "binary review")], list(check.scan("asset.ico", b"\0icon")))

    def test_reject_capture_and_key(self):
        self.assertTrue(list(check.scan("observations.jsonl", b'{"headers":[]}')))
        self.assertTrue(list(check.scan("private.pem", b"")))

    def test_index_redaction(self):
        secret = "x" * 32
        entries = b"100644 abc 0\tprivate-file.md\0"
        with patch.object(check, "git", side_effect=[entries, ("token=" + secret).encode()]), \
                patch("sys.argv", ["check", "--staged"]), contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(1, check.main())
        self.assertNotIn(secret, out.getvalue())
        self.assertNotIn("private-file", out.getvalue())


if __name__ == "__main__":
    unittest.main()
