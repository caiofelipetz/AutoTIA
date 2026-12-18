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
        [McpServerTool(Name = "CreateTechnologyObject"), Description("[L2][PLC-TO][Write] Create a Technology Object (e.g. 'TO_PositioningAxis', 'PID_Compact') in the PLC.")]
        public static ResponseJsonReport CreateTechnologyObject(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Technology Object name")] string name,
            [Description("Type identifier (e.g. 'PID_Compact', 'TO_PositioningAxis')")] string typeIdentifier,
            [Description("System library version (e.g. '2.3', '6.0')")] string version)
        {
            try { return ResponseJsonReport.Success(Portal.CreateTechnologyObject(softwarePath, name, typeIdentifier, version)); }
            catch (Exception ex) { throw new McpException($"CreateTechnologyObject failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeleteTechnologyObject"), Description("[L2][PLC-TO][Destructive] Delete a Technology Object from the PLC. Defaults to dryRun=true.")]
        public static ResponseJsonReport DeleteTechnologyObject(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Technology Object name")] string name,
            [Description("Preview without deleting (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.DeleteTechnologyObject(softwarePath, name, dryRun)); }
            catch (Exception ex) { throw new McpException($"DeleteTechnologyObject failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetTechnologyObjectParameters"), Description("[L1][PLC-TO] Read parameters of a Technology Object (specific parameterNames or up to maxItems).")]
        public static ResponseJsonReport GetTechnologyObjectParameters(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Technology Object name")] string name,
            [Description("Optional list of specific parameter names (e.g. ['Config.InputUpperLimit'])")] string[]? parameterNames = null,
            [Description("Max parameters to return when parameterNames is omitted (default 100)")] int maxItems = 100)
        {
            try { return ResponseJsonReport.Success(Portal.GetTechnologyObjectParameters(softwarePath, name, parameterNames, maxItems)); }
            catch (Exception ex) { throw new McpException($"GetTechnologyObjectParameters failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetTechnologyObjectParameter"), Description("[L2][PLC-TO][Write] Update a parameter value on a Technology Object.")]
        public static ResponseJsonReport SetTechnologyObjectParameter(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Technology Object name")] string name,
            [Description("Parameter name (e.g. 'Config.InputUpperLimit')")] string parameterName,
            [Description("New parameter value text")] string valueText)
        {
            try { return ResponseJsonReport.Success(Portal.SetTechnologyObjectParameter(softwarePath, name, parameterName, valueText)); }
            catch (Exception ex) { throw new McpException($"SetTechnologyObjectParameter failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CompileTechnologyObject"), Description("[L2][PLC-TO][Write] Compile a single Technology Object via ICompilable.")]
        public static ResponseJsonReport CompileTechnologyObject(
            [Description("PLC software path, e.g. 'PLC_1'")] string softwarePath,
            [Description("Technology Object name")] string name)
        {
            try { return ResponseJsonReport.Success(Portal.CompileTechnologyObject(softwarePath, name)); }
            catch (Exception ex) { throw new McpException($"CompileTechnologyObject failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
