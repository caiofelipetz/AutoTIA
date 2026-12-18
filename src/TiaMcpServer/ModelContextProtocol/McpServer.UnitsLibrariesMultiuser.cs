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
        [McpServerTool(Name = "CreateSoftwareUnit"), Description("[L2][PLC-Units][Write] Create a new Software Unit in PLC software.")]
        public static ResponseJsonReport CreateSoftwareUnit(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("New Software Unit name")] string unitName)
        {
            try { return ResponseJsonReport.Success(Portal.CreateSoftwareUnit(softwarePath, unitName)); }
            catch (Exception ex) { throw new McpException($"CreateSoftwareUnit failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeleteSoftwareUnit"), Description("[L2][PLC-Units][Destructive] Delete a Software Unit from PLC software. Defaults to dryRun=true.")]
        public static ResponseJsonReport DeleteSoftwareUnit(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Software Unit name")] string unitName,
            [Description("Preview without deleting (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.DeleteSoftwareUnit(softwarePath, unitName, dryRun)); }
            catch (Exception ex) { throw new McpException($"DeleteSoftwareUnit failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PublishSoftwareUnitObject"), Description("[L2][PLC-Units][Write] Set UnitAccessType (Published/Unpublished) on a block inside a Software Unit.")]
        public static ResponseJsonReport PublishSoftwareUnitObject(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Software Unit name")] string unitName,
            [Description("Block name inside the unit")] string blockName,
            [Description("true for Published, false for Unpublished (default true)")] bool publish = true)
        {
            try { return ResponseJsonReport.Success(Portal.PublishSoftwareUnitObject(softwarePath, unitName, blockName, publish)); }
            catch (Exception ex) { throw new McpException($"PublishSoftwareUnitObject failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetUnitRelations"), Description("[L1][PLC-Units] List relations configured on a Software Unit.")]
        public static ResponseJsonReport GetUnitRelations(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Software Unit name")] string unitName)
        {
            try { return ResponseJsonReport.Success(Portal.GetUnitRelations(softwarePath, unitName)); }
            catch (Exception ex) { throw new McpException($"GetUnitRelations failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ManageUnitRelation"), Description("[L2][PLC-Units][Write] Create or delete a Software Unit relation (SoftwareUnit, NonUnitDB, TODB).")]
        public static ResponseJsonReport ManageUnitRelation(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Software Unit name")] string unitName,
            [Description("Action: create | delete")] string action,
            [Description("Related object name (unit, DB, or TO)")] string relatedObject,
            [Description("UnitRelationType: SoftwareUnit | NonUnitDB | TODB (default 'SoftwareUnit')")] string relationType = "SoftwareUnit")
        {
            try { return ResponseJsonReport.Success(Portal.ManageUnitRelation(softwarePath, unitName, action, relatedObject, relationType)); }
            catch (Exception ex) { throw new McpException($"ManageUnitRelation failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CheckLibraryUpdates"), Description("[L1][Library] Run ProjectLibrary.UpdateCheck on the open project.")]
        public static ResponseJsonReport CheckLibraryUpdates()
        {
            try { return ResponseJsonReport.Success(Portal.CheckLibraryUpdates()); }
            catch (Exception ex) { throw new McpException($"CheckLibraryUpdates failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "HarmonizeProjectLibrary"), Description("[L2][Library][Write] Harmonize project objects with the ProjectLibrary via HarmonizeProject.")]
        public static ResponseJsonReport HarmonizeProjectLibrary()
        {
            try { return ResponseJsonReport.Success(Portal.HarmonizeProjectLibrary()); }
            catch (Exception ex) { throw new McpException($"HarmonizeProjectLibrary failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CleanUpProjectLibrary"), Description("[L2][Library][Write] Clean up unused type versions or unused types in ProjectLibrary via CleanUpLibrary.")]
        public static ResponseJsonReport CleanUpProjectLibrary(
            [Description("Delete unused types completely instead of only unused versions (default false)")] bool deleteUnusedTypes = false)
        {
            try { return ResponseJsonReport.Success(Portal.CleanUpProjectLibrary(deleteUnusedTypes)); }
            catch (Exception ex) { throw new McpException($"CleanUpProjectLibrary failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListMultiuserServers"), Description("[L1][Multiuser] List TIA Project Servers configured in the current TIA Portal instance.")]
        public static ResponseJsonReport ListMultiuserServers()
        {
            try { return ResponseJsonReport.Success(Portal.ListMultiuserServers()); }
            catch (Exception ex) { throw new McpException($"ListMultiuserServers failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "OpenMultiuserLocalSession"), Description("[L1][Multiuser] Open a Multiuser LocalSession (.als) in TIA Portal.")]
        public static ResponseJsonReport OpenMultiuserLocalSession(
            [Description("Full path to the .als LocalSession file")] string localSessionPath)
        {
            try { return ResponseJsonReport.Success(Portal.OpenMultiuserLocalSession(localSessionPath)); }
            catch (Exception ex) { throw new McpException($"OpenMultiuserLocalSession failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetMultiuserLockStatus"), Description("[L1][Multiuser] Check lock status and lock owner of a ServerProject via LockStateProvider.")]
        public static ResponseJsonReport GetMultiuserLockStatus(
            [Description("ProjectServer name")] string serverName,
            [Description("ServerProject name")] string serverProjectName)
        {
            try { return ResponseJsonReport.Success(Portal.GetMultiuserLockStatus(serverName, serverProjectName)); }
            catch (Exception ex) { throw new McpException($"GetMultiuserLockStatus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreateMultiuserLocalSession"), Description("[L2][Multiuser][Write] Create a new Multiuser or Exclusive LocalSession from a ServerProject.")]
        public static ResponseJsonReport CreateMultiuserLocalSession(
            [Description("ProjectServer name")] string serverName,
            [Description("ServerProject name")] string serverProjectName,
            [Description("New LocalSession name")] string sessionName,
            [Description("Target directory for the LocalSession")] string targetDirectory,
            [Description("Create Exclusive session instead of Multiuser (default false)")] bool exclusive = false)
        {
            try { return ResponseJsonReport.Success(Portal.CreateMultiuserLocalSession(serverName, serverProjectName, sessionName, targetDirectory, exclusive)); }
            catch (Exception ex) { throw new McpException($"CreateMultiuserLocalSession failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeleteMultiuserLocalSession"), Description("[L2][Multiuser][Destructive] Delete a LocalSession from a Multiuser ProjectServer. Defaults to dryRun=true.")]
        public static ResponseJsonReport DeleteMultiuserLocalSession(
            [Description("ProjectServer name")] string serverName,
            [Description("ServerProject name")] string serverProjectName,
            [Description("LocalSession name")] string sessionName,
            [Description("Preview without deleting (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.DeleteMultiuserLocalSession(serverName, serverProjectName, sessionName, dryRun)); }
            catch (Exception ex) { throw new McpException($"DeleteMultiuserLocalSession failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
