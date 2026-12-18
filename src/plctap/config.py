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

"""运行配置 (ARCHITECTURE.md 第 7 节)。

配置来源: 环境变量 (PLCTAP_*)。
理由: MCP stdio server 由客户端拉起 (claude_desktop_config.json 的 env 段 /
Codex config.toml 的 [mcp_servers.plctap].env), 环境变量是两个客户端都原生
支持的配置通道; 独立 TOML 文件还需约定查找路径与优先级, M1 阶段不引入。
"""

from __future__ import annotations

import json
import os
from dataclasses import dataclass
from pathlib import Path
from typing import Any

_TRUE = {"1", "true", "yes", "on"}

_DEFAULT_AUDIT_LOG = Path.home() / ".plctap" / "audit.jsonl"


def _parse_allowlist(raw: str | None) -> tuple[dict[str, Any], ...] | None:
    """Parse PLCTAP_WRITE_ALLOWLIST from inline JSON array or a JSON file path."""
    if raw is None or not raw.strip():
        return None
    text = raw.strip()
    if not text.startswith("["):
        p = Path(text)
        if not p.exists():
            raise ValueError(f"PLCTAP_WRITE_ALLOWLIST file not found: {p}")
        text = p.read_text(encoding="utf-8")
    data = json.loads(text)
    if not isinstance(data, list) or not all(isinstance(item, dict) for item in data):
        raise ValueError("PLCTAP_WRITE_ALLOWLIST must be a JSON array of rule objects")
    return tuple(data)


@dataclass(frozen=True)
class PlctapConfig:
    """server 运行参数, 与 ARCHITECTURE.md 第 7 节的配置样例一一对应。"""

    # 安全闸门 (D5): False 时写类工具根本不注册
    allow_write: bool = False
    # Optional fail-closed allowlist rules for online writes
    write_allowlist: tuple[dict[str, Any], ...] | None = None
    # Require explicit confirm=True on write calls when enabled
    require_write_confirm: bool = False
    # 连接池: 每目标 (protocol,host,port,unit) 同时持有的连接上限 (D1)
    pool_max_per_target: int = 2
    # 空闲连接回收阈值 (D1: 空闲 30s 回收)
    idle_timeout_sec: float = 30.0
    # 默认网络超时 (连接/收发各自独立计时)
    default_timeout_ms: int = 2000
    # JSONL 审计日志路径; 审计不可关 (HANDOFF 红线 2)
    audit_log: Path = _DEFAULT_AUDIT_LOG

    @classmethod
    def from_env(cls, env: dict[str, str] | None = None) -> "PlctapConfig":
        env = os.environ if env is None else env
        allowlist = _parse_allowlist(env.get("PLCTAP_WRITE_ALLOWLIST"))
        raw_confirm = env.get("PLCTAP_REQUIRE_WRITE_CONFIRM", "").strip().lower()
        require_confirm = raw_confirm in _TRUE if raw_confirm else (allowlist is not None)
        return cls(
            allow_write=env.get("PLCTAP_ALLOW_WRITE", "").strip().lower() in _TRUE,
            write_allowlist=allowlist,
            require_write_confirm=require_confirm,
            pool_max_per_target=int(env.get("PLCTAP_POOL_MAX_PER_TARGET", "2")),
            idle_timeout_sec=float(env.get("PLCTAP_IDLE_TIMEOUT_SEC", "30")),
            default_timeout_ms=int(env.get("PLCTAP_DEFAULT_TIMEOUT_MS", "2000")),
            audit_log=Path(env.get("PLCTAP_AUDIT_LOG", str(_DEFAULT_AUDIT_LOG))),
        )
