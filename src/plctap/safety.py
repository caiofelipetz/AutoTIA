# MIT License
#
# Copyright (c) 2026 plctap contributors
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

"""安全闸门与审计日志 (ARCHITECTURE.md D5)。

- allow_write=False 时写类工具在注册层即不存在 (server.py 控制), 本模块
  负责开启后的审计落地。
- 审计日志不可关 (HANDOFF 红线 2): 所有写/发送动作必须逐条记录。
"""

from __future__ import annotations

import json
import time
from pathlib import Path


class AuditLog:
    """JSONL 追加写审计日志。目录不存在自动创建 (HANDOFF 第 4 节)。"""

    def __init__(self, path: Path) -> None:
        self.path = path
        path.parent.mkdir(parents=True, exist_ok=True)

    def record(
        self,
        tool: str,
        target: str,
        frame_hex: str,
        caller: str = "mcp",
    ) -> None:
        """逐条追加一行 JSON。写入失败不应中断主流程, 但要留痕到 stderr。

        注: 审计条目只含帧 hex 与目标标识, 不含业务数据 (secrets.md 红线)。
        """
        entry = {
            "ts": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
            "tool": tool,
            "target": target,
            "frame_hex": frame_hex,
            "caller": caller,
        }
        line = json.dumps(entry, ensure_ascii=False)
        try:
            with self.path.open("a", encoding="utf-8") as f:
                f.write(line + "\n")
        except OSError:
            # 审计写入失败不阻断工具调用, 但必须在服务端可观测
            import sys

            print(f"plctap: audit log write failed: {self.path}", file=sys.stderr)


class WriteGuard:
    """Fail-closed whitelist & confirmation guard for online PLC writes."""

    def __init__(self, config: "PlctapConfig", audit: AuditLog) -> None:
        self.config = config
        self.audit = audit

    def check(
        self,
        protocol: str,
        host: str,
        port: int,
        address: int | str,
        *,
        confirm: bool = False,
        options: dict | None = None,
        tool: str = "plc_write",
    ) -> None:
        target_str = f"{protocol}://{host}:{port}"
        if self.config.require_write_confirm and not confirm:
            self.audit.record(tool=tool, target=target_str, frame_hex="DENIED:confirm_required")
            raise PermissionError(
                "Online write rejected: confirm=True is required when PLCTAP_REQUIRE_WRITE_CONFIRM is enabled."
            )

        rules = self.config.write_allowlist
        if rules is None:
            return
        if len(rules) == 0:
            self.audit.record(tool=tool, target=target_str, frame_hex="DENIED:empty_allowlist")
            raise PermissionError("Online write rejected: PLCTAP_WRITE_ALLOWLIST is empty (fail-closed).")

        opts = options or {}
        for rule in rules:
            if self._matches(rule, protocol, host, port, address, opts):
                return

        self.audit.record(
            tool=tool,
            target=target_str,
            frame_hex=f"DENIED:not_in_allowlist:{address}",
        )
        raise PermissionError(
            f"Online write rejected: target {target_str} address={address!r} is not in PLCTAP_WRITE_ALLOWLIST."
        )

    @staticmethod
    def _matches(
        rule: dict,
        protocol: str,
        host: str,
        port: int,
        address: int | str,
        options: dict,
    ) -> bool:
        if "protocol" in rule and str(rule["protocol"]).lower() != protocol.lower():
            return False
        if "host" in rule and str(rule["host"]) != host:
            return False
        if "port" in rule and int(rule["port"]) != int(port):
            return False
        if "areas" in rule:
            area = str(options.get("area", "")).upper()
            allowed_areas = {str(a).upper() for a in rule["areas"]}
            if area not in allowed_areas:
                return False
        if "db_numbers" in rule:
            db_num = options.get("db_number")
            if db_num is None or int(db_num) not in {int(d) for d in rule["db_numbers"]}:
                return False
        if "node_prefixes" in rule:
            addr_str = str(address)
            if not any(addr_str.startswith(str(pfx)) for pfx in rule["node_prefixes"]):
                return False
        if "addresses" in rule:
            if str(address) not in {str(a) for a in rule["addresses"]}:
                return False
        return True
