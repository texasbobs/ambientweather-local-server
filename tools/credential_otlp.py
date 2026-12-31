"""Inspect the OTLP HTTP/protobuf trace schema emitted by the ALS exporter.

Descriptors are indexed by protobuf field number. Unknown fields and unexpected
wire types fail qualification so an exporter upgrade requires an explicit review.
"""
from io import BytesIO

SCHEMA = {
    "export": ["resource_spans"],
    "resource_spans": ["resource", "scope_spans", "text"],
    "resource": ["attribute", "uint"],
    "scope_spans": ["scope", "span", "text"],
    "scope": ["text", "text", "attribute", "uint"],
    "span": ["bytes", "bytes", "text", "bytes", "name", "uint", "fixed64", "fixed64",
             "attribute", "uint", "event", "uint", "link", "uint", "status", "fixed32"],
    "event": ["fixed64", "text", "attribute", "uint"],
    "link": ["bytes", "bytes", "text", "attribute", "uint", "fixed32"],
    "status": [None, "text", "uint"],
    "attribute": ["text", "value"],
    "value": ["text", "uint", "uint", "fixed64", "array", "map", "bytes"],
    "array": ["value"],
    "map": ["attribute"],
}


def take(stream, size):
    if size > len(stream.getbuffer()) - stream.tell():
        raise ValueError("truncated OTLP field")
    return stream.read(size)


def varint(stream):
    value = 0
    for shift in range(0, 70, 7):
        byte = take(stream, 1)[0]
        value |= (byte & 127) << shift
        if byte < 128 and value < 1 << 64:
            return value
    raise ValueError("invalid OTLP varint")


def inspect(payload, check):
    names = set()

    def visit(message, data):
        stream = BytesIO(data)
        while stream.tell() < len(data):
            tag = varint(stream)
            field, wire = divmod(tag, 8)
            schema = SCHEMA[message]
            if not 1 <= field <= len(schema) or not (kind := schema[field - 1]):
                raise ValueError("unsupported OTLP field")
            if wire != {"uint": 0, "fixed64": 1, "fixed32": 5}.get(kind, 2):
                raise ValueError("unexpected OTLP wire type")
            if wire == 0:
                varint(stream)
            elif wire in (1, 5):
                take(stream, 8 if wire == 1 else 4)
            else:
                content = take(stream, varint(stream))
                if kind in ("text", "name", "bytes"):
                    if kind != "bytes":
                        content.decode("utf-8", "strict")
                    check(content, "OTLP " + message)
                    if kind == "name":
                        names.add(content)
                else:
                    visit(kind, content)

    visit("export", payload)
    if not names:
        raise ValueError("OTLP export contained no named spans")
    return names
