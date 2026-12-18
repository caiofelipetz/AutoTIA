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

"""IEC 60870-5-104 协议元数据。"""

from plctap.protocols.base import ProtocolMeta

META = ProtocolMeta(
    name="iec104",
    default_port=2404,
    port_hints=[2404, 2405],
    addressing_model="ioa",
    summary=(
        "IEC 60870-5-104 (电力远动/SCADA 主-从通信, 2404 端口; "
        "I/S/U 三种帧型, 遥信遥测遥脉)"
    ),
    data_types=["uint16", "int16", "float32"],
    vendor_hints=[
        "电力远动/调度",
        "SCADA 主站",
        "南瑞",
        "许继",
        "积成电子",
        "变电站终端 RTU",
    ],
    read_options={
        "ca": "公共地址 (ASDU CA, 默认 1)",
        "qoi": "总召 QOI (默认 20 站总召)",
        "count": "读连续 IOA 点数 (M_ME_NC 每点占 2 个 16 位字)",
    },
)
