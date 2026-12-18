# MIT License
# Copyright (c) 2026 AutoTIA

"""Siemens S7CommPlus (S7-1200/1500) protocol metadata."""

from plctap.protocols.base import ProtocolMeta

META = ProtocolMeta(
    name="s7plus",
    default_port=102,
    port_hints=[102],
    addressing_model="symbolic",
    summary=(
        "Siemens S7CommPlus (S7-1200 / S7-1500; port 102; V1/V2 TLS/V3; "
        "symbolic optimized DB read/write, browse, block_properties, alarms)"
    ),
    data_types=["bool", "int16", "uint16", "int32", "uint32", "float", "double", "string", "bytes"],
    vendor_hints=[
        "Siemens S7-1200 (FW >= 4.0)",
        "Siemens S7-1500 / ET 200SP CPU",
        "Siemens PLCSIM / PLCSIM Advanced",
    ],
    read_options={
        "address": "Symbolic tag name (e.g. 'Data_block_1.temperature') or byte offset with options={'area':'DB','db_number':1}",
        "password": "CPU/UMAC password (optional)",
        "username": "UMAC username (optional)",
        "use_tls": "bool (default True)",
    },
)
