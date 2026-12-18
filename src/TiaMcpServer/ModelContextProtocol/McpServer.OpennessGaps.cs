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
        [McpServerTool(Name = "RunSystemTest"), Description("[L2][TestSuite] Run TIA Test Suite SystemTest cases (all or a named testCaseName).")]
        public static ResponseJsonReport RunSystemTest(
            [Description("Optional SystemTest testCaseName; empty runs all")] string? testCaseName = null)
        {
            try { return ResponseJsonReport.Success(Portal.RunSystemTest(testCaseName)); }
            catch (Exception ex) { throw new McpException($"RunSystemTest failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "EnsureUnifiedHmiLog"), Description("[L2][HMI][Unified] Ensure a WinCC Unified DataLog or AlarmLog exists in HmiSoftware.")]
        public static ResponseJsonReport EnsureUnifiedHmiLog(
            [Description("HMI softwarePath")] string softwarePath,
            [Description("Log kind: 'DataLog' or 'AlarmLog'")] string logKind,
            [Description("Log name")] string logName)
        {
            try { return ResponseJsonReport.Success(Portal.EnsureUnifiedHmiLog(softwarePath, logKind, logName)); }
            catch (Exception ex) { throw new McpException($"EnsureUnifiedHmiLog failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "EnsureUnifiedHmiAnalogAlarm"), Description("[L2][HMI][Unified] Ensure a WinCC Unified AnalogAlarm exists in HmiSoftware.")]
        public static ResponseJsonReport EnsureUnifiedHmiAnalogAlarm(
            [Description("HMI softwarePath")] string softwarePath,
            [Description("Analog alarm name")] string alarmName,
            [Description("Optional trigger tag name")] string? triggerTagName = null)
        {
            try { return ResponseJsonReport.Success(Portal.EnsureUnifiedHmiAnalogAlarm(softwarePath, alarmName, triggerTagName)); }
            catch (Exception ex) { throw new McpException($"EnsureUnifiedHmiAnalogAlarm failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListSafetyUnits"), Description("[L1][Safety] List Fail-Safe Software Units (SafetyUnit) on a PLC.")]
        public static ResponseJsonReport ListSafetyUnits(
            [Description("PLC softwarePath, e.g. 'PLC_1'")] string softwarePath)
        {
            try { return ResponseJsonReport.Success(Portal.ListSafetyUnits(softwarePath)); }
            catch (Exception ex) { throw new McpException($"ListSafetyUnits failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreateSafetyUnit"), Description("[L2][Safety] Create (or find) a Fail-Safe Software Unit (SafetyUnit) on a PLC.")]
        public static ResponseJsonReport CreateSafetyUnit(
            [Description("PLC softwarePath, e.g. 'PLC_1'")] string softwarePath,
            [Description("SafetyUnit name")] string unitName)
        {
            try { return ResponseJsonReport.Success(Portal.CreateSafetyUnit(softwarePath, unitName)); }
            catch (Exception ex) { throw new McpException($"CreateSafetyUnit failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ExportCfcChartXml"), Description("[L2][CFC] Export a TIA CFC chart to XML (requires CFC optional package).")]
        public static ResponseJsonReport ExportCfcChartXml(
            [Description("PLC softwarePath, e.g. 'PLC_1'")] string softwarePath,
            [Description("CFC chart name")] string chartName,
            [Description("Destination XML file path")] string outputPath)
        {
            try { return ResponseJsonReport.Success(Portal.ExportCfcChartXml(softwarePath, chartName, outputPath)); }
            catch (Exception ex) { throw new McpException($"ExportCfcChartXml failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetDriveAdvancedInfo"), Description("[L1][Startdrive] Inspect Startdrive MotorConfiguration, EncoderConfiguration, and TechnologyExtensions on a drive device.")]
        public static ResponseJsonReport GetDriveAdvancedInfo(
            [Description("Drive devicePath")] string devicePath)
        {
            try { return ResponseJsonReport.Success(Portal.GetDriveAdvancedInfo(devicePath)); }
            catch (Exception ex) { throw new McpException($"GetDriveAdvancedInfo failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListSivarcRules"), Description("[L1][SiVArc] List SiVArc screen rules, tag rules, and text definitions in the open project.")]
        public static ResponseJsonReport ListSivarcRules()
        {
            try { return ResponseJsonReport.Success(Portal.ListSivarcRules()); }
            catch (Exception ex) { throw new McpException($"ListSivarcRules failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListDccCharts"), Description("[L1][DCC] List SINAMICS Drive Control Charts (DCC) on a drive device.")]
        public static ResponseJsonReport ListDccCharts(
            [Description("Drive devicePath")] string devicePath)
        {
            try { return ResponseJsonReport.Success(Portal.ListDccCharts(devicePath)); }
            catch (Exception ex) { throw new McpException($"ListDccCharts failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListGlobalUmcUsers"), Description("[L1][Security][UMC] List Global UMC users and groups configured via UmacConfigurator.")]
        public static ResponseJsonReport ListGlobalUmcUsers()
        {
            try { return ResponseJsonReport.Success(Portal.ListGlobalUmcUsers()); }
            catch (Exception ex) { throw new McpException($"ListGlobalUmcUsers failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DownloadPlcToMemoryCard"), Description("[L2][Download] Download PLC station/software to a Windows folder or SIMATIC Memory Card directory.")]
        public static ResponseJsonReport DownloadPlcToMemoryCard(
            [Description("PLC devicePath, e.g. 'PLC_1'")] string devicePath,
            [Description("Target directory or Memory Card root path")] string targetDirectory)
        {
            try { return ResponseJsonReport.Success(Portal.DownloadPlcToMemoryCard(devicePath, targetDirectory)); }
            catch (Exception ex) { throw new McpException($"DownloadPlcToMemoryCard failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetTeamcenterStatus"), Description("[L1][Teamcenter] Inspect Teamcenter Gateway availability and active connections in TIA Portal.")]
        public static ResponseJsonReport GetTeamcenterStatus()
        {
            try { return ResponseJsonReport.Success(Portal.GetTeamcenterStatus()); }
            catch (Exception ex) { throw new McpException($"GetTeamcenterStatus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListSinumerikInfo"), Description("[L1][SINUMERIK] Inspect SINUMERIK NCK/Archive services on a device.")]
        public static ResponseJsonReport ListSinumerikInfo(
            [Description("SINUMERIK devicePath")] string devicePath)
        {
            try { return ResponseJsonReport.Success(Portal.ListSinumerikInfo(devicePath)); }
            catch (Exception ex) { throw new McpException($"ListSinumerikInfo failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
