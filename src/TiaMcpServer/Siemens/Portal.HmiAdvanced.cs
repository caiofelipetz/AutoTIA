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

using Siemens.Engineering;
using Siemens.Engineering.Hmi;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        private static List<string> ReadNamedItems(object? container, string? subProp = null)
        {
            var names = new List<string>();
            if (container == null) return names;
            object? target = subProp == null ? container : TryGetPropertyValue(container, subProp);
            if (target is IEnumerable en)
            {
                foreach (var item in en)
                {
                    if (item == null) continue;
                    var n = TryGetPropertyValue(item, "Name")?.ToString() ?? item.ToString();
                    if (!string.IsNullOrEmpty(n)) names.Add(n);
                }
            }
            return names;
        }

        public string ListHmiClassicResources(string softwarePath)
        {
            return RunOnSta(() =>
            {
                var sw = RequireHmiSoftware(softwarePath);
                if (sw is not HmiTarget classic)
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"'{softwarePath}' is {HmiSoftwareKind(sw)}, not a Classic HmiTarget.");

                var textLists = ReadNamedItems(TryGetPropertyValue(classic, "TextLists"));
                var graphicLists = ReadNamedItems(TryGetPropertyValue(classic, "GraphicLists"));
                var cycles = ReadNamedItems(TryGetPropertyValue(classic, "Cycles"));
                var vbScripts = ReadNamedItems(TryGetPropertyValue(classic, "VBScriptFolder"), "VBScripts");
                var templates = ReadNamedItems(TryGetPropertyValue(classic, "ScreenTemplateFolder"), "ScreenTemplates");
                var popUps = ReadNamedItems(TryGetPropertyValue(classic, "ScreenPopupFolder"), "ScreenPopups");
                var slideIns = ReadNamedItems(TryGetPropertyValue(classic, "ScreenSlideinFolder"), "ScreenSlideins");

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    softwareKind = "Classic",
                    textLists,
                    graphicLists,
                    cycles,
                    vbScripts,
                    screenTemplates = templates,
                    screenPopups = popUps,
                    screenSlideins = slideIns,
                });
            });
        }

        public string ListHmiUnifiedResources(string softwarePath)
        {
            return RunOnSta(() =>
            {
                var sw = RequireHmiSoftware(softwarePath);
                if (!IsUnifiedHmiSoftware(sw))
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"'{softwarePath}' is {HmiSoftwareKind(sw)}, not Unified HmiSoftware.");

                var analogAlarms = ReadNamedItems(TryGetPropertyValue(sw, "AnalogAlarms"));
                var alarmClasses = ReadNamedItems(TryGetPropertyValue(sw, "AlarmClasses"));
                var dataLogs = ReadNamedItems(TryGetPropertyValue(sw, "DataLogs"));
                var alarmLogs = ReadNamedItems(TryGetPropertyValue(sw, "AlarmLogs"));
                var loggingTags = ReadNamedItems(TryGetPropertyValue(sw, "LoggingTags"));
                var scripts = ReadNamedItems(TryGetPropertyValue(sw, "Scripts"));
                var hasRuntimeSettings = TryGetPropertyValue(sw, "RuntimeSettings") != null;
                var hasAuditTrail = TryGetPropertyValue(sw, "AuditTrail") != null;
                var hasPlantView = TryGetServiceByTypeName(sw, "Siemens.Engineering.HmiUnified.CommonPlantModel.PlantView, Siemens.Engineering.WinCCUnified") != null
                    || TryGetPropertyValue(sw, "PlantModel") != null;

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    softwareKind = "Unified",
                    analogAlarms,
                    alarmClasses,
                    dataLogs,
                    alarmLogs,
                    loggingTags,
                    scripts,
                    hasRuntimeSettings,
                    hasAuditTrail,
                    hasPlantView,
                });
            });
        }

        public string ExportHmiClassicResource(string softwarePath, string resourceKind, string resourceName, string exportPath)
        {
            return RunOnSta(() =>
            {
                if (string.IsNullOrWhiteSpace(exportPath))
                    throw new ArgumentException("exportPath is required.");
                var sw = RequireHmiSoftware(softwarePath);
                if (sw is not HmiTarget classic)
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"'{softwarePath}' is {HmiSoftwareKind(sw)}, not a Classic HmiTarget.");

                object? folder = (resourceKind ?? string.Empty).Trim().ToLowerInvariant() switch
                {
                    "textlist" => TryGetPropertyValue(classic, "TextLists"),
                    "graphiclist" => TryGetPropertyValue(classic, "GraphicLists"),
                    "vbscript" => TryGetPropertyValue(TryGetPropertyValue(classic, "VBScriptFolder"), "VBScripts"),
                    "screentemplate" => TryGetPropertyValue(TryGetPropertyValue(classic, "ScreenTemplateFolder"), "ScreenTemplates"),
                    _ => throw new ArgumentException($"Unsupported resourceKind '{resourceKind}'. Use textlist, graphiclist, vbscript, or screentemplate."),
                };

                var item = folder?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(folder, new object[] { resourceName })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"{resourceKind} '{resourceName}' not found in '{softwarePath}'.");

                var fi = new FileInfo(Path.GetFullPath(exportPath));
                fi.Directory?.Create();
                if (fi.Exists) fi.Delete();

                var exportM = item.GetType().GetMethod("Export", new[] { typeof(FileInfo), typeof(ExportOptions) })
                    ?? item.GetType().GetMethod("Export", new[] { typeof(FileInfo) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"{resourceKind}.Export not available.");
                var ps = exportM.GetParameters();
                exportM.Invoke(item, ps.Length == 2 ? new object[] { fi, ExportOptions.WithDefaults } : new object[] { fi });
                fi.Refresh();

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    resourceKind,
                    resourceName,
                    exportPath = fi.FullName,
                    exists = fi.Exists,
                    sizeBytes = fi.Exists ? fi.Length : 0,
                });
            });
        }

        public string GetHmiScriptContent(string softwarePath, string scriptName)
        {
            return RunOnSta(() =>
            {
                var sw = RequireHmiSoftware(softwarePath);
                object? scriptObj = null;
                string kind;

                if (sw is HmiTarget classic)
                {
                    kind = "Classic";
                    var vbs = TryGetPropertyValue(TryGetPropertyValue(classic, "VBScriptFolder"), "VBScripts");
                    scriptObj = vbs?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(vbs, new object[] { scriptName });
                }
                else
                {
                    kind = "Unified";
                    var scripts = TryGetPropertyValue(sw, "Scripts");
                    scriptObj = scripts?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(scripts, new object[] { scriptName });
                }

                if (scriptObj == null)
                    throw new PortalException(PortalErrorCode.NotFound, $"HMI script '{scriptName}' not found in '{softwarePath}'.");

                var tmp = new FileInfo(Path.Combine(Path.GetTempPath(), $"autotia_hmiscript_{Guid.NewGuid():N}.xml"));
                try
                {
                    var exportM = scriptObj.GetType().GetMethod("Export", new[] { typeof(FileInfo), typeof(ExportOptions) })
                        ?? scriptObj.GetType().GetMethod("Export", new[] { typeof(FileInfo) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Script.Export not available.");
                    var ps = exportM.GetParameters();
                    exportM.Invoke(scriptObj, ps.Length == 2 ? new object[] { tmp, ExportOptions.WithDefaults } : new object[] { tmp });
                    string xml = File.ReadAllText(tmp.FullName);
                    string? sourceCode = null;
                    try
                    {
                        var doc = System.Xml.Linq.XDocument.Parse(xml);
                        sourceCode = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "SourceCode")?.Value;
                    }
                    catch { }

                    return JsonSerializer.Serialize(new
                    {
                        softwarePath,
                        softwareKind = kind,
                        scriptName,
                        sourceCode,
                        rawXml = sourceCode == null ? xml : null,
                    });
                }
                finally
                {
                    try { if (tmp.Exists) tmp.Delete(); } catch { }
                }
            });
        }

        public string ModifyHmiScript(string softwarePath, string scriptName, string newSourceCode)
        {
            return RunOnSta(() =>
            {
                var sw = RequireHmiSoftware(softwarePath);
                if (sw is not HmiTarget classic)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ModifyHmiScript supports Classic HmiTarget VBScripts (for Unified scripts use SetUnifiedHmiButtonEventScriptCode).");

                var folder = TryGetPropertyValue(classic, "VBScriptFolder");
                var vbs = TryGetPropertyValue(folder, "VBScripts")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "VBScripts collection not found.");
                var scriptObj = vbs.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(vbs, new object[] { scriptName })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"VBScript '{scriptName}' not found in '{softwarePath}'.");

                var tmp = new FileInfo(Path.Combine(Path.GetTempPath(), $"autotia_hmiscript_mod_{Guid.NewGuid():N}.xml"));
                try
                {
                    var exportM = scriptObj.GetType().GetMethod("Export", new[] { typeof(FileInfo), typeof(ExportOptions) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "VBScript.Export not available.");
                    exportM.Invoke(scriptObj, new object[] { tmp, ExportOptions.WithDefaults });

                    var doc = System.Xml.Linq.XDocument.Load(tmp.FullName);
                    var srcElem = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "SourceCode")
                        ?? throw new PortalException(PortalErrorCode.OpennessError, "Could not locate <SourceCode> element in exported VBScript XML.");
                    srcElem.Value = newSourceCode;
                    doc.Save(tmp.FullName);

                    var importM = vbs.GetType().GetMethod("Import", new[] { typeof(FileInfo), typeof(ImportOptions) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "VBScripts.Import not available.");
                    importM.Invoke(vbs, new object[] { tmp, ImportOptions.Override });

                    return JsonSerializer.Serialize(new
                    {
                        softwarePath,
                        scriptName,
                        modified = true,
                        sourceLength = newSourceCode.Length,
                    });
                }
                finally
                {
                    try { if (tmp.Exists) tmp.Delete(); } catch { }
                }
            });
        }
    }
}
