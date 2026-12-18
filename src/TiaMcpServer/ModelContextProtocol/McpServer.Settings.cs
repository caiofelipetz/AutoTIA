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
        [McpServerTool(Name = "GetTiaPortalSettings"), Description("[L1][System] Read TIA Portal general settings (SearchInProject, UserInterfaceLanguage) and project simulation support.")]
        public static ResponseJsonReport GetTiaPortalSettings()
        {
            try { return ResponseJsonReport.Success(Portal.GetTiaPortalSettings()); }
            catch (Exception ex) { throw new McpException($"GetTiaPortalSettings failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetTiaPortalSettings"), Description("[L2][System][Write] Update TIA Portal general settings (SearchInProject, UserInterfaceLanguage) and/or project IsSimulationDuringBlockCompilationEnabled.")]
        public static ResponseJsonReport SetTiaPortalSettings(
            [Description("Optional bool for General.SearchInProject (disabling speeds up Openness)")] bool? searchInProject = null,
            [Description("Optional culture name for General.UserInterfaceLanguage (e.g. 'en-US')")] string? userInterfaceLanguage = null,
            [Description("Optional bool for IsSimulationDuringBlockCompilationEnabled on the open project")] bool? simulationDuringBlockCompilation = null)
        {
            try { return ResponseJsonReport.Success(Portal.SetTiaPortalSettings(searchInProject, userInterfaceLanguage, simulationDuringBlockCompilation)); }
            catch (Exception ex) { throw new McpException($"SetTiaPortalSettings failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "OpenProjectAsReadOnly"), Description("[L1][Project] Open a TIA Portal project (.apXX) in read-only mode.")]
        public static ResponseJsonReport OpenProjectAsReadOnly(
            [Description("Full path to the .apXX project file")] string projectPath)
        {
            try { return ResponseJsonReport.Success(Portal.OpenProjectAsReadOnly(projectPath)); }
            catch (Exception ex) { throw new McpException($"OpenProjectAsReadOnly failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListProjectGraphics"), Description("[L1][Project] List multilingual graphics stored in the open TIA Portal project.")]
        public static ResponseJsonReport ListProjectGraphics()
        {
            try { return ResponseJsonReport.Success(Portal.ListProjectGraphics()); }
            catch (Exception ex) { throw new McpException($"ListProjectGraphics failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ManageProjectGraphic"), Description("[L2][Project][Write] Export, import, or delete a multilingual graphic in the open TIA Portal project.")]
        public static ResponseJsonReport ManageProjectGraphic(
            [Description("Action: export | import | delete")] string action,
            [Description("Graphic name (required for export/delete)")] string graphicName = "",
            [Description("File path (required for export/import)")] string? filePath = null)
        {
            try { return ResponseJsonReport.Success(Portal.ManageProjectGraphic(action, graphicName, filePath)); }
            catch (Exception ex) { throw new McpException($"ManageProjectGraphic failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GenerateSourceFromBlock"), Description("[L2][PLC-Software][File] Generate an external source file (.scl/.awl/.db) from an existing PLC block via ExternalSourceGroup.GenerateSource.")]
        public static ResponseJsonReport GenerateSourceFromBlock(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Block name")] string blockName,
            [Description("Output file path with .scl, .awl, or .db extension")] string outputPath,
            [Description("Include dependent blocks/UDTs (default false)")] bool withDependencies = false,
            [Description("Overwrite existing output file (default false)")] bool overwrite = false)
        {
            try { return ResponseJsonReport.Success(Portal.GenerateSourceFromBlock(softwarePath, blockName, outputPath, withDependencies, overwrite)); }
            catch (Exception ex) { throw new McpException($"GenerateSourceFromBlock failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetObPriorityNumber"), Description("[L2][PLC-Blocks][Write] Set the PriorityNumber attribute on a configurable Organization Block (OB).")]
        public static ResponseJsonReport SetObPriorityNumber(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("OB block name")] string blockName,
            [Description("New priority number")] int priorityNumber)
        {
            try { return ResponseJsonReport.Success(Portal.SetObPriorityNumber(softwarePath, blockName, priorityNumber)); }
            catch (Exception ex) { throw new McpException($"SetObPriorityNumber failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "OpenInTiaEditor"), Description("[L1][UI] Open a PLC block, tagtable, watchtable, or UDT in the TIA Portal GUI editor (requires --with-ui).")]
        public static ResponseJsonReport OpenInTiaEditor(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Object name")] string objectName,
            [Description("Object kind: block | tagtable | watchtable | type (default 'block')")] string objectKind = "block")
        {
            try { return ResponseJsonReport.Success(Portal.OpenInTiaEditor(softwarePath, objectName, objectKind)); }
            catch (Exception ex) { throw new McpException($"OpenInTiaEditor failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
