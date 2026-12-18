/*
 * MIT License
 *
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
        [McpServerTool(Name = "GetDbMemberStartValue"), Description("[L1][PLC-Blocks] Read the offline StartValue attribute of a DataBlock leaf member directly without XML export/import.")]
        public static ResponseJsonReport GetDbMemberStartValue(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("DataBlock name")] string blockName,
            [Description("Member path inside DB interface, e.g. 'Motor.InitialSpeed[0]'")] string memberPath)
        {
            try { return ResponseJsonReport.Success(Portal.GetDbMemberStartValue(softwarePath, blockName, memberPath)); }
            catch (Exception ex) { throw new McpException($"GetDbMemberStartValue failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetDbMemberStartValue"), Description("[L2][PLC-Blocks][Write] Update the offline StartValue attribute of a DataBlock leaf member directly without XML export/import.")]
        public static ResponseJsonReport SetDbMemberStartValue(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("DataBlock name")] string blockName,
            [Description("Member path inside DB interface, e.g. 'Motor.InitialSpeed[0]'")] string memberPath,
            [Description("New StartValue text (e.g. '42', 'true', '3.14', 'T#5s')")] string valueText)
        {
            try { return ResponseJsonReport.Success(Portal.SetDbMemberStartValue(softwarePath, blockName, memberPath, valueText)); }
            catch (Exception ex) { throw new McpException($"SetDbMemberStartValue failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ExportDbSnapshot"), Description("[L1][PLC-Blocks][File] Export the stored InterfaceSnapshot of a DataBlock to XML (ExportOptions.WithReadOnly).")]
        public static ResponseJsonReport ExportDbSnapshot(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("DataBlock name")] string blockName,
            [Description("Destination XML file path")] string exportPath)
        {
            try { return ResponseJsonReport.Success(Portal.ExportDbSnapshot(softwarePath, blockName, exportPath)); }
            catch (Exception ex) { throw new McpException($"ExportDbSnapshot failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ManagePlcDataBlockSnapshot"), Description("[L2][PLC-Blocks][Online][V21+] Execute online ValueService snapshot operations on a DataBlock: createSnapshot, loadSnapshotAsActualValues, or loadStartValuesAsActualValues. Defaults to dryRun=true.")]
        public static ResponseJsonReport ManagePlcDataBlockSnapshot(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("DataBlock name")] string blockName,
            [Description("Action: createSnapshot | loadSnapshotAsActualValues | loadStartValuesAsActualValues")] string action,
            [Description("Preview without modifying PLC/project (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.ManagePlcDataBlockSnapshot(softwarePath, blockName, action, dryRun)); }
            catch (Exception ex) { throw new McpException($"ManagePlcDataBlockSnapshot failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
