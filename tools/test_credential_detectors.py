"""Synthetic negative and positive controls for the credential probe."""
import json
import unittest
from urllib.parse import quote

from credential_otlp import inspect
from test_credentials import APP, PASSKEY, TOKEN, USER, check


def field(number, content):
    # These controls use small length-delimited protobuf fields.
    assert len(content) < 128
    return bytes([number * 8 + 2, len(content)]) + content


def export(span, resource=b""):
    return field(1, field(1, resource) + field(2, field(2, span)))


class DetectorTests(unittest.TestCase):
    def test_serializations(self):
        for secret in (APP, PASSKEY, TOKEN, USER):
            for value in (secret, quote(secret, safe=""), json.dumps(secret),
                          json.dumps(json.dumps(secret)), quote(json.dumps(secret), safe="")):
                for key in ("Properties", "RenderedMessage", "Exception"):
                    with self.subTest(key=key), self.assertRaisesRegex(ValueError, "Credential exposure"):
                        check(json.dumps({key: value}).encode(), "log")

    def test_otlp_fields(self):
        secret = APP.encode()
        attribute = field(1, b"key") + field(2, field(1, secret))
        clean = field(5, b"control")
        self.assertEqual(inspect(export(clean), check), {b"control"})
        for payload in (export(field(5, secret)), export(clean + field(9, attribute)),
                        export(clean + field(11, field(2, secret))),
                        export(clean + field(11, field(3, attribute))),
                        export(clean + field(15, field(2, secret))),
                        export(clean, field(1, attribute))):
            with self.assertRaisesRegex(ValueError, "Credential exposure"):
                inspect(payload, check)

    def test_uninspectable_payload(self):
        for payload in (b"", b"\x0a\x08x", field(2, b"unknown")):
            with self.assertRaises(ValueError):
                inspect(payload, check)


if __name__ == "__main__":
    unittest.main()
