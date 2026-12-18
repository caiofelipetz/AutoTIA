/*
 * MIT License
 *
 * Copyright (c) 2026 bulaofen0036-coder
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
        // --- T08: CAx AML Import, .zapXX Retrieve, Project Library ---

        [McpServerTool(Name = "ImportDeviceConfigurationAml"), Description("[L2][Hardware][Write] Import hardware configuration from a CAx AutomationML (.aml) file into the open project.")]
        public static ResponseJsonReport ImportDeviceConfigurationAml(
            [Description("Path to .aml file")] string amlPath,
            [Description("Optional log file path")] string logPath = "")
        {
            try { return ResponseJsonReport.Success(Portal.ImportDeviceConfigurationAml(amlPath, logPath)); }
            catch (Exception ex) { throw new McpException($"ImportDeviceConfigurationAml failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RetrieveProjectArchive"), Description("[L2][Project][Write] Retrieve (extract and open) a TIA Portal .zapXX project archive into a target folder.")]
        public static ResponseJsonReport RetrieveProjectArchive(
            [Description("Path to .zapXX archive")] string archivePath,
            [Description("Target directory where the project will be extracted")] string targetDirectory,
            [Description("Open the retrieved project after extraction (default true)")] bool openRetrieved = true)
        {
            try { return ResponseJsonReport.Success(Portal.RetrieveProjectArchive(archivePath, targetDirectory, openRetrieved)); }
            catch (Exception ex) { throw new McpException($"RetrieveProjectArchive failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListProjectLibraryTypes"), Description("[L2][Library] List all types and version counts in the open project's ProjectLibrary.")]
        public static ResponseJsonReport ListProjectLibraryTypes()
        {
            try { return ResponseJsonReport.Success(Portal.ListProjectLibraryTypes()); }
            catch (Exception ex) { throw new McpException($"ListProjectLibraryTypes failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "UpdateProjectLibraryInstances"), Description("[L2][Library][Write] Update project library instances to latest compatible versions.")]
        public static ResponseJsonReport UpdateProjectLibraryInstances()
        {
            try { return ResponseJsonReport.Success(Portal.UpdateProjectLibraryInstances()); }
            catch (Exception ex) { throw new McpException($"UpdateProjectLibraryInstances failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // --- T09: Certificates & UMAC CRUD ---

        [McpServerTool(Name = "ListPlcCertificates"), Description("[L2][Security] List TLS/OPC UA/WebServer certificates on a PLC device.")]
        public static ResponseJsonReport ListPlcCertificates([Description("Device name/path")] string devicePath)
        {
            try { return ResponseJsonReport.Success(Portal.ListPlcCertificates(devicePath)); }
            catch (Exception ex) { throw new McpException($"ListPlcCertificates failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreateProjectUser"), Description("[L2][Security][Write] Create a UMAC project user and optionally assign a role.")]
        public static ResponseJsonReport CreateProjectUser(
            [Description("User name")] string userName,
            [Description("User password")] string password,
            [Description("Optional role name")] string roleName = "")
        {
            try { return ResponseJsonReport.Success(Portal.CreateProjectUser(userName, password, roleName)); }
            catch (Exception ex) { throw new McpException($"CreateProjectUser failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RemoveProjectUser"), Description("[L2][Security][Write] Remove a UMAC user from the open project.")]
        public static ResponseJsonReport RemoveProjectUser([Description("User name")] string userName)
        {
            try { return ResponseJsonReport.Success(Portal.RemoveProjectUser(userName)); }
            catch (Exception ex) { throw new McpException($"RemoveProjectUser failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // --- T10: Tag Tables / Tags / User Constants CRUD & Multiuser (.als) ---
        // CreatePlcTagTable / DeletePlcTagTable are defined in McpServer.EverydayEdit.cs / McpServer.Deletion.cs

        [McpServerTool(Name = "UpsertPlcTag"), Description("[L2][PLC-Tags][Write] Create or update a PLC tag inside a tag table.")]
        public static ResponseJsonReport UpsertPlcTag(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Target tag table name")] string tableName,
            [Description("Tag name")] string tagName,
            [Description("Data type (e.g. 'Bool', 'Int', 'Real')")] string dataTypeName,
            [Description("Logical address (e.g. '%M0.0', '%IW4', '%QW2')")] string logicalAddress,
            [Description("Optional comment")] string comment = "",
            [Description("Optional tag table group path")] string groupPath = "")
        {
            try { return ResponseJsonReport.Success(Portal.UpsertPlcTag(softwarePath, tableName, tagName, dataTypeName, logicalAddress, comment, groupPath)); }
            catch (Exception ex) { throw new McpException($"UpsertPlcTag failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // DeletePlcTag is defined in McpServer.EverydayEdit.cs

        [McpServerTool(Name = "UpsertPlcUserConstant"), Description("[L2][PLC-Tags][Write] Create or update a PLC user constant inside a tag table.")]
        public static ResponseJsonReport UpsertPlcUserConstant(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Tag table name")] string tableName,
            [Description("User constant name")] string constantName,
            [Description("Data type (e.g. 'Int', 'Real')")] string dataTypeName,
            [Description("Constant value")] string value,
            [Description("Optional tag table group path")] string groupPath = "")
        {
            try { return ResponseJsonReport.Success(Portal.UpsertPlcUserConstant(softwarePath, tableName, constantName, dataTypeName, value, groupPath)); }
            catch (Exception ex) { throw new McpException($"UpsertPlcUserConstant failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeletePlcUserConstant"), Description("[L2][PLC-Tags][Write] Delete a PLC user constant from a tag table.")]
        public static ResponseJsonReport DeletePlcUserConstant(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Tag table name")] string tableName,
            [Description("User constant name")] string constantName,
            [Description("Optional tag table group path")] string groupPath = "")
        {
            try { return ResponseJsonReport.Success(Portal.DeletePlcUserConstant(softwarePath, tableName, constantName, groupPath)); }
            catch (Exception ex) { throw new McpException($"DeletePlcUserConstant failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListWatchAndForceTables"), Description("[L2][PLC-Tags] List Watch Tables and Force Tables in PLC software.")]
        public static ResponseJsonReport ListWatchAndForceTables([Description("softwarePath: e.g. 'PLC_1'")] string softwarePath = "PLC_1")
        {
            try { return ResponseJsonReport.Success(Portal.ListWatchAndForceTables(softwarePath)); }
            catch (Exception ex) { throw new McpException($"ListWatchAndForceTables failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetMultiuserSessionInfo"), Description("[L2][Multiuser] Check if the open project is a Multiuser LocalSession (.als), inspect marked objects / IsUpToDate, and optionally commit changes.")]
        public static ResponseJsonReport GetMultiuserSessionInfo(
            [Description("Commit local changes to server (default false)")] bool commitChanges = false,
            [Description("Optional commit comment")] string commitComment = "")
        {
            try { return ResponseJsonReport.Success(Portal.GetMultiuserSessionInfo(commitChanges, commitComment)); }
            catch (Exception ex) { throw new McpException($"GetMultiuserSessionInfo failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // --- T12: OPC UA Browse / Authenticated Read ---

        [McpServerTool(Name = "BrowseOpcUaNodes"), Description("[L2][Runtime][OPCUA] Browse OPC UA address space nodes on a PLC (e.g. root 'i=85' or 'ns=3;s=DataBlocksGlobal'). Supports optional username/password.")]
        public static ResponseJsonReport BrowseOpcUaNodes(
            [Description("OPC UA endpoint URL, e.g. 'opc.tcp://192.168.0.1:4840'")] string endpointUrl,
            [Description("Root NodeId to browse (default 'i=85' Objects folder)")] string rootNodeId = "i=85",
            [Description("Optional username for UserNameIdentity")] string username = "",
            [Description("Optional password for UserNameIdentity")] string password = "",
            [Description("Timeout in ms (default 5000)")] int timeoutMs = 5000)
        {
            try { return ResponseJsonReport.Success(TiaMcpServer.Runtime.OpcUaLiveReader.BrowseNodes(endpointUrl, rootNodeId, username, password, timeoutMs)); }
            catch (Exception ex) { throw new McpException($"BrowseOpcUaNodes failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
