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

"""协议适配器子包 (插件式: Modbus / FINS / MELSEC)。"""

from __future__ import annotations

from types import ModuleType


def codec_for(protocol: str) -> ModuleType:
    """按协议名取 codec 纯函数模块 (parse_request/parse_response/validate_frame)。

    诊断引擎与评测共用的查找点; 新协议在此补一行映射。
    """
    if protocol == "modbus":
        from plctap.protocols.modbus import codec

        return codec
    if protocol == "fins":
        from plctap.protocols.fins import codec

        return codec
    if protocol == "melsec":
        from plctap.protocols.melsec import codec

        return codec
    if protocol == "iec104":
        from plctap.protocols.iec104 import codec

        return codec
    if protocol == "modbus_rtu":
        from plctap.protocols.modbus import codec

        return codec  # RTU 与 TCP 同 codec (parse_rtu/validate_rtu 轨道)
    if protocol == "enip":
        from plctap.protocols.enip import codec

        return codec
    raise KeyError(f"unknown protocol {protocol!r}")
