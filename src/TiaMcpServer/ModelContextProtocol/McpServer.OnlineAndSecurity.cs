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
        [McpServerTool(Name = "UploadStationFromPlc"), Description("[L2][Online][Write] Upload a PLC station from an online CPU into the open TIA Portal project via StationUploadProvider. Defaults to dryRun=true.")]
        public static ResponseJsonReport UploadStationFromPlc(
            [Description("PLC IP address")] string ipAddress,
            [Description("PC interface name (default 'PLCSIM')")] string pcInterfaceName = "PLCSIM",
            [Description("Connection mode (default 'PN/IE')")] string modeName = "PN/IE",
            [Description("PC interface number (default 1)")] int interfaceNumber = 1,
            [Description("Preview without uploading (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.UploadStationFromPlc(ipAddress, pcInterfaceName, modeName, interfaceNumber, dryRun)); }
            catch (Exception ex) { throw new McpException($"UploadStationFromPlc failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetBlockFingerprint"), Description("[L1][PLC-Blocks] Read the offline FingerprintProvider hash of a PLC block.")]
        public static ResponseJsonReport GetBlockFingerprint(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Block name")] string blockName)
        {
            try { return ResponseJsonReport.Success(Portal.GetBlockFingerprint(softwarePath, blockName)); }
            catch (Exception ex) { throw new McpException($"GetBlockFingerprint failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ComparePlcHardware"), Description("[L1][Online] Compare offline vs online hardware configuration for a PLC device via OnlineProvider.")]
        public static ResponseJsonReport ComparePlcHardware(
            [Description("Device name or path")] string devicePath)
        {
            try { return ResponseJsonReport.Success(Portal.ComparePlcHardware(devicePath)); }
            catch (Exception ex) { throw new McpException($"ComparePlcHardware failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetPlcMasterSecret"), Description("[L2][Security][Write] Set or delete the PLC Master Secret on a CPU via PlcMasterSecretConfigurator.")]
        public static ResponseJsonReport SetPlcMasterSecret(
            [Description("Device name or path")] string devicePath,
            [Description("Master secret password (ignored if deleteExisting=true)")] string password = "",
            [Description("Delete existing master secret instead of setting (default false)")] bool deleteExisting = false)
        {
            try { return ResponseJsonReport.Success(Portal.SetPlcMasterSecret(devicePath, password, deleteExisting)); }
            catch (Exception ex) { throw new McpException($"SetPlcMasterSecret failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetPlcAccessLevel"), Description("[L2][Security][Write] Configure CPU access protection level (e.g. FullAccess, ReadAccess, HmiAccess, NoAccess) and optional password.")]
        public static ResponseJsonReport SetPlcAccessLevel(
            [Description("Device name or path")] string devicePath,
            [Description("PlcAccessLevel enum name")] string accessLevel,
            [Description("Optional password for the access level")] string? password = null)
        {
            try { return ResponseJsonReport.Success(Portal.SetPlcAccessLevel(devicePath, accessLevel, password)); }
            catch (Exception ex) { throw new McpException($"SetPlcAccessLevel failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "UnprotectProject"), Description("[L2][Security][Write] Remove UMAC protection from the open TIA Portal project.")]
        public static ResponseJsonReport UnprotectProject(
            [Description("UMAC admin user name")] string userName,
            [Description("UMAC admin password")] string password)
        {
            try { return ResponseJsonReport.Success(Portal.UnprotectProject(userName, password)); }
            catch (Exception ex) { throw new McpException($"UnprotectProject failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListUmacRoles"), Description("[L1][Security] List UMAC roles configured in the open TIA Portal project.")]
        public static ResponseJsonReport ListUmacRoles()
        {
            try { return ResponseJsonReport.Success(Portal.ListUmacRoles()); }
            catch (Exception ex) { throw new McpException($"ListUmacRoles failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreateUmacRole"), Description("[L2][Security][Write] Create a new UMAC role in the open TIA Portal project.")]
        public static ResponseJsonReport CreateUmacRole(
            [Description("New UMAC role name")] string roleName,
            [Description("Optional role comment")] string? comment = null)
        {
            try { return ResponseJsonReport.Success(Portal.CreateUmacRole(roleName, comment)); }
            catch (Exception ex) { throw new McpException($"CreateUmacRole failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "AssignUmacRoleToUser"), Description("[L2][Security][Write] Assign an existing UMAC role to a UMAC project user.")]
        public static ResponseJsonReport AssignUmacRoleToUser(
            [Description("UMAC user name")] string userName,
            [Description("UMAC role name")] string roleName)
        {
            try { return ResponseJsonReport.Success(Portal.AssignUmacRoleToUser(userName, roleName)); }
            catch (Exception ex) { throw new McpException($"AssignUmacRoleToUser failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PrintSafetySummary"), Description("[L2][Safety][File] Generate an official Safety Printout PDF for an F-CPU via SafetyPrintout.Print (MicrosoftPrintToPdf).")]
        public static ResponseJsonReport PrintSafetySummary(
            [Description("F-CPU device name or path")] string devicePath,
            [Description("Destination PDF file path")] string outputPdfPath,
            [Description("Use Compact printout instead of All (default false)")] bool compact = false)
        {
            try { return ResponseJsonReport.Success(Portal.PrintSafetySummary(devicePath, outputPdfPath, compact)); }
            catch (Exception ex) { throw new McpException($"PrintSafetySummary failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetSafetySettings"), Description("[L1][Safety] Read SafetyAdministration.Settings properties on an F-CPU.")]
        public static ResponseJsonReport GetSafetySettings(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath)
        {
            try { return ResponseJsonReport.Success(Portal.GetSafetySettings(softwarePath)); }
            catch (Exception ex) { throw new McpException($"GetSafetySettings failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
