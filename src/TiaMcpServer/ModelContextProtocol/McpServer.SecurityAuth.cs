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
        [McpServerTool(Name = "GetBlockProtectionStatus"), Description("[L2][Security] Check whether a PLC block has Know-How Protection enabled.")]
        public static ResponseJsonReport GetBlockProtectionStatus(
            [Description("PLC software path (e.g. 'PLC_1/Program blocks')")] string softwarePath,
            [Description("Block name")] string blockName)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.GetBlockProtectionStatus(softwarePath, blockName));
            }
            catch (Exception ex)
            {
                throw new McpException($"GetBlockProtectionStatus failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "ProtectPlcBlock"), Description("[L2][Security][Write] Apply Know-How Protection to a PLC block using a password.")]
        public static ResponseJsonReport ProtectPlcBlock(
            [Description("PLC software path")] string softwarePath,
            [Description("Block name")] string blockName,
            [Description("Know-How Protection password")] string password)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.ProtectPlcBlock(softwarePath, blockName, password));
            }
            catch (Exception ex)
            {
                throw new McpException($"ProtectPlcBlock failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "UnprotectPlcBlock"), Description("[L2][Security][Write] Remove Know-How Protection from a PLC block using its password.")]
        public static ResponseJsonReport UnprotectPlcBlock(
            [Description("PLC software path")] string softwarePath,
            [Description("Block name")] string blockName,
            [Description("Know-How Protection password")] string password)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.UnprotectPlcBlock(softwarePath, blockName, password));
            }
            catch (Exception ex)
            {
                throw new McpException($"UnprotectPlcBlock failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "GetSafetyStatus"), Description("[L2][Safety] Check whether the F-CPU offline safety program has a password set and whether it is currently logged in.")]
        public static ResponseJsonReport GetSafetyStatus([Description("PLC software path")] string softwarePath)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.GetSafetyStatus(softwarePath));
            }
            catch (Exception ex)
            {
                throw new McpException($"GetSafetyStatus failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "LoginSafetyOfflineProgram"), Description("[L2][Safety][Write] Log in to the F-CPU Safety offline program using the Safety password.")]
        public static ResponseJsonReport LoginSafetyOfflineProgram(
            [Description("PLC software path")] string softwarePath,
            [Description("Safety offline program password")] string password)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.LoginSafetyOfflineProgram(softwarePath, password));
            }
            catch (Exception ex)
            {
                throw new McpException($"LoginSafetyOfflineProgram failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "LogoffSafetyOfflineProgram"), Description("[L2][Safety][Write] Log off from the F-CPU Safety offline program.")]
        public static ResponseJsonReport LogoffSafetyOfflineProgram([Description("PLC software path")] string softwarePath)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.LogoffSafetyOfflineProgram(softwarePath));
            }
            catch (Exception ex)
            {
                throw new McpException($"LogoffSafetyOfflineProgram failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "ListSafetyRuntimeGroups"), Description("[L2][Safety] List F-Runtime Groups configured on the F-CPU.")]
        public static ResponseJsonReport ListSafetyRuntimeGroups([Description("PLC software path")] string softwarePath)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.ListSafetyRuntimeGroups(softwarePath));
            }
            catch (Exception ex)
            {
                throw new McpException($"ListSafetyRuntimeGroups failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "GetSafetySignatures"), Description("[L2][Safety] Read F-Program collective signatures (hex) on the F-CPU.")]
        public static ResponseJsonReport GetSafetySignatures([Description("PLC software path")] string softwarePath)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.GetSafetySignatures(softwarePath));
            }
            catch (Exception ex)
            {
                throw new McpException($"GetSafetySignatures failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "OpenProjectWithCredentials"), Description("[L1][Security][Write] Open a UMAC-protected TIA Portal project (.apXX) supplying userName, password, and userType ('Project' or 'Global').")]
        public static ResponseJsonReport OpenProjectWithCredentials(
            [Description("Full path to .apXX project file")] string projectPath,
            [Description("UMAC username")] string userName,
            [Description("UMAC password")] string password,
            [Description("'Project' (default) or 'Global'")] string userType = "Project",
            [Description("Close currently open project first")] bool closeForeignProject = false)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.OpenProjectWithCredentials(projectPath, userName, password, userType, closeForeignProject));
            }
            catch (Exception ex)
            {
                throw new McpException($"OpenProjectWithCredentials failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "ProtectProjectWithAdmin"), Description("[L2][Security][Write] Enable UMAC protection on the open project by creating the initial project administrator.")]
        public static ResponseJsonReport ProtectProjectWithAdmin(
            [Description("Administrator username")] string userName,
            [Description("Administrator password")] string password)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.ProtectProjectWithAdmin(userName, password));
            }
            catch (Exception ex)
            {
                throw new McpException($"ProtectProjectWithAdmin failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "ListProjectUsers"), Description("[L2][Security] List UMAC project users configured in the open project.")]
        public static ResponseJsonReport ListProjectUsers()
        {
            try
            {
                return ResponseJsonReport.Success(Portal.ListProjectUsers());
            }
            catch (Exception ex)
            {
                throw new McpException($"ListProjectUsers failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
