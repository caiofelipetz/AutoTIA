/*
 * MIT License
 *
 * Copyright (c) 2026 Łukasz Czarnacki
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
        [McpServerTool(Name = "GetProjectLanguages"), Description("[L1][Project] Get editing, reference, active, and available languages for the open TIA Portal project.")]
        public static ResponseJsonReport GetProjectLanguages()
        {
            try { return ResponseJsonReport.Success(Portal.GetProjectLanguages()); }
            catch (Exception ex) { throw new McpException($"GetProjectLanguages failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetProjectLanguages"), Description("[L2][Project][Write] Update active, editing, and/or reference languages on the open TIA Portal project (e.g. 'en-US', 'de-DE', 'pt-BR').")]
        public static ResponseJsonReport SetProjectLanguages(
            [Description("Optional list of culture names to keep active (e.g. ['en-US','pt-BR'])")] string[]? activeLanguages = null,
            [Description("Optional editing language culture name (e.g. 'en-US')")] string? editingLanguage = null,
            [Description("Optional reference language culture name (e.g. 'en-US')")] string? referenceLanguage = null)
        {
            try { return ResponseJsonReport.Success(Portal.SetProjectLanguages(activeLanguages, editingLanguage, referenceLanguage)); }
            catch (Exception ex) { throw new McpException($"SetProjectLanguages failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetProjectHistory"), Description("[L1][Project] Read project history entries from the open TIA Portal project.")]
        public static ResponseJsonReport GetProjectHistory(
            [Description("Maximum number of entries to return (1..1000, default 200)")] int maxEntries = 200)
        {
            try { return ResponseJsonReport.Success(Portal.GetProjectHistory(maxEntries)); }
            catch (Exception ex) { throw new McpException($"GetProjectHistory failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ExportProjectTexts"), Description("[L2][Project][File] Export multilingual project texts from the open TIA Portal project to an .xlsx workbook.")]
        public static ResponseJsonReport ExportProjectTexts(
            [Description("Destination .xlsx file path")] string filePath,
            [Description("Source culture name (e.g. 'en-US')")] string sourceCulture,
            [Description("Target culture name (e.g. 'pt-BR')")] string targetCulture)
        {
            try { return ResponseJsonReport.Success(Portal.ExportProjectTexts(filePath, sourceCulture, targetCulture)); }
            catch (Exception ex) { throw new McpException($"ExportProjectTexts failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ImportProjectTexts"), Description("[L2][Project][Write] Import translated project texts from an .xlsx workbook back into the open TIA Portal project.")]
        public static ResponseJsonReport ImportProjectTexts(
            [Description("Source .xlsx file path")] string filePath,
            [Description("Whether to update source language texts too (default false)")] bool updateSourceLanguage = false)
        {
            try { return ResponseJsonReport.Success(Portal.ImportProjectTexts(filePath, updateSourceLanguage)); }
            catch (Exception ex) { throw new McpException($"ImportProjectTexts failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
