#!/usr/bin/env python3
"""Credential-free HTTPS sink for the hosted container regression."""

import argparse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import ssl
import threading


class Sink(BaseHTTPRequestHandler):
    def do_POST(self):
        length = int(self.headers.get("Content-Length", "0"))
        if length < 0 or length > 128 * 1024:
            self.send_error(413)
            return
        self.rfile.read(length)
        with self.server.counter_lock:
            self.server.counter += 1
            self.server.counter_file.write_text(f"{self.server.counter}\n", encoding="ascii")
        self.send_response(204)
        self.send_header("Content-Length", "0")
        self.end_headers()

    def log_message(self, _format, *args):
        return


class TlsHTTPServer(ThreadingHTTPServer):
    certificate_alerts = (
        "ALERT_UNKNOWN_CA",
        "ALERT_BAD_CERTIFICATE",
        "ALERT_CERTIFICATE_UNKNOWN",
        "ALERT_CERTIFICATE_EXPIRED",
        "ALERT_UNSUPPORTED_CERTIFICATE",
    )

    def __init__(self, address, handler, context, rejection_file, failure_file):
        self.context = context
        self.rejection_file = rejection_file
        self.failure_file = failure_file
        self.rejection_lock = threading.Lock()
        self.certificate_rejections = 0
        super().__init__(address, handler)

    def get_request(self):
        connection, address = super().get_request()
        try:
            return self.context.wrap_socket(connection, server_side=True), address
        except ssl.SSLError as error:
            reason = (error.reason or "").upper()
            with self.rejection_lock:
                failures = int(self.failure_file.read_text(encoding="ascii").strip() or "0") + 1
                self.failure_file.write_text(f"{failures}\n", encoding="ascii")
            if any(alert in reason for alert in self.certificate_alerts):
                with self.rejection_lock:
                    self.certificate_rejections += 1
                    self.rejection_file.write_text(f"{self.certificate_rejections}\n", encoding="ascii")
            connection.close()
            raise


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", required=True, type=int)
    parser.add_argument("--certificate", required=True, type=Path)
    parser.add_argument("--key", required=True, type=Path)
    parser.add_argument("--counter", required=True, type=Path)
    parser.add_argument("--certificate-rejections", required=True, type=Path)
    parser.add_argument("--tls-failures", required=True, type=Path)
    parser.add_argument("--ready", required=True, type=Path)
    args = parser.parse_args()

    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.load_cert_chain(args.certificate, args.key)
    server = TlsHTTPServer(("0.0.0.0", args.port), Sink, context, args.certificate_rejections, args.tls_failures)
    server.counter = 0
    server.counter_lock = threading.Lock()
    server.counter_file = args.counter
    server.counter_file.write_text("0\n", encoding="ascii")
    args.certificate_rejections.write_text("0\n", encoding="ascii")
    args.tls_failures.write_text("0\n", encoding="ascii")
    args.ready.write_text("ready\n", encoding="ascii")
    server.serve_forever(poll_interval=0.2)


if __name__ == "__main__":
    main()
