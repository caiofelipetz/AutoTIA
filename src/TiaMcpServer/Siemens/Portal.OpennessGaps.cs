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
using Siemens.Engineering.SW;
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
        public string RunSystemTest(string? testCaseName = null)
        {
            return RunOnSta(() =>
            {
                var ts = ResolveTestSuiteService();
                var sysGroup = TryGetPropertyValue(ts, "SystemTestGroup")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TestSuiteService.SystemTestGroup not found.");
                var testCases = TryGetPropertyValue(sysGroup, "TestCases");
                int count = 0;
                if (testCases is IEnumerable en)
                {
                    foreach (var _ in en) count++;
                }
                if (count == 0)
                {
                    return JsonSerializer.Serialize(new
                    {
                        skipped = true,
                        reason = "SystemTestGroup.TestCases is empty (avoids TIA NullReferenceException on empty Run).",
                    });
                }

                var executor = TryGetServiceByTypeName(sysGroup, "Siemens.Engineering.TestSuite.SystemTest.SystemTestExecutor, Siemens.Engineering.TestSuite")
                    ?? TryGetServiceByTypeName(sysGroup, "Siemens.Engineering.TestSuite.ApplicationTest.TestCaseExecutor, Siemens.Engineering.TestSuite")
                    ?? TryGetServiceByTypeName(sysGroup, "Siemens.Engineering.TestSuite.SystemTest.SystemTestExecutor, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SystemTestExecutor service not found.");

                object target = sysGroup;
                if (!string.IsNullOrWhiteSpace(testCaseName))
                {
                    target = testCases?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(testCases, new object[] { testCaseName })
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"SystemTest TestCase '{testCaseName}' not found.");
                }

                var runM = executor.GetType().GetMethod("Run", new[] { target.GetType() })
                    ?? executor.GetType().GetMethods().FirstOrDefault(m => m.Name == "Run" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsInstanceOfType(target))
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SystemTest Run method not found.");

                var res = runM.Invoke(executor, new[] { target });
                return JsonSerializer.Serialize(new { testCaseName, result = SummarizeTestResults(res) });
            });
        }

        public string EnsureUnifiedHmiLog(string softwarePath, string logKind, string logName)
        {
            if (string.IsNullOrWhiteSpace(logName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "logName is required.");

            string kind = (logKind ?? "").Trim().ToLowerInvariant();
            string propName = kind switch
            {
                "data" or "datalog" or "datalogs" => "DataLogs",
                "alarm" or "alarmlog" or "alarmlogs" => "AlarmLogs",
                _ => throw new PortalException(PortalErrorCode.InvalidArgument, "logKind must be 'DataLog' or 'AlarmLog'.")
            };

            return RunOnSta(() =>
            {
                var sw = RequireHmiSoftware(softwarePath);
                if (!IsUnifiedHmiSoftware(sw))
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"'{softwarePath}' is {HmiSoftwareKind(sw)}, not Unified HmiSoftware.");

                var comp = TryGetPropertyValue(sw, propName)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"HmiSoftware.{propName} is not available on this TIA version.");

                var existing = comp.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(comp, new object[] { logName });
                bool created = false;
                if (existing == null)
                {
                    var createM = comp.GetType().GetMethod("Create", new[] { typeof(string) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"{propName}.Create(string) not found.");
                    existing = createM.Invoke(comp, new object[] { logName });
                    created = true;
                }

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    logKind = propName,
                    name = TryGetPropertyValue(existing!, "Name")?.ToString() ?? logName,
                    created
                });
            });
        }

        public string EnsureUnifiedHmiAnalogAlarm(string softwarePath, string alarmName, string? triggerTagName = null)
        {
            if (string.IsNullOrWhiteSpace(alarmName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "alarmName is required.");

            return RunOnSta(() =>
            {
                var sw = RequireHmiSoftware(softwarePath);
                if (!IsUnifiedHmiSoftware(sw))
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"'{softwarePath}' is {HmiSoftwareKind(sw)}, not Unified HmiSoftware.");

                var comp = TryGetPropertyValue(sw, "AnalogAlarms")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "HmiSoftware.AnalogAlarms is not available on this TIA version.");

                var existing = comp.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(comp, new object[] { alarmName });
                bool created = false;
                if (existing == null)
                {
                    var createM = comp.GetType().GetMethod("Create", new[] { typeof(string) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "AnalogAlarms.Create(string) not found.");
                    existing = createM.Invoke(comp, new object[] { alarmName });
                    created = true;
                }

                if (!string.IsNullOrWhiteSpace(triggerTagName) && existing != null)
                {
                    try
                    {
                        var setAttr = existing.GetType().GetMethod("SetAttribute", new[] { typeof(string), typeof(object) });
                        setAttr?.Invoke(existing, new object[] { "RaisedStateTag", triggerTagName });
                    }
                    catch { /* attribute name varies by Unified version */ }
                }

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    name = TryGetPropertyValue(existing!, "Name")?.ToString() ?? alarmName,
                    created,
                    triggerTagName
                });
            });
        }

        private PlcSoftware RequirePlcSoftwareForGaps(string softwarePath)
        {
            if (GetSoftwareContainer(softwarePath)?.Software is not PlcSoftware plc)
                throw new PortalException(PortalErrorCode.NotFound, $"PlcSoftware not found at '{softwarePath}'.");
            return plc;
        }

        public string ListSafetyUnits(string softwarePath)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlcSoftwareForGaps(softwarePath);
                var suProvider = TryGetServiceByTypeName(plc, "Siemens.Engineering.SW.Units.SafetyUnitProvider, Siemens.Engineering")
                    ?? TryGetPropertyValue(plc, "SafetyUnitProvider");
                if (suProvider == null)
                    return JsonSerializer.Serialize(new { softwarePath, supported = false, safetyUnits = Array.Empty<string>(), message = "SafetyUnitProvider not available on this PLC/TIA version." });

                var unitsObj = TryGetPropertyValue(suProvider, "SafetyUnits") ?? TryGetPropertyValue(suProvider, "Units");
                var list = ReadNamedItems(unitsObj);
                return JsonSerializer.Serialize(new { softwarePath, supported = true, count = list.Count, safetyUnits = list });
            });
        }

        public string CreateSafetyUnit(string softwarePath, string unitName)
        {
            if (string.IsNullOrWhiteSpace(unitName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "unitName is required.");

            return RunOnSta(() =>
            {
                var plc = RequirePlcSoftwareForGaps(softwarePath);
                var suProvider = TryGetServiceByTypeName(plc, "Siemens.Engineering.SW.Units.SafetyUnitProvider, Siemens.Engineering")
                    ?? TryGetPropertyValue(plc, "SafetyUnitProvider")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SafetyUnitProvider not available on this PLC/TIA version.");

                var unitsObj = TryGetPropertyValue(suProvider, "SafetyUnits") ?? TryGetPropertyValue(suProvider, "Units")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SafetyUnits composition not found.");

                var existing = unitsObj.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(unitsObj, new object[] { unitName });
                bool created = false;
                if (existing == null)
                {
                    var createM = unitsObj.GetType().GetMethod("Create", new[] { typeof(string) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SafetyUnits.Create(string) not found.");
                    existing = createM.Invoke(unitsObj, new object[] { unitName });
                    created = true;
                }
                return JsonSerializer.Serialize(new { softwarePath, name = unitName, created });
            });
        }

        public string ExportCfcChartXml(string softwarePath, string chartName, string outputPath)
        {
            if (string.IsNullOrWhiteSpace(chartName) || string.IsNullOrWhiteSpace(outputPath))
                throw new PortalException(PortalErrorCode.InvalidArgument, "chartName and outputPath are required.");

            return RunOnSta(() =>
            {
                var plc = RequirePlcSoftwareForGaps(softwarePath);
                var cfcService = TryGetServiceByTypeName(plc, "Siemens.Engineering.CFC.ChartService, Siemens.Engineering.CFC")
                    ?? TryGetPropertyValue(plc, "ChartContainer");
                if (cfcService == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "CFC ChartService/ChartContainer not found (CFC optional package may not be installed).");

                var charts = TryGetPropertyValue(cfcService, "Charts") ?? cfcService;
                var chart = charts.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(charts, new object[] { chartName })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"CFC chart '{chartName}' not found.");

                var exportM = chart.GetType().GetMethods().FirstOrDefault(m => m.Name == "Export" && m.GetParameters().Length >= 1)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "CFC Chart.Export method not found.");

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
                var parms = exportM.GetParameters();
                if (parms.Length == 1)
                    exportM.Invoke(chart, new object[] { new FileInfo(outputPath) });
                else
                    exportM.Invoke(chart, new object[] { new FileInfo(outputPath), ExportOptions.WithDefaults });

                return JsonSerializer.Serialize(new { softwarePath, chartName, outputPath = Path.GetFullPath(outputPath), exported = true });
            });
        }

        public string GetDriveAdvancedInfo(string devicePath)
        {
            return RunOnSta(() =>
            {
                var dev = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                var itemsInfo = new List<object>();
                foreach (var item in dev.DeviceItems)
                {
                    var driveObj = TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObject, Siemens.Engineering")
                        ?? TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObject, Siemens.Engineering.Startdrive");
                    if (driveObj == null) continue;

                    var motor = TryGetPropertyValue(driveObj, "MotorConfiguration");
                    var encoder = TryGetPropertyValue(driveObj, "EncoderConfiguration");
                    var tecs = ReadNamedItems(TryGetPropertyValue(driveObj, "TechnologyExtensions"));
                    itemsInfo.Add(new
                    {
                        deviceItem = item.Name,
                        hasMotorConfig = motor != null,
                        motorType = motor != null ? TryGetPropertyValue(motor, "MotorType")?.ToString() : null,
                        hasEncoderConfig = encoder != null,
                        encoderType = encoder != null ? TryGetPropertyValue(encoder, "EncoderType")?.ToString() : null,
                        technologyExtensions = tecs
                    });
                }
                return JsonSerializer.Serialize(new { devicePath, driveObjects = itemsInfo });
            });
        }

        public string ListSivarcRules()
        {
            return RunOnSta(() =>
            {
                if (IsProjectNull()) throw new PortalException(PortalErrorCode.NotFound, "No project open.");
                var sivarc = TryGetServiceByTypeName(_project!, "Siemens.Engineering.SiVArc.SiVArcService, Siemens.Engineering")
                    ?? TryGetServiceByTypeName(_project!, "Siemens.Engineering.SiVArc.SiVArcService, Siemens.Engineering.SiVArc");
                if (sivarc == null)
                    return JsonSerializer.Serialize(new { supported = false, message = "SiVArcService not available (SiVArc optional package not installed)." });

                var screenRules = ReadNamedItems(TryGetPropertyValue(sivarc, "ScreenRules") ?? TryGetPropertyValue(sivarc, "ScreenRuleTables"));
                var tagRules = ReadNamedItems(TryGetPropertyValue(sivarc, "TagRules") ?? TryGetPropertyValue(sivarc, "TagRuleTables"));
                var textDefs = ReadNamedItems(TryGetPropertyValue(sivarc, "TextDefinitions"));
                return JsonSerializer.Serialize(new { supported = true, screenRules, tagRules, textDefinitions = textDefs });
            });
        }

        public string ListDccCharts(string devicePath)
        {
            return RunOnSta(() =>
            {
                var dev = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                var charts = new List<object>();
                foreach (var item in dev.DeviceItems)
                {
                    var dccSvc = TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.Dcc.DriveControlChartContainer, Siemens.Engineering.Startdrive")
                        ?? TryGetPropertyValue(item, "DriveControlCharts");
                    if (dccSvc == null) continue;
                    var names = ReadNamedItems(TryGetPropertyValue(dccSvc, "Charts") ?? dccSvc);
                    charts.Add(new { deviceItem = item.Name, charts = names });
                }
                return JsonSerializer.Serialize(new { devicePath, dccContainers = charts });
            });
        }

        public string ListGlobalUmcUsers()
        {
            return RunOnSta(() =>
            {
                if (IsProjectNull()) throw new PortalException(PortalErrorCode.NotFound, "No project open.");
                var umac = TryGetServiceByTypeName(_project!, "Siemens.Engineering.Umac.UmacConfigurator, Siemens.Engineering")
                    ?? TryGetPropertyValue(_project!, "UmacConfigurator");
                if (umac == null)
                    return JsonSerializer.Serialize(new { supported = false, message = "UmacConfigurator not available on this TIA version." });

                var globalUsers = ReadNamedItems(TryGetPropertyValue(umac, "GlobalUsers") ?? TryGetPropertyValue(umac, "UmcUsers"));
                var globalGroups = ReadNamedItems(TryGetPropertyValue(umac, "GlobalUserGroups") ?? TryGetPropertyValue(umac, "UmcGroups"));
                return JsonSerializer.Serialize(new { supported = true, globalUsers, globalGroups });
            });
        }

        public string DownloadPlcToMemoryCard(string devicePath, string targetDirectory)
        {
            if (string.IsNullOrWhiteSpace(targetDirectory))
                throw new PortalException(PortalErrorCode.InvalidArgument, "targetDirectory is required.");

            return RunOnSta(() =>
            {
                var dev = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");
                var dlProvider = dev.DeviceItems
                    .Select(di => TryGetServiceByTypeName(di, "Siemens.Engineering.Download.DownloadProvider, Siemens.Engineering"))
                    .FirstOrDefault(s => s != null)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "DownloadProvider not found on device.");

                Directory.CreateDirectory(targetDirectory);
                var dirInfo = new DirectoryInfo(targetDirectory);
                var m = dlProvider.GetType().GetMethods()
                    .FirstOrDefault(x => (x.Name == "Download" || x.Name == "DownloadToFolder") &&
                                         x.GetParameters().Any(p => p.ParameterType == typeof(DirectoryInfo)));
                if (m == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "DownloadProvider folder/MemoryCard overload not available on this TIA version.");

                var parms = m.GetParameters();
                var invokeArgs = parms.Select(p => p.ParameterType == typeof(DirectoryInfo) ? (object)dirInfo : (p.HasDefaultValue ? p.DefaultValue! : null!)).ToArray();
                var res = m.Invoke(dlProvider, invokeArgs);
                return JsonSerializer.Serialize(new { devicePath, targetDirectory = dirInfo.FullName, result = res?.ToString() ?? "OK" });
            });
        }

        public string GetTeamcenterStatus()
        {
            return RunOnSta(() =>
            {
                if (_portal == null)
                    return JsonSerializer.Serialize(new { supported = false, message = "Not connected to TIA Portal." });

                var tc = TryGetServiceByTypeName(_portal, "Siemens.Engineering.AddIn.Teamcenter.TeamcenterConnectionProvider, Siemens.Engineering")
                    ?? TryGetServiceByTypeName(_portal, "Siemens.Engineering.Teamcenter.TeamcenterGateway, Siemens.Engineering")
                    ?? TryGetPropertyValue(_portal, "TeamcenterGateway");
                if (tc == null)
                    return JsonSerializer.Serialize(new { supported = false, message = "Teamcenter Gateway service not available (optional Teamcenter package not installed)." });

                var connections = ReadNamedItems(TryGetPropertyValue(tc, "Connections"));
                return JsonSerializer.Serialize(new { supported = true, connections });
            });
        }

        public string ListSinumerikInfo(string devicePath)
        {
            return RunOnSta(() =>
            {
                var dev = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                var nodes = new List<object>();
                foreach (var item in dev.DeviceItems)
                {
                    var sinu = TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.SinumerikOne.ArchiveProvider, Siemens.Engineering")
                        ?? TryGetServiceByTypeName(item, "Siemens.Engineering.Sinumerik.NckService, Siemens.Engineering")
                        ?? TryGetPropertyValue(item, "Sinumerik");
                    if (sinu == null) continue;
                    nodes.Add(new { deviceItem = item.Name, serviceType = sinu.GetType().FullName });
                }
                return JsonSerializer.Serialize(new { devicePath, sinumerikCount = nodes.Count, services = nodes });
            });
        }
    }
}
