#!/usr/bin/env python3
"""Capture sanitized local weather HTTP requests. No ALS or external packages."""
import argparse
import hashlib
import hmac
import ipaddress
import json
import os
import re
import secrets
import sys
import threading
import time
from collections import Counter
from datetime import datetime, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import quote, unquote_plus

PATH = "/api/ambientweather/metrics"
LIMIT = 65536
KEY = secrets.token_bytes(32)  # Not written to disk. Equality is per process.
PRIVATE = [ipaddress.ip_network(x) for x in
           ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "127.0.0.0/8")]
SENSITIVE = re.compile(
    r"pass|key|secret|token|auth|cookie|mac|serial|uuid|guid|address|email|"
    r"user|ssid|network|location|latitude|longitude|stationid|device|"
    r"^id|id$|^ip|^sn$|^station$|^stationnumber$|^address|^sensorid|^lat$|^lon[g]?$|phone|signature|credential|client|hostname")
FIELD = re.compile(r"[a-zA-Z][a-zA-Z0-9_.-]{0,47}")
NUMBER = re.compile(r"[+-]?(?:[0-9]{1,8}(?:\.[0-9]{0,10})?|\.[0-9]{1,10})(?:[Ee][+-]?[0-9]{1,3})?")
DATE = re.compile(r"(?:[0-9]{10}|[0-9]{13}|[0-9]{4}-[0-9]{2}-[0-9]{2}(?:[T ][0-9:]{5,8}(?:\.[0-9]+)?(?:Z|[+-][0-9:]{5})?)?)")
MEDIA = re.compile(r"(?:application/(?:x-www-form-urlencoded|json)|text/plain)(?:;\s*charset=(?:utf-8|us-ascii))?", re.I)


def alias(value):
    return "REDACTED_" + hmac.new(KEY, value.encode(), hashlib.sha256).hexdigest()[:16]


def name(raw):
    return raw if FIELD.fullmatch(raw) and not re.search(r"[a-f0-9]{12}", raw, re.I) else alias(raw)


def clean(field, value):
    if not value:
        return value
    key = re.sub("[^a-z0-9]", "", field.lower())
    if SENSITIVE.search(key) or field.startswith("REDACTED_"):
        return alias(value)
    if key in ("dateutc", "date", "lightningtime", "timestamp") and DATE.fullmatch(value):
        return value
    # Retain numeric readings for new sensor names, but mask ambiguous long IDs.
    if NUMBER.fullmatch(value.strip(" ")) or value.lower() in ("nan", "null", "inf", "true", "false", "auto", "--"):
        return value
    if key in ("stationtype", "model") and re.fullmatch(r"WS-?[0-9]{4}[A-Z]?", value, re.I):
        return value
    return alias(value)


def form(raw):
    """Retain order, raw spelling, bare fields, duplicates and encoded values."""
    pairs, parts = [], []
    for item in raw.split("&") if raw else []:
        k, eq, v = item.partition("=")
        field = name(unquote_plus(k)) if eq else (alias(k) if k else "")
        val = unquote_plus(v)
        safe = clean(field, val)
        pairs.append([field, safe])
        parts.append((field if field.startswith("REDACTED_") else k) + eq +
                     (v if safe == val else quote(safe)))
    return pairs, "&".join(parts)


class ObjectPairs(list):
    pass


def json_body(text):
    # Preserve numeric spelling and duplicate object members without float conversion.
    class Numeric(str):
        pass

    def encode(obj, field=""):
        if isinstance(obj, ObjectPairs):
            items = []
            for k, v in obj:
                key = name(k)
                items.append(json.dumps(key) + ":" + encode(v, key))
            return "{" + ",".join(items) + "}"
        if isinstance(obj, list):
            return "[" + ",".join(encode(v, field) for v in obj) + "]"
        if isinstance(obj, str):
            safe = clean(field, obj)
            if isinstance(obj, Numeric) and safe == obj:
                return str(obj)
            return json.dumps(safe)
        return json.dumps(obj)

    obj = json.loads(text, object_pairs_hook=ObjectPairs, parse_float=Numeric,
                     parse_int=Numeric, parse_constant=Numeric)
    return encode(obj), [name(k) for k, _ in obj] if isinstance(obj, ObjectPairs) else []


def sanitize_body(data, media):
    if not data:
        return "", [], []
    text = data.decode("utf-8", "replace")
    if media == "application/json" or text.lstrip().startswith(("{", "[")):
        try:
            body, fields = json_body(text)
            return body, [], fields
        except (ValueError, RecursionError):
            return alias(text), [], []
    if media == "application/x-www-form-urlencoded" or (
            media in ("", "text/plain") and "=" in text and "\n" not in text):
        pairs, body = form(text)
        return body, pairs, [k for k, _ in pairs]
    return alias(text), [], []


def header(k, v):
    if k.lower() == "content-type" and MEDIA.fullmatch(v):
        return v
    if k.lower() == "content-length" and re.fullmatch(r"[0-9]{1,6}", v):
        return v
    if k.lower() == "connection" and v.lower() in ("close", "keep-alive"):
        return v
    return alias(v) if v else ""


class Stream:
    def __init__(self, directory, label):
        self.label = label
        self.file = (directory / (label + ".jsonl")).open("x", encoding="utf8")
        self.previous = None
        self.count = 0
        self.fields = Counter()

    def record(self, event, now, fields):
        event["interval_seconds"] = None if self.previous is None else round(now - self.previous, 6)
        event["stream"] = self.label
        event["sequence"] = self.count + 1
        self.file.write(json.dumps(event, ensure_ascii=True, allow_nan=False) + "\n")
        self.file.flush()
        self.previous = now
        self.count += 1
        self.fields.update(set(fields))
        print(json.dumps(dict(stream=self.label, count=self.count, utc=event["utc"],
                              interval_seconds=event["interval_seconds"],
                              fields=dict(self.fields.most_common(200)))), flush=True)


class Server(ThreadingHTTPServer):
    request_queue_size = 16
    slots = threading.BoundedSemaphore(12)
    lock = threading.Lock()

    def verify_request(self, sock, addr):
        return any(ipaddress.ip_address(addr[0]) in net for net in self.networks)

    def process_request(self, sock, addr):
        if self.slots.acquire(False):
            super().process_request(sock, addr)
        else:
            self.shutdown_request(sock)

    def process_request_thread(self, sock, addr):
        try:
            super().process_request_thread(sock, addr)
        finally:
            self.slots.release()

    def handle_error(self, request, client_address):
        print("Request processing error", file=sys.stderr, flush=True)


class Handler(BaseHTTPRequestHandler):
    timeout = 10

    def log_message(self, *args):
        pass  # Default logging would include the unredacted request target.

    def send_error(self, code, *args, **kwargs):
        self.reply(code)

    def reply(self, code):
        self.close_connection = True
        self.send_response_only(code)
        self.send_header("Content-Length", "0")
        self.send_header("Connection", "close")
        self.end_headers()

    def do_GET(self):
        path, sep, raw = self.path.partition("?")
        if path not in (PATH, PATH + "/"):
            return self.reply(404)
        if self.headers.get("Transfer-Encoding"):
            return self.reply(501)
        lengths = self.headers.get_all("Content-Length", ["0"])
        if len(lengths) != 1 or not re.fullmatch("[0-9]{1,10}", lengths[0]):
            return self.reply(400)
        size = int(lengths[0])
        if size > LIMIT:
            return self.reply(413)
        if self.headers.get("Expect", "").lower() == "100-continue":
            self.send_response_only(100)
            self.end_headers()
        data = self.rfile.read(size)
        if len(data) != size:
            return self.reply(400)
        # Arrival is the time a complete HTTP request is available for capture.
        with self.server.lock:
            now = time.monotonic()
            utc = datetime.now(timezone.utc).isoformat().replace("+00:00", "Z")
            target = "synthetic" if self.headers.get("X-ALS-Synthetic") == "1" else "observations"
            pairs, query = form(raw)
            body, body_pairs, fields = sanitize_body(
                data, self.headers.get_content_type() if "Content-Type" in self.headers else "")
            event = dict(utc=utc, method=self.command, path=path, query_present=bool(sep),
                         query=query, parameters=pairs, body=body, body_parameters=body_pairs,
                         headers=[[name(k), header(k, v)] for k, v in self.headers.raw_items()])
            self.server.streams[target].record(event, now, fields + [k for k, _ in pairs])
        self.reply(200)

    do_POST = do_GET


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8080)
    parser.add_argument("--allow", action="append", default=["127.0.0.1/32"])
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    nets = [ipaddress.IPv4Network(n) for n in args.allow]
    if not all(any(n.subnet_of(p) for p in PRIVATE) for n in nets):
        parser.error("Only private IPv4 or loopback sources allowed")
    os.umask(0o077)
    with Server(("0.0.0.0", args.port), Handler) as server:
        server.networks = nets
        args.output.mkdir(parents=True, exist_ok=True)
        server.streams = {k: Stream(args.output, k) for k in ("observations", "synthetic")}
        print(f"Ready pid={os.getpid()} port={server.server_port} observations=0 synthetic=0", flush=True)
        server.serve_forever()


if __name__ == "__main__":
    main()
