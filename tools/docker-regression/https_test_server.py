#!/usr/bin/env python3
"""Credential-free HTTPS sink for the hosted container regression."""

import argparse
import json
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import ssl
import threading


class Sink(BaseHTTPRequestHandler):
    def parse_request(self):
        self.server.record("http_started")
        return super().parse_request()

    def handle_one_request(self):
        # Only the first buffered read can establish that no request bytes
        # arrived. Later failures must stay on the ordinary HTTP error path.
        try:
            first_bytes = self.rfile.peek(1)
        except BrokenPipeError:
            self.server.record("broken_pipe_before_request")
            self.close_connection = True
            return
        if not first_bytes:
            self.server.record("eof_before_request")
            self.close_connection = True
            return
        super().handle_one_request()

    def do_POST(self):
        length = int(self.headers.get("Content-Length", "0"))
        if length < 0 or length > 128 * 1024:
            self.send_error(413)
            return
        self.rfile.read(length)
        self.server.record("requests")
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

    def __init__(self, address, handler, context, snapshot, hostname):
        self.context = context
        self.snapshot = snapshot
        self.lock = threading.Lock()
        self.counts = dict.fromkeys(("accepted", "attempts", "authenticated", "failures",
                                     "matched_sni", "http_started", "finished",
                                     "alerts", "requests", "eof_before_request",
                                     "broken_pipe_before_request",
                                     "http_errors", "transport_errors"), 0)
        self.record()
        def observe_name(connection, name, ssl_context):
            if name == hostname:
                self.record("matched_sni")

        context.sni_callback = observe_name
        super().__init__(address, handler)

    def record(self, *events):
        # Publish a coherent snapshot even when handlers finish concurrently.
        with self.lock:
            for event in events:
                self.counts[event] += 1
            temporary = self.snapshot.with_suffix(".tmp")
            temporary.write_text(json.dumps(self.counts), encoding="ascii")
            temporary.replace(self.snapshot)

    def get_request(self):
        connection, address = super().get_request()
        self.record("accepted")
        return connection, address

    def finish_request(self, connection, address):
        connection.settimeout(10)
        phase = "wrap"
        try:
            with self.context.wrap_socket(connection, server_side=True,
                                          do_handshake_on_connect=False) as tls:
                phase = "handshake"
                self.record("attempts")
                tls.do_handshake()
                phase = "http"
                self.record("authenticated")
                print(f"authenticated protocol={tls.version()}", flush=True)
                super().finish_request(tls, address)
        except OSError as error:
            reason = getattr(error, "reason", None) or "unavailable"
            certificate = any(alert in reason for alert in self.certificate_alerts)
            if phase == "handshake" and isinstance(error, ssl.SSLError):
                event = "failures"
            else:
                event = "http_errors" if phase == "http" else "transport_errors"
            if certificate:
                self.record(event, "alerts")
            else:
                self.record(event)
            print(f"phase={phase} error={type(error).__name__} reason={reason}", flush=True)
        finally:
            self.record("finished")

    def handle_error(self, request, client_address):
        # Avoid the default traceback, which includes peer addresses.
        self.record("transport_errors")
        print("unexpected sink error", flush=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", required=True, type=int)
    parser.add_argument("--hostname", required=True)
    parser.add_argument("--certificate", required=True, type=Path)
    parser.add_argument("--key", required=True, type=Path)
    parser.add_argument("--snapshot", required=True, type=Path)
    parser.add_argument("--ready", required=True, type=Path)
    args = parser.parse_args()

    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.load_cert_chain(args.certificate, args.key)
    server = TlsHTTPServer(("0.0.0.0", args.port), Sink, context, args.snapshot, args.hostname)
    args.ready.write_text("ready\n", encoding="ascii")
    server.serve_forever(poll_interval=0.2)


if __name__ == "__main__":
    main()
