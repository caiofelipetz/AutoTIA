# MIT License
# Copyright (c) 2026 AutoTIA

"""S7CommPlus protocol adapter backed by pure-Python `s7commplus` (AsyncClient)."""

from __future__ import annotations

import time
from typing import Any

from plctap.models import ProbeResult, ReadResult, Target
from plctap.protocols.base import ProtocolAdapter, ProtocolError, register_adapter
from plctap.protocols.s7plus import meta as _meta


def _require_s7commplus():
    """Import s7commplus from environment or vendored pure-Python copy (self-contained)."""
    try:
        from s7commplus import AsyncClient, device_family, device_name  # noqa: F401

        return AsyncClient, device_name, device_family
    except ImportError:
        from plctap._vendor.s7commplus import AsyncClient, device_family, device_name  # noqa: F401

        return AsyncClient, device_name, device_family


def _client_kwargs(target: Target) -> dict[str, Any]:
    opts = target.options or {}
    kw: dict[str, Any] = {}
    for k in ("password", "username", "use_tls", "tls_ca", "tls_cert", "tls_key"):
        if k in opts and opts[k] is not None:
            kw[k] = opts[k]
    return kw


class S7PlusAdapter(ProtocolAdapter):
    """S7CommPlus session adapter (probe / read / write / browse) for S7-1200 & S7-1500."""

    name = "s7plus"
    meta = _meta.META

    async def probe(self, target: Target) -> ProbeResult:
        AsyncClient, device_name, device_family = _require_s7commplus()
        t0 = time.perf_counter()
        kw = _client_kwargs(target)
        try:
            async with AsyncClient(timeout=target.timeout, **kw) as client:
                await client.connect(target.host, port=target.port)
                order_num = getattr(client, "order_number", "") or ""
                fw = getattr(client, "firmware", "") or ""
                name = device_name(order_num) if order_num else None
                family = device_family(order_num) if order_num else None
                latency = round((time.perf_counter() - t0) * 1000, 2)
                return ProbeResult(
                    ok=True,
                    protocol="s7plus",
                    host=target.host,
                    port=target.port,
                    latency_ms=latency,
                    details={
                        "order_number": order_num,
                        "firmware": fw,
                        "device_name": name,
                        "device_family": family,
                    },
                )
        except Exception as e:  # noqa: BLE001
            latency = round((time.perf_counter() - t0) * 1000, 2)
            return ProbeResult(
                ok=False,
                protocol="s7plus",
                host=target.host,
                port=target.port,
                latency_ms=latency,
                error=str(e),
            )

    async def read(
        self,
        target: Target,
        address: int | str,
        count: int,
        datatype: str,
    ) -> ReadResult:
        AsyncClient, _, _ = _require_s7commplus()
        t0 = time.perf_counter()
        kw = _client_kwargs(target)
        opts = target.options or {}
        try:
            async with AsyncClient(timeout=target.timeout, **kw) as client:
                await client.connect(target.host, port=target.port)
                if isinstance(address, int):
                    db_num = int(opts.get("db_number", 1))
                    raw = await client.db_read(db_num, address, max(1, count))
                    values = list(raw)
                else:
                    val = await client.read_value(address)
                    values = [val]
                latency = round((time.perf_counter() - t0) * 1000, 2)
                return ReadResult(
                    ok=True,
                    protocol="s7plus",
                    address=address,
                    values=values,
                    datatype=datatype,
                    latency_ms=latency,
                )
        except Exception as e:  # noqa: BLE001
            raise ProtocolError(f"s7plus read failed: {e}") from e

    async def write(
        self,
        target: Target,
        address: int | str,
        values: list[Any],
        datatype: str,
    ) -> dict[str, Any]:
        AsyncClient, _, _ = _require_s7commplus()
        if not values:
            raise ValueError("values must not be empty")
        kw = _client_kwargs(target)
        opts = target.options or {}
        try:
            async with AsyncClient(timeout=target.timeout, **kw) as client:
                await client.connect(target.host, port=target.port)
                if isinstance(address, int):
                    db_num = int(opts.get("db_number", 1))
                    await client.db_write(db_num, address, bytes(int(v) & 0xFF for v in values))
                else:
                    await client.write_value(address, values[0])
                return {"ok": True, "protocol": "s7plus", "address": address, "written": len(values)}
        except Exception as e:  # noqa: BLE001
            raise ProtocolError(f"s7plus write failed: {e}") from e

    async def browse(self, target: Target, **kwargs: Any) -> dict[str, Any]:
        AsyncClient, _, _ = _require_s7commplus()
        kw = _client_kwargs(target)
        max_items = int(kwargs.get("max_items", 200))
        prefix = str(kwargs.get("prefix", "") or "").lower()
        try:
            async with AsyncClient(timeout=target.timeout, **kw) as client:
                await client.connect(target.host, port=target.port)
                entries = await client.browse()
                if prefix:
                    entries = [e for e in entries if str(e.get("name", "")).lower().startswith(prefix)]
                return {
                    "ok": True,
                    "protocol": "s7plus",
                    "total": len(entries),
                    "items": entries[:max_items],
                }
        except Exception as e:  # noqa: BLE001
            raise ProtocolError(f"s7plus browse failed: {e}") from e


register_adapter(S7PlusAdapter)
