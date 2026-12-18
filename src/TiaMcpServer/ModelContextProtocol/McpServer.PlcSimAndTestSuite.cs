/*
 * MIT License
 *
 * Copyright (c) 2026 TiaMcpServer contributors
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
        [McpServerTool(Name = "PlcSimGetNetworkMode"), Description("[L1][PLCSIM] Read SimulationRuntimeManager.NetworkMode on PLCSIM Advanced 6+.")]
        public static ResponseJsonReport PlcSimGetNetworkMode()
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimGetNetworkMode()); }
            catch (Exception ex) { throw new McpException($"PlcSimGetNetworkMode failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimSetNetworkMode"), Description("[L2][PLCSIM][Write] Set SimulationRuntimeManager.NetworkMode (Softbus, TCPIPSingleAdapter, TCPIPMultipleAdapter) on PLCSIM Advanced 6+.")]
        public static ResponseJsonReport PlcSimSetNetworkMode(
            [Description("Network mode: Softbus | TCPIPSingleAdapter | TCPIPMultipleAdapter")] string networkMode)
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimSetNetworkMode(networkMode)); }
            catch (Exception ex) { throw new McpException($"PlcSimSetNetworkMode failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimCreateVirtualInterface"), Description("[L2][PLCSIM][Write] Create a PLCSIM Advanced virtual network interface via SimulationRuntimeManager.CreateInterface.")]
        public static ResponseJsonReport PlcSimCreateVirtualInterface(
            [Description("Virtual interface name")] string interfaceName)
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimCreateVirtualInterface(interfaceName)); }
            catch (Exception ex) { throw new McpException($"PlcSimCreateVirtualInterface failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimGetInstanceDiagnostics"), Description("[L1][PLCSIM] Read OperatingState, ControllerLEDs, CPUType, and CommunicationInterface of a PLCSIM Advanced instance.")]
        public static ResponseJsonReport PlcSimGetInstanceDiagnostics(
            [Description("PLCSIM instance name")] string instanceName)
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimGetInstanceDiagnostics(instanceName)); }
            catch (Exception ex) { throw new McpException($"PlcSimGetInstanceDiagnostics failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimGetInstanceConfig"), Description("[L1][PLCSIM] Read ScaleFactor, IsStrictMotionTiming, and CommunicationInterface of a PLCSIM Advanced instance.")]
        public static ResponseJsonReport PlcSimGetInstanceConfig(
            [Description("PLCSIM instance name")] string instanceName)
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimGetInstanceConfig(instanceName)); }
            catch (Exception ex) { throw new McpException($"PlcSimGetInstanceConfig failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimSetInstanceConfig"), Description("[L2][PLCSIM][Write] Update ScaleFactor, IsStrictMotionTiming, and/or CommunicationInterface on a PLCSIM Advanced instance.")]
        public static ResponseJsonReport PlcSimSetInstanceConfig(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Optional time scale factor")] double? scaleFactor = null,
            [Description("Optional strict motion timing flag")] bool? strictMotionTiming = null,
            [Description("Optional CommunicationInterface enum name (Softbus, TCPIP)")] string? communicationInterface = null)
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimSetInstanceConfig(instanceName, scaleFactor, strictMotionTiming, communicationInterface)); }
            catch (Exception ex) { throw new McpException($"PlcSimSetInstanceConfig failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimListPersistence"), Description("[L1][PLCSIM] List PLCSIM Advanced Runtime persistence folders and sizes on disk.")]
        public static ResponseJsonReport PlcSimListPersistence()
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimListPersistence()); }
            catch (Exception ex) { throw new McpException($"PlcSimListPersistence failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimDeletePersistence"), Description("[L2][PLCSIM][Destructive] Delete a PLCSIM Advanced persistence folder for one instance. Defaults to dryRun=true.")]
        public static ResponseJsonReport PlcSimDeletePersistence(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Preview without deleting (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.PlcSimDeletePersistence(instanceName, dryRun)); }
            catch (Exception ex) { throw new McpException($"PlcSimDeletePersistence failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RunStyleGuideCheck"), Description("[L2][TestSuite] Run TIA Portal Test Suite StyleGuide check on all RuleSets or a specific RuleSet (optional TestSuite package).")]
        public static ResponseJsonReport RunStyleGuideCheck(
            [Description("Optional RuleSet name (omit to run all RuleSets)")] string? ruleSetName = null)
        {
            try { return ResponseJsonReport.Success(Portal.RunStyleGuideCheck(ruleSetName)); }
            catch (Exception ex) { throw new McpException($"RunStyleGuideCheck failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RunApplicationTest"), Description("[L2][TestSuite] Run TIA Portal Test Suite ApplicationTest on all TestCases or a specific TestCase (optional TestSuite package).")]
        public static ResponseJsonReport RunApplicationTest(
            [Description("Optional TestCase name (omit to run all TestCases)")] string? testCaseName = null)
        {
            try { return ResponseJsonReport.Success(Portal.RunApplicationTest(testCaseName)); }
            catch (Exception ex) { throw new McpException($"RunApplicationTest failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
