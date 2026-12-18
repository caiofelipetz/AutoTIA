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

"""EtherNet/IP (CIP) 协议元数据。"""

from plctap.protocols.base import ProtocolMeta

META = ProtocolMeta(
    name="enip",
    default_port=44818,
    port_hints=[44818, 2222, 44818],
    addressing_model="tag",
    summary=(
        "EtherNet/IP / CIP (罗克韦尔 AB Logix 系列及 CIP 兼容设备, 44818; "
        "ENIP 封装 + 非连接消息读写 tag)"
    ),
    data_types=["uint16", "int16", "float32", "dint", "bool"],
    vendor_hints=[
        "Rockwell Allen-Bradley",
        "Omron NJ/NX",
        "CIP 兼容设备",
        "Logix ControlLogix/CompactLogix",
    ],
    read_options={
        "address": "tag 名字符串 (如 alpha[0]); 支持单维下标",
        "count": "元素个数 (数组 tag)",
    },
)
