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

"""FAT/SAT automated test sequence runner (write -> wait -> read -> assert -> report)."""

from __future__ import annotations

import asyncio
import time
from typing import Any

from plctap.config import PlctapConfig
from plctap.conn.manager import ConnectionPool
from plctap.models import FatSatReport, FatSatStep, FatSatStepResult, Target
from plctap.protocols.base import ProtocolAdapter, adapter_for
from plctap.protocols.s7.adapter import S7Adapter  # noqa: F401
from plctap.protocols.opcua.adapter import OpcuaAdapter  # noqa: F401
from plctap.safety import AuditLog, WriteGuard


def _eval_assertion(actual: Any, op: str, expected: Any, tolerance: float) -> bool:
    if op == "eq":
        if isinstance(actual, (int, float)) and isinstance(expected, (int, float)) and tolerance > 0:
            return abs(float(actual) - float(expected)) <= tolerance
        return actual == expected
    if op == "ne":
        return actual != expected
    if op == "gt":
        return actual > expected
    if op == "lt":
        return actual < expected
    if op == "ge":
        return actual >= expected
    if op == "le":
        return actual <= expected
    if op == "in_range":
        if not isinstance(expected, (list, tuple)) or len(expected) != 2:
            raise ValueError("in_range requires expected=[min, max]")
        return expected[0] <= actual <= expected[1]
    raise ValueError(f"Unsupported assert_op: {op!r}")


def _extract_actual(values: Any) -> Any:
    if isinstance(values, list) and len(values) == 1:
        return values[0]
    return values


def _render_markdown(suite_name: str, results: list[FatSatStepResult]) -> str:
    passed = sum(1 for r in results if r.passed)
    failed = len(results) - passed
    lines = [
        f"# FAT/SAT Report: {suite_name}",
        "",
        f"- **Total:** {len(results)} | **Passed:** {passed} | **Failed:** {failed}",
        "",
        "| Step | Status | Op | Expected | Actual | Time (ms) | Error |",
        "| :--- | :---: | :---: | :--- | :--- | ---: | :--- |",
    ]
    for r in results:
        status = "PASS" if r.passed else "FAIL"
        err = (r.error or "").replace("|", "\\|")
        lines.append(
            f"| {r.name} | {status} | `{r.assert_op}` | `{r.expected!r}` | `{r.actual!r}` | {r.elapsed_ms} | {err} |"
        )
    return "\n".join(lines)


async def run_fat_sat(
    suite_name: str,
    steps: list[FatSatStep],
    *,
    pool: ConnectionPool,
    config: PlctapConfig,
    audit: AuditLog,
    confirm: bool = False,
) -> FatSatReport:
    guard = WriteGuard(config, audit)
    results: list[FatSatStepResult] = []

    for step in steps:
        t0 = time.perf_counter()
        actual: Any = None
        passed = False
        err: str | None = None
        try:
            target = Target(protocol=step.protocol, host=step.host, port=step.port, unit=step.unit)
            adapter_cls = adapter_for(step.protocol)
            adapter = adapter_cls(pool, config)

            if step.write_address is not None:
                if not config.allow_write:
                    raise PermissionError(
                        f"Step {step.name!r} requests write, but PLCTAP_ALLOW_WRITE is disabled."
                    )
                if adapter_cls.write is ProtocolAdapter.write:
                    raise ValueError(f"{step.protocol} write is not implemented")
                w_opts = dict(step.write_options)
                guard.check(
                    step.protocol,
                    step.host,
                    step.port,
                    step.write_address,
                    confirm=confirm,
                    options=w_opts,
                    tool="plc_run_fat_sat",
                )
                vals = step.write_values if step.write_values is not None else [step.write_value]
                await adapter.write(
                    target,
                    step.write_address,
                    vals,
                    on_frame=lambda hexstr, s=step: audit.record(
                        tool="plc_run_fat_sat",
                        target=f"{s.protocol}://{s.host}:{s.port} unit={s.unit}",
                        frame_hex=hexstr,
                    ),
                    point_type=step.write_point_type,
                    **w_opts,
                )

            if step.wait_ms > 0:
                await asyncio.sleep(step.wait_ms / 1000.0)

            read_res = await adapter.read(
                target,
                step.read_address,
                count=step.read_count,
                datatype=step.read_datatype,
                byteorder=step.read_byteorder,
                **dict(step.read_options),
            )
            actual = _extract_actual(
                read_res.interpreted if read_res.interpreted is not None else read_res.raw_registers
            )
            passed = _eval_assertion(actual, step.assert_op, step.expected, step.tolerance)
        except Exception as ex:  # noqa: BLE001
            err = str(ex)
            passed = False

        elapsed_ms = int((time.perf_counter() - t0) * 1000)
        results.append(
            FatSatStepResult(
                name=step.name,
                passed=passed,
                actual=actual,
                expected=step.expected,
                assert_op=step.assert_op,
                elapsed_ms=elapsed_ms,
                error=err,
            )
        )

    passed_count = sum(1 for r in results if r.passed)
    failed_count = len(results) - passed_count
    return FatSatReport(
        suite_name=suite_name,
        total=len(results),
        passed_count=passed_count,
        failed_count=failed_count,
        all_passed=(failed_count == 0),
        steps=results,
        markdown=_render_markdown(suite_name, results),
    )
