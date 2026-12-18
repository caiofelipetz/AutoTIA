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

"""Mitsubishi MELSEC MC 协议元数据。"""

from plctap.protocols.base import ProtocolMeta

META = ProtocolMeta(
    name="melsec",
    default_port=44818,
    port_hints=[44818, 5007],
    addressing_model="device",
    summary="Mitsubishi MELSEC 3E/4E binary+ASCII (三菱 Q/iQ-R 系列, TCP)",
    data_types=["uint16", "int16", "float32"],
    vendor_hints=["Mitsubishi", "三菱", "MELSEC", "Q 系列", "iQ-R"],
    read_options={"device": "D/R/W=字软元件, X/Y/B/M=位软元件16点 (默认 D)", "frame_format": "3e_binary|3e_ascii|4e_binary|4e_ascii (默认 3e_binary)"},
    write_options={"device": "默认 D; 位软元件按打包字写 (每字16点)", "frame_format": "3e_binary|3e_ascii|4e_binary|4e_ascii (默认 3e_binary)", "values": "16 位字列表 (1401 批量写)"},
)
