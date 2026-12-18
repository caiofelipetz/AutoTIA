/*
 * MIT License
 *
 * Copyright (c) 2026 TiaMcpServer contributors
 * Copyright (c) 2026 AutoTIA
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 */

using ModelContextProtocol;
using ModelContextProtocol.Server;
using System;
using System.ComponentModel;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        [McpServerTool(Name = "SaveDriveRamToRom"), Description("[L2][Drives][Write] Execute Startdrive SaveRamToRom / CopyRamToRom on a SINAMICS drive device.")]
        public static ResponseJsonReport SaveDriveRamToRom(
            [Description("Drive device name or path")] string devicePath)
        {
            try { return ResponseJsonReport.Success(Portal.SaveDriveRamToRom(devicePath)); }
            catch (Exception ex) { throw new McpException($"SaveDriveRamToRom failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RunSivarcGeneration"), Description("[L2][SiVArc][Write] Trigger SiVArc HMI generation on the open project (optional SiVArc package). Defaults to dryRun=true.")]
        public static ResponseJsonReport RunSivarcGeneration(
            [Description("Preview availability without generating (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.RunSivarcGeneration(dryRun)); }
            catch (Exception ex) { throw new McpException($"RunSivarcGeneration failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListOptionalCharts"), Description("[L1][Optional] List CFC or DCC charts in PLC software (optional CFC/DCC packages).")]
        public static ResponseJsonReport ListOptionalCharts(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Chart kind: cfc | dcc (default 'cfc')")] string chartKind = "cfc")
        {
            try { return ResponseJsonReport.Success(Portal.ListOptionalCharts(softwarePath, chartKind)); }
            catch (Exception ex) { throw new McpException($"ListOptionalCharts failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListRhSystems"), Description("[L1][Hardware] List S7-1500R/H redundant PLC systems in the open project.")]
        public static ResponseJsonReport ListRhSystems()
        {
            try { return ResponseJsonReport.Success(Portal.ListRhSystems()); }
            catch (Exception ex) { throw new McpException($"ListRhSystems failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
