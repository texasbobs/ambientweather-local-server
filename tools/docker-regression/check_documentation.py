#!/usr/bin/env python3
"""Check opt-in API documentation and CORS behavior in a running ALS image."""

from dataclasses import dataclass
import http.client
import json
from pathlib import Path
import sys
from urllib.parse import urlsplit


@dataclass(frozen=True)
class Response:
    status: int
    headers: dict[str, str]
    body: bytes = b""


def has_cors_headers(response: Response) -> bool:
    return any(name.lower().startswith("access-control-") for name in response.headers)


def validate_openapi(response: Response) -> None:
    if response.status != 200:
        raise ValueError("OpenAPI document did not return HTTP 200")
    try:
        document = json.loads(response.body)
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        raise ValueError("OpenAPI document was not valid JSON") from error
    if not isinstance(document, dict) or not str(document.get("openapi", "")).startswith("3."):
        raise ValueError("OpenAPI document did not have the expected contract")
    paths = document.get("paths")
    if not isinstance(paths, dict) or "/api/ambientweather/metrics" not in paths:
        raise ValueError("OpenAPI document omitted the ingestion contract")


def validate_documentation(mode: str, responses: dict[tuple[str, str], Response]) -> None:
    status = responses[("GET", "/api/v1/status")]
    preflight = responses[("OPTIONS", "/api/v1/status")]
    if status.status != 200:
        raise ValueError("representative REST request did not return HTTP 200")
    if has_cors_headers(status) or has_cors_headers(preflight):
        raise ValueError("HTTP or preflight response included a CORS header")

    if mode == "default":
        for path in ("/swagger", "/swagger/index.html", "/swagger/v1/swagger.json"):
            if responses[("GET", path)].status != 404:
                raise ValueError("documentation route was exposed with default settings")
    elif mode == "openapi-only":
        validate_openapi(responses[("GET", "/swagger/v1/swagger.json")])
        for path in ("/swagger", "/swagger/index.html"):
            if responses[("GET", path)].status != 404:
                raise ValueError("Swagger UI was exposed when only OpenAPI was enabled")
    elif mode == "enabled":
        validate_openapi(responses[("GET", "/swagger/v1/swagger.json")])
        ui = responses[("GET", "/swagger/index.html")]
        content_type = next((value for name, value in ui.headers.items()
                             if name.lower() == "content-type"), "")
        if ui.status != 200 or "text/html" not in content_type.lower() \
                or b"swagger-ui" not in ui.body.lower():
            raise ValueError("Swagger UI did not return the expected HTML")
    else:
        raise ValueError("unknown documentation mode")


def validate_invalid_startup(exit_code: int, diagnostic: str) -> None:
    expected = "Documentation:SwaggerUIEnabled requires Documentation:OpenApiEnabled."
    if exit_code == 0 or "ALS host failed." not in diagnostic or expected not in diagnostic:
        raise ValueError("invalid documentation configuration did not fail with the expected diagnostic")
    if "PRIVATE_SENTINEL" in diagnostic or "ApplicationKey" in diagnostic or "UserApiKey" in diagnostic:
        raise ValueError("startup diagnostic exposed a configuration value or credential name")


def request(port: int, method: str, path: str, headers: dict[str, str] | None = None) -> Response:
    connection = http.client.HTTPConnection("127.0.0.1", port, timeout=4)
    try:
        connection.request(method, path, headers=headers or {})
        response = connection.getresponse()
        return Response(response.status, dict(response.getheaders()), response.read())
    finally:
        connection.close()


def check_running(mode: str, port: int) -> None:
    responses: dict[tuple[str, str], Response] = {}
    origin = {"Origin": "https://untrusted.invalid"}
    responses[("GET", "/api/v1/status")] = request(port, "GET", "/api/v1/status", origin)
    responses[("OPTIONS", "/api/v1/status")] = request(
        port, "OPTIONS", "/api/v1/status", {
            **origin,
            "Access-Control-Request-Method": "GET",
            "Access-Control-Request-Headers": "content-type",
        })

    paths = ("/swagger", "/swagger/index.html", "/swagger/v1/swagger.json")
    if mode in ("default", "openapi-only", "enabled"):
        for path in paths:
            responses[("GET", path)] = request(port, "GET", path)
    validate_documentation(mode, responses)


def main(arguments: list[str]) -> int:
    if len(arguments) == 3 and arguments[0] == "invalid":
        try:
            validate_invalid_startup(int(arguments[1]), Path(arguments[2]).read_text(encoding="utf-8"))
        except (OSError, ValueError):
            print("FAIL: invalid documentation configuration diagnostic was not sanitized")
            return 1
        print("PASS: invalid documentation configuration failed with a sanitized diagnostic")
        return 0

    if len(arguments) != 2 or arguments[0] not in ("default", "openapi-only", "enabled"):
        print("Usage: check_documentation.py <default|openapi-only|enabled> http://127.0.0.1:<port>",
              file=sys.stderr)
        return 2
    parsed = urlsplit(arguments[1])
    if parsed.scheme != "http" or parsed.hostname != "127.0.0.1" or not parsed.port \
            or parsed.path or parsed.query or parsed.fragment:
        print("FAIL: documentation checks require a mapped loopback HTTP port")
        return 1
    try:
        check_running(arguments[0], parsed.port)
    except (OSError, http.client.HTTPException, ValueError, KeyError, TypeError):
        print(f"FAIL: {arguments[0]} documentation or CORS checks did not pass")
        return 1
    print(f"PASS: {arguments[0]} documentation routes and CORS checks")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
