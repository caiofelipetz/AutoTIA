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
        [McpServerTool(Name = "ListHmiClassicResources"), Description("[L1][HMI] List TextLists, GraphicLists, Cycles, VBScripts, ScreenTemplates, Popups, and SlideIns on Classic WinCC HmiTarget.")]
        public static ResponseJsonReport ListHmiClassicResources(
            [Description("HMI software path")] string softwarePath)
        {
            try { return ResponseJsonReport.Success(Portal.ListHmiClassicResources(softwarePath)); }
            catch (Exception ex) { throw new McpException($"ListHmiClassicResources failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListHmiUnifiedResources"), Description("[L1][HMI] List AnalogAlarms, AlarmClasses, DataLogs, AlarmLogs, LoggingTags, Scripts, and PlantView/RuntimeSettings on WinCC Unified HmiSoftware.")]
        public static ResponseJsonReport ListHmiUnifiedResources(
            [Description("Unified HMI software path")] string softwarePath)
        {
            try { return ResponseJsonReport.Success(Portal.ListHmiUnifiedResources(softwarePath)); }
            catch (Exception ex) { throw new McpException($"ListHmiUnifiedResources failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ExportHmiClassicResource"), Description("[L1][HMI][File] Export a Classic WinCC TextList, GraphicList, VBScript, or ScreenTemplate to XML.")]
        public static ResponseJsonReport ExportHmiClassicResource(
            [Description("HMI software path")] string softwarePath,
            [Description("Resource kind: textlist | graphiclist | vbscript | screentemplate")] string resourceKind,
            [Description("Resource name")] string resourceName,
            [Description("Destination XML file path")] string exportPath)
        {
            try { return ResponseJsonReport.Success(Portal.ExportHmiClassicResource(softwarePath, resourceKind, resourceName, exportPath)); }
            catch (Exception ex) { throw new McpException($"ExportHmiClassicResource failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetHmiScriptContent"), Description("[L1][HMI] Read the source code of a Classic VBScript or Unified script module via XML export.")]
        public static ResponseJsonReport GetHmiScriptContent(
            [Description("HMI software path")] string softwarePath,
            [Description("Script name")] string scriptName)
        {
            try { return ResponseJsonReport.Success(Portal.GetHmiScriptContent(softwarePath, scriptName)); }
            catch (Exception ex) { throw new McpException($"GetHmiScriptContent failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ModifyHmiScript"), Description("[L2][HMI][Write] Update the SourceCode of an existing Classic WinCC VBScript via XML export/modify/import.")]
        public static ResponseJsonReport ModifyHmiScript(
            [Description("HMI software path")] string softwarePath,
            [Description("VBScript name")] string scriptName,
            [Description("New VBScript source code")] string newSourceCode)
        {
            try { return ResponseJsonReport.Success(Portal.ModifyHmiScript(softwarePath, scriptName, newSourceCode)); }
            catch (Exception ex) { throw new McpException($"ModifyHmiScript failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
