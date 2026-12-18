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
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        [McpServerTool(Name = "ListTiaErrorReports"), Description("[L1][Diagnostics] List native Siemens TIA Portal crash/diagnostic ErrorReports.xml entries from ProgramData (newest first).")]
        public static ResponseJsonReport ListTiaErrorReports(
            [Description("Maximum number of reports to return (default 30)")] int maxReports = 30)
        {
            try { return ResponseJsonReport.Success(Portal.ListTiaErrorReports(maxReports).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ListTiaErrorReports failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetTiaErrorReport"), Description("[L1][Diagnostics] Parse one Siemens TIA Portal ErrorReport.xml by reportId or file path, returning exceptions and contributing plug-ins.")]
        public static ResponseJsonReport GetTiaErrorReport(
            [Description("ReportID GUID or full path to ErrorReport.xml / ErrorReportCollected.xml")] string reportPathOrId)
        {
            try { return ResponseJsonReport.Success(Portal.GetTiaErrorReport(reportPathOrId).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"GetTiaErrorReport failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ChangeCpuType"), Description("[L2][Hardware][Write] Change the hardware TypeIdentifier of an existing CPU (equivalent to 'Change device' in TIA Portal).")]
        public static ResponseJsonReport ChangeCpuType(
            [Description("Device name in project tree (e.g. 'PLC_1')")] string deviceName,
            [Description("Target Siemens TypeIdentifier (e.g. 'OrderNumber:6ES7 515-2AM02-0AB0/V2.9')")] string newTypeIdentifier,
            [Description("Optional CPU DeviceItem name if the device has multiple CPUs")] string? deviceItemName = null)
        {
            try { return ResponseJsonReport.Success(Portal.ChangeCpuType(deviceName, newTypeIdentifier, deviceItemName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ChangeCpuType failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ScanOnlineAccess"), Description("[L1][Online] Scan accessible Siemens devices on PG/PC interfaces via Openness GetAccessibleDevices without going online.")]
        public static ResponseJsonReport ScanOnlineAccess(
            [Description("Optional substring filter for connection mode (e.g. 'PN/IE')")] string? modeFilter = null,
            [Description("Optional substring filter for PC interface name")] string? pcInterfaceFilter = null)
        {
            try { return ResponseJsonReport.Success(Portal.ScanOnlineAccess(modeFilter, pcInterfaceFilter).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ScanOnlineAccess failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreatePlcTagTableFolder"), Description("[L2][PLC-Tags][Write] Create a folder (or nested path) under PLC tag tables.")]
        public static ResponseJsonReport CreatePlcTagTableFolder(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Folder path, e.g. 'IO/Analog'")] string folderPath)
        {
            try { return ResponseJsonReport.Success(Portal.CreatePlcTagTableFolder(softwarePath, folderPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"CreatePlcTagTableFolder failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeletePlcTagTableFolder"), Description("[L2][PLC-Tags][Destructive] Delete a folder under PLC tag tables.")]
        public static ResponseJsonReport DeletePlcTagTableFolder(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Folder path, e.g. 'IO/Analog'")] string folderPath)
        {
            try { return ResponseJsonReport.Success(Portal.DeletePlcTagTableFolder(softwarePath, folderPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"DeletePlcTagTableFolder failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreatePlcUdtFolder"), Description("[L2][PLC-Types][Write] Create a folder (or nested path) under PLC data types (UDTs).")]
        public static ResponseJsonReport CreatePlcUdtFolder(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Folder path, e.g. 'Motors/Drives'")] string folderPath)
        {
            try { return ResponseJsonReport.Success(Portal.CreatePlcUdtFolder(softwarePath, folderPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"CreatePlcUdtFolder failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeletePlcUdtFolder"), Description("[L2][PLC-Types][Destructive] Delete a folder under PLC data types (UDTs).")]
        public static ResponseJsonReport DeletePlcUdtFolder(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Folder path, e.g. 'Motors/Drives'")] string folderPath)
        {
            try { return ResponseJsonReport.Success(Portal.DeletePlcUdtFolder(softwarePath, folderPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"DeletePlcUdtFolder failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RenamePlcUdt"), Description("[L2][PLC-Types][Write] Rename an existing PLC User-Defined Type (UDT).")]
        public static ResponseJsonReport RenamePlcUdt(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("UDT name or path, e.g. 'Motors/UDT_Motor'")] string udtPath,
            [Description("New UDT name")] string newName)
        {
            try { return ResponseJsonReport.Success(Portal.RenamePlcUdt(softwarePath, udtPath, newName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"RenamePlcUdt failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreateWatchForceTableFolder"), Description("[L2][Watch][Write] Create a folder (or nested path) under PLC watch/force tables.")]
        public static ResponseJsonReport CreateWatchForceTableFolder(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Folder path, e.g. 'Commissioning/Motors'")] string folderPath)
        {
            try { return ResponseJsonReport.Success(Portal.CreateWatchForceTableFolder(softwarePath, folderPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"CreateWatchForceTableFolder failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeleteWatchForceTableFolder"), Description("[L2][Watch][Destructive] Delete a folder under PLC watch/force tables.")]
        public static ResponseJsonReport DeleteWatchForceTableFolder(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Folder path, e.g. 'Commissioning/Motors'")] string folderPath)
        {
            try { return ResponseJsonReport.Success(Portal.DeleteWatchForceTableFolder(softwarePath, folderPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"DeleteWatchForceTableFolder failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ExportPlcTagTableCsv"), Description("[L1][PLC-Tags][File] Export a PLC tag table to a CSV file (Name,DataType,Address,Comment).")]
        public static ResponseJsonReport ExportPlcTagTableCsv(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Tag table name or path")] string tagTableName,
            [Description("Destination .csv file path")] string csvPath)
        {
            try { return ResponseJsonReport.Success(Portal.ExportPlcTagTableCsv(softwarePath, tagTableName, csvPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ExportPlcTagTableCsv failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ImportPlcTagTableCsv"), Description("[L2][PLC-Tags][Write] Import/upsert PLC tags from a CSV file (Name,DataType,Address,Comment) into a tag table.")]
        public static ResponseJsonReport ImportPlcTagTableCsv(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Tag table name or path")] string tagTableName,
            [Description("Source .csv file path")] string csvPath,
            [Description("Create the tag table if it does not exist (default true)")] bool createTableIfMissing = true)
        {
            try { return ResponseJsonReport.Success(Portal.ImportPlcTagTableCsv(softwarePath, tagTableName, csvPath, createTableIfMissing).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ImportPlcTagTableCsv failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreateObjectSnapshot"), Description("[L1][Snapshots] Save a local XML snapshot of a PLC block, UDT, or tag table before editing.")]
        public static ResponseJsonReport CreateObjectSnapshot(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("'block' | 'udt' | 'tagtable'")] string kind,
            [Description("Object name or path")] string objectPath,
            [Description("Optional short label for the snapshot")] string? label = null)
        {
            try { return ResponseJsonReport.Success(Portal.CreateObjectSnapshot(softwarePath, kind, objectPath, label).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"CreateObjectSnapshot failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListObjectSnapshots"), Description("[L1][Snapshots] List saved local XML snapshots for a PLC block, UDT, or tag table.")]
        public static ResponseJsonReport ListObjectSnapshots(
            [Description("'block' | 'udt' | 'tagtable'")] string kind,
            [Description("Object name or path")] string objectPath)
        {
            try { return ResponseJsonReport.Success(Portal.ListObjectSnapshots(kind, objectPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ListObjectSnapshots failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RestoreObjectSnapshot"), Description("[L2][Snapshots][Write] Restore a PLC block, UDT, or tag table from a local XML snapshot.")]
        public static ResponseJsonReport RestoreObjectSnapshot(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("'block' | 'udt' | 'tagtable'")] string kind,
            [Description("Object name or path")] string objectPath,
            [Description("Snapshot ID returned by CreateObjectSnapshot / ListObjectSnapshots")] string snapshotId,
            [Description("Optional target folder path inside the PLC (default root)")] string groupPath = "")
        {
            try { return ResponseJsonReport.Success(Portal.RestoreObjectSnapshot(softwarePath, kind, objectPath, snapshotId, groupPath).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"RestoreObjectSnapshot failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}

