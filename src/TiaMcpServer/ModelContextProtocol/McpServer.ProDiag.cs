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
        [McpServerTool(Name = "CreateProDiagFb"), Description("[L2][PLC-ProDiag][Write] Create a ProDiag Function Block (and optional InstanceDB) in the PLC.")]
        public static ResponseJsonReport CreateProDiagFb(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("ProDiag FB name")] string fbName,
            [Description("Block number (used if autoNumber=false)")] int blockNumber = 1,
            [Description("Auto-assign block number (default true)")] bool autoNumber = true,
            [Description("Optional InstanceDB name to create for the ProDiag FB")] string? instanceDbName = null)
        {
            try { return ResponseJsonReport.Success(Portal.CreateProDiagFb(softwarePath, fbName, blockNumber, autoNumber, instanceDbName)); }
            catch (Exception ex) { throw new McpException($"CreateProDiagFb failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "AssignProDiagFb"), Description("[L2][PLC-ProDiag][Write] Assign a ProDiag FB (AssignedProDiagFB) to an InstanceDB, DB UDT member, or PLC tag.")]
        public static ResponseJsonReport AssignProDiagFb(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Target kind: instanceDb | member | tag")] string targetKind,
            [Description("Block name (for instanceDb/member) or tag name (for tag)")] string targetName,
            [Description("ProDiag FB name (or empty string to clear)")] string proDiagFbName,
            [Description("Member path inside DB (required when targetKind='member')")] string? memberPath = null,
            [Description("Optional tag table name (when targetKind='tag')")] string? tagTableName = null)
        {
            try { return ResponseJsonReport.Success(Portal.AssignProDiagFb(softwarePath, targetKind, targetName, proDiagFbName, memberPath, tagTableName)); }
            catch (Exception ex) { throw new McpException($"AssignProDiagFb failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ExportProDiagInfo"), Description("[L1][PLC-ProDiag][File] Export ProDiag alarm messages of a consistent ProDiag FB to CSV via CodeBlock.ExportProDIAGInfo.")]
        public static ResponseJsonReport ExportProDiagInfo(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("ProDiag FB name")] string proDiagFbName,
            [Description("Destination directory path")] string exportDirectory)
        {
            try { return ResponseJsonReport.Success(Portal.ExportProDiagInfo(softwarePath, proDiagFbName, exportDirectory)); }
            catch (Exception ex) { throw new McpException($"ExportProDiagInfo failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ExportProDiagSupervisions"), Description("[L1][PLC-ProDiag][File] Export ProDiag supervisions to .xlsx via SupervisionProvider.ExportSupervisionsToXlsx.")]
        public static ResponseJsonReport ExportProDiagSupervisions(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Destination .xlsx file path")] string filePath,
            [Description("Optional ProDiag FB name (omit for whole PlcSoftware)")] string? proDiagFbName = null)
        {
            try { return ResponseJsonReport.Success(Portal.ExportProDiagSupervisions(softwarePath, filePath, proDiagFbName)); }
            catch (Exception ex) { throw new McpException($"ExportProDiagSupervisions failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ImportProDiagSupervisions"), Description("[L2][PLC-ProDiag][Write] Import ProDiag supervisions or settings from .xlsx via SupervisionProvider.")]
        public static ResponseJsonReport ImportProDiagSupervisions(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Source .xlsx file path")] string filePath,
            [Description("Import supervision settings only instead of supervisions (default false)")] bool settingsOnly = false,
            [Description("Optional ProDiag FB name (omit for whole PlcSoftware)")] string? proDiagFbName = null)
        {
            try { return ResponseJsonReport.Success(Portal.ImportProDiagSupervisions(softwarePath, filePath, settingsOnly, proDiagFbName)); }
            catch (Exception ex) { throw new McpException($"ImportProDiagSupervisions failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
