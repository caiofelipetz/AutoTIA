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

"""Detect overlapping %I/%Q/%M addresses across TIA Portal tag entries."""

from __future__ import annotations

import re
from dataclasses import dataclass
from typing import Any

_ADDR_RE = re.compile(r"^%?([IQM])([XBWD])?(\d+)(?:\.([0-7]))?$", re.IGNORECASE)

_SIZE_BYTES = {
    None: 0,
    "X": 0,
    "B": 1,
    "W": 2,
    "D": 4,
}


@dataclass(frozen=True)
class AddressSpan:
    name: str
    raw: str
    area: str
    byte_start: int
    bit_mask: int  # 8-bit mask per byte for bit-level; 0xFF for byte+
    byte_len: int

    def bytes_map(self) -> dict[int, int]:
        if self.byte_len == 0:
            return {self.byte_start: self.bit_mask}
        return {self.byte_start + i: 0xFF for i in range(self.byte_len)}


def parse_plc_address(name: str, address: str) -> AddressSpan | None:
    m = _ADDR_RE.match(address.strip())
    if not m:
        return None
    area = m.group(1).upper()
    width = m.group(2).upper() if m.group(2) else None
    byte_idx = int(m.group(3))
    bit_idx = int(m.group(4)) if m.group(4) is not None else None

    if bit_idx is not None:
        return AddressSpan(name=name, raw=address, area=area, byte_start=byte_idx, bit_mask=(1 << bit_idx), byte_len=0)
    size = _SIZE_BYTES.get(width, 1)
    if size == 0:
        size = 1
    return AddressSpan(name=name, raw=address, area=area, byte_start=byte_idx, bit_mask=0xFF, byte_len=size)


def find_address_conflicts(tags: list[dict[str, str]]) -> dict[str, Any]:
    """tags: list of {'name': ..., 'address': ...}."""
    spans: list[AddressSpan] = []
    for t in tags:
        sp = parse_plc_address(t.get("name", ""), t.get("address", ""))
        if sp is not None:
            spans.append(sp)

    conflicts: list[dict[str, Any]] = []
    for i in range(len(spans)):
        a = spans[i]
        map_a = a.bytes_map()
        for j in range(i + 1, len(spans)):
            b = spans[j]
            if a.area != b.area:
                continue
            map_b = b.bytes_map()
            shared_bytes = set(map_a.keys()) & set(map_b.keys())
            overlap_bytes = [byte for byte in sorted(shared_bytes) if (map_a[byte] & map_b[byte]) != 0]
            if overlap_bytes:
                conflicts.append(
                    {
                        "area": a.area,
                        "tag_a": {"name": a.name, "address": a.raw},
                        "tag_b": {"name": b.name, "address": b.raw},
                        "overlapping_bytes": overlap_bytes,
                    }
                )

    return {
        "checked_tags": len(spans),
        "conflict_count": len(conflicts),
        "conflicts": conflicts,
    }
