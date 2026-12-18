# MIT License
#
# Copyright (c) 2026 Łukasz Czarnacki
#
# Permission is hereby granted, free of charge, to any person obtaining a copy
# of this software and associated documentation files (the "Software"), to deal
# in the Software without restriction, including without limitation the rights
# to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
# copies of the Software, and to permit persons to whom the Software is
# furnished to do so, subject to the following conditions:
#
# The above copyright notice and this permission notice shall be included in all
# copies or substantial portions of the Software.
#
# THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
# IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
# FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
# AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
# LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
# OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
# SOFTWARE.

"""Zero-dependency MCP stdio server wrapping simaticml-decoder."""

from __future__ import annotations

import json
import sys
from pathlib import Path
from typing import Any

from simaticml_decoder.address_audit import find_address_conflicts
from simaticml_decoder.emit import emit_scl, emit_sidecar
from simaticml_decoder.fold import fold_block
from simaticml_decoder.input_policy import ProjectLimits
from simaticml_decoder.parse import parse_file
from simaticml_decoder.project import index_simaticml_project

_TOOLS = [
    {
        "name": "decode_simaticml_block",
        "description": "Decode an exported TIA Portal SimaticML LAD/FBD/SCL block XML into readable SCL and/or JSON sidecar.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "xml_path": {"type": "string", "description": "Path to exported SimaticML block XML"},
                "output_format": {"type": "string", "enum": ["scl", "json", "both"], "default": "both"},
            },
            "required": ["xml_path"],
        },
    },
    {
        "name": "index_simaticml_export",
        "description": "Index an exported SimaticML project folder into a structured manifest (blocks, calls, UDTs).",
        "inputSchema": {
            "type": "object",
            "properties": {
                "root_dir": {"type": "string", "description": "Root directory of exported SimaticML XMLs"},
                "max_files": {"type": "integer", "default": 500},
            },
            "required": ["root_dir"],
        },
    },
    {
        "name": "audit_address_conflicts",
        "description": "Detect overlapping %I/%Q/%M addresses (bit vs byte/word/dword) in a list of {name, address} entries.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "tags": {
                    "type": "array",
                    "items": {"type": "object"},
                    "description": "List of {name, address} objects",
                }
            },
            "required": ["tags"],
        },
    },
]


def decode_simaticml_block(xml_path: str, output_format: str = "both") -> dict[str, Any]:
    p = Path(xml_path)
    if not p.is_file():
        raise FileNotFoundError(f"XML file not found: {xml_path}")
    doc = parse_file(p)
    decoded = fold_block(doc)
    result: dict[str, Any] = {"block": p.stem}
    if output_format in ("scl", "both"):
        result["scl"] = emit_scl(decoded)
    if output_format in ("json", "both"):
        result["sidecar"] = emit_sidecar(decoded)
    return result


def index_simaticml_export(root_dir: str, max_files: int = 500) -> dict[str, Any]:
    root = Path(root_dir)
    if not root.is_dir():
        raise NotADirectoryError(f"Directory not found: {root_dir}")
    idx = index_simaticml_project(root, (), ProjectLimits(max_files=max_files))
    return idx.to_dict() if hasattr(idx, "to_dict") else json.loads(json.dumps(idx, default=str))


def _handle_request(req: dict[str, Any]) -> dict[str, Any] | None:
    req_id = req.get("id")
    method = req.get("method", "")
    params = req.get("params") or {}

    if method == "initialize":
        return {
            "jsonrpc": "2.0",
            "id": req_id,
            "result": {
                "protocolVersion": "2024-11-05",
                "capabilities": {"tools": {}},
                "serverInfo": {"name": "simaticml-decoder", "version": "0.1.0"},
            },
        }
    if method == "notifications/initialized":
        return None
    if method == "tools/list":
        return {"jsonrpc": "2.0", "id": req_id, "result": {"tools": _TOOLS}}
    if method == "tools/call":
        name = params.get("name")
        args = params.get("arguments") or {}
        try:
            if name == "decode_simaticml_block":
                out = decode_simaticml_block(args["xml_path"], args.get("output_format", "both"))
            elif name == "index_simaticml_export":
                out = index_simaticml_export(args["root_dir"], int(args.get("max_files", 500)))
            elif name == "audit_address_conflicts":
                out = find_address_conflicts(args["tags"])
            else:
                return {
                    "jsonrpc": "2.0",
                    "id": req_id,
                    "error": {"code": -32601, "message": f"Unknown tool: {name}"},
                }
            return {
                "jsonrpc": "2.0",
                "id": req_id,
                "result": {"content": [{"type": "text", "text": json.dumps(out, ensure_ascii=False)}]},
            }
        except Exception as ex:  # noqa: BLE001
            return {
                "jsonrpc": "2.0",
                "id": req_id,
                "result": {"isError": True, "content": [{"type": "text", "text": str(ex)}]},
            }
    if req_id is None:
        return None
    return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32601, "message": f"Method not found: {method}"}}


def main() -> None:
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        resp = _handle_request(json.loads(line))
        if resp is not None:
            sys.stdout.write(json.dumps(resp, ensure_ascii=False) + "\n")
            sys.stdout.flush()


if __name__ == "__main__":
    main()
