# Third-Party & Component Notices

AutoTIA is licensed under the [MIT License](LICENSE.txt). The components and third-party dependencies listed below are included under their respective licenses:

1. **OfflineReader & TiaMcpServer MPL-2.0 Components** (`src/OfflineReader/` and specific files in `src/TiaMcpServer/`)
   - **License:** Mozilla Public License, v. 2.0 (`MPL-2.0`)
   - **Scope:** All `.cs` files in `src/OfflineReader/`, plus `src/TiaMcpServer/Siemens/OfflineReader/*.cs`, `McpServer.OfflineReader.cs`, `McpServer.BatchAndJobs.cs`, `HardwareCatalogDiskCache.cs`, `Portal.Extensions.cs`, `TiaHangTracker.cs`, `TiaHangWatchdog.cs`, and `PlcSimRuntime.cs` (dual-licensed MPL-2.0 / MIT).
   - **Full text:** [src/OfflineReader/LICENSE](src/OfflineReader/LICENSE)

2. **S7CommPlusDriver** (`thirdparty/S7CommPlusDriver/`)
   - **License:** GNU Lesser General Public License v3.0 or later (`LGPL-3.0-or-later`)
   - **Copyright:** Thomas Wiens, with modifications by `a4webdev` and `AutoTIA`; network layer based on Snap7/Sharp7 by Davide Nardella (`LGPL`).
   - **Integration:** Built as a dynamically linked assembly (`S7CommPlusDriver.dll`).
   - **Full text:** [thirdparty/S7CommPlusDriver/LICENSE](thirdparty/S7CommPlusDriver/LICENSE)

3. **Zlib.net** (`thirdparty/S7CommPlusDriver/src/Zlib.net/`)
   - **Copyright:** Copyright (c) 2006-2007 ComponentAce; Copyright (c) 2000-2003 ymnk, JCraft, Inc.; Copyright (c) 2001 Lapo Luchini (`BSD-3-Clause`).
   - **Full text:** [thirdparty/S7CommPlusDriver/src/Zlib.net/LICENSE](thirdparty/S7CommPlusDriver/src/Zlib.net/LICENSE)

4. **OpenSSL 3.x x64 binaries** (`thirdparty/S7CommPlusDriver/src/S7CommPlusDriver/OpenSSL-dll-x64/`)
   - **License:** Apache License, Version 2.0 (`Apache-2.0`)
   - **Full text:** [thirdparty/S7CommPlusDriver/src/S7CommPlusDriver/OpenSSL-dll-x64/LICENSE](thirdparty/S7CommPlusDriver/src/S7CommPlusDriver/OpenSSL-dll-x64/LICENSE)

5. **Vendored `s7commplus`, `HarpoS7`, and `zlib_dicts`** (`src/plctap/_vendor/s7commplus/`)
   - **`s7commplus`:** MIT License (Copyright (c) 2013 Gijs Molenaar, Stephan Preeker) — [LICENSE](src/plctap/_vendor/s7commplus/LICENSE)
   - **`HarpoS7` (`v1_session_key/`):** MIT License (Copyright (c) 2024 bonk) — [LICENSE-HarpoS7](src/plctap/_vendor/s7commplus/v1_session_key/LICENSE-HarpoS7)
   - **`zlib_dicts/*.xml`:** `LGPL-3.0-or-later` (Copyright (C) 2023 Thomas Wiens, extracted from `S7CommPlusDriver`) — [NOTICE-S7CommPlusDriver](src/plctap/_vendor/s7commplus/zlib_dicts/NOTICE-S7CommPlusDriver)

6. **Siemens TIA Portal Openness & OpenPEData**
   - Referenced exclusively as NuGet/local prerequisites. No Siemens binaries, source code, schemas, or confidential documentation are redistributed in this repository.

---

## Upstream Projects & Acknowledgements

- **TiaMcpServer** (`src/TiaMcpServer/`): Built upon MIT-licensed upstream work by `bulaofen0036-coder` and `TiaMcpServer` contributors (with additional MIT-licensed contributions by Łukasz Czarnacki and `s7commplus` contributors, plus MPL-2.0 components listed above).
- **simaticml_decoder** (`src/simaticml_decoder/`): `MIT License` (Copyright (c) 2026 Łukasz Czarnacki).
- **S7CommPlusDriver** (`thirdparty/S7CommPlusDriver/`): [github.com/thomas-v2/S7CommPlusDriver](https://github.com/thomas-v2/S7CommPlusDriver) (`LGPL-3.0-or-later`).
- **s7commplus** (`src/plctap/_vendor/s7commplus/`): [github.com/gijzelaerr/s7commplus-python](https://github.com/gijzelaerr/s7commplus-python) (`MIT`).
- **HarpoS7** (`src/plctap/_vendor/s7commplus/v1_session_key/`): [github.com/bonk-dev/HarpoS7](https://github.com/bonk-dev/HarpoS7) (`MIT`).
- **plctap** (`src/plctap/`): `plctap` contributors (`MIT`).
