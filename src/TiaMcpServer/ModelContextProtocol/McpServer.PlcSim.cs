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
using System.Linq;
using System.Text.Json.Nodes;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        [McpServerTool(Name = "PlcSimInfo"), Description("[L2][PLCSIM] Report loaded S7-PLCSIM Runtime API path, version, and initialization state.")]
        public static ResponseJsonReport PlcSimInfo()
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.Info()); }
            catch (Exception ex) { throw new McpException($"PlcSimInfo failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimList"), Description("[L2][PLCSIM] List registered S7-PLCSIM / PLCSIM Advanced instances on this machine.")]
        public static ResponseJsonReport PlcSimList()
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.ListInstances()); }
            catch (Exception ex) { throw new McpException($"PlcSimList failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimCreate"), Description("[L2][PLCSIM][Write] Register a new virtual PLCSIM instance.")]
        public static ResponseJsonReport PlcSimCreate(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("CPU family (e.g. 'CPU1500', 'CPU1200')")] string cpuType = "CPU1500")
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.CreateInstance(instanceName, cpuType)); }
            catch (Exception ex) { throw new McpException($"PlcSimCreate failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimDelete"), Description("[L2][PLCSIM][Write] Unregister and delete a PLCSIM instance.")]
        public static ResponseJsonReport PlcSimDelete([Description("PLCSIM instance name")] string instanceName)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.DeleteInstance(instanceName)); }
            catch (Exception ex) { throw new McpException($"PlcSimDelete failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimPowerOn"), Description("[L2][PLCSIM][Write] Power on a registered PLCSIM instance.")]
        public static ResponseJsonReport PlcSimPowerOn(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Timeout in ms")] int timeoutMs = 30000)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.PowerOn(instanceName, timeoutMs)); }
            catch (Exception ex) { throw new McpException($"PlcSimPowerOn failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimPowerOff"), Description("[L2][PLCSIM][Write] Power off a PLCSIM instance.")]
        public static ResponseJsonReport PlcSimPowerOff(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Timeout in ms")] int timeoutMs = 30000)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.PowerOff(instanceName, timeoutMs)); }
            catch (Exception ex) { throw new McpException($"PlcSimPowerOff failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimRun"), Description("[L2][PLCSIM][Write] Switch a PLCSIM instance to RUN mode.")]
        public static ResponseJsonReport PlcSimRun(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Timeout in ms")] int timeoutMs = 30000)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.Run(instanceName, timeoutMs)); }
            catch (Exception ex) { throw new McpException($"PlcSimRun failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimStop"), Description("[L2][PLCSIM][Write] Switch a PLCSIM instance to STOP mode.")]
        public static ResponseJsonReport PlcSimStop(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Timeout in ms")] int timeoutMs = 30000)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.Stop(instanceName, timeoutMs)); }
            catch (Exception ex) { throw new McpException($"PlcSimStop failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimMemoryReset"), Description("[L2][PLCSIM][Write] Perform a memory reset (MRES) on a PLCSIM instance.")]
        public static ResponseJsonReport PlcSimMemoryReset(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Timeout in ms")] int timeoutMs = 30000)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.MemoryReset(instanceName, timeoutMs)); }
            catch (Exception ex) { throw new McpException($"PlcSimMemoryReset failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimSetIp"), Description("[L2][PLCSIM][Write] Configure the IPv4 suite of a PLCSIM instance.")]
        public static ResponseJsonReport PlcSimSetIp(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("IPv4 address")] string ipAddress,
            [Description("Subnet mask")] string subnetMask = "255.255.255.0",
            [Description("Gateway IPv4")] string gateway = "0.0.0.0")
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.SetIp(instanceName, ipAddress, subnetMask, gateway)); }
            catch (Exception ex) { throw new McpException($"PlcSimSetIp failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimArchive"), Description("[L2][PLCSIM][Write] Archive a PLCSIM instance storage to disk.")]
        public static ResponseJsonReport PlcSimArchive(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Target archive file path")] string archivePath)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.Archive(instanceName, archivePath)); }
            catch (Exception ex) { throw new McpException($"PlcSimArchive failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimRetrieve"), Description("[L2][PLCSIM][Write] Retrieve a PLCSIM instance storage from an archive file.")]
        public static ResponseJsonReport PlcSimRetrieve(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Source archive file path")] string archivePath)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.Retrieve(instanceName, archivePath)); }
            catch (Exception ex) { throw new McpException($"PlcSimRetrieve failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimListTags"), Description("[L2][PLCSIM] List symbolic tags exposed by a PLCSIM instance with optional wildcard pattern.")]
        public static ResponseJsonReport PlcSimListTags(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Wildcard pattern (e.g. '*', 'DB1.*')")] string pattern = "*",
            [Description("Maximum tags to return")] int limit = 200)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.ListTags(instanceName, pattern, limit)); }
            catch (Exception ex) { throw new McpException($"PlcSimListTags failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimReadTag"), Description("[L2][PLCSIM] Read a symbolic tag value from a running PLCSIM instance.")]
        public static ResponseJsonReport PlcSimReadTag(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Symbolic tag name")] string tagName)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.ReadTag(instanceName, tagName)); }
            catch (Exception ex) { throw new McpException($"PlcSimReadTag failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimReadTags"), Description("[L2][PLCSIM] Batch-read multiple symbolic tag values from a running PLCSIM instance.")]
        public static ResponseJsonReport PlcSimReadTags(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("JSON array of symbolic tag names")] string tagNamesJson)
        {
            try
            {
                var arr = JsonNode.Parse(tagNamesJson) as JsonArray
                    ?? throw new ArgumentException("tagNamesJson must be a JSON array.");
                var names = arr.Select(x => x?.GetValue<string>() ?? "").Where(s => !string.IsNullOrWhiteSpace(s));
                return ResponseJsonReport.Success(PlcSimRuntime.ReadTagsBatch(instanceName, names));
            }
            catch (Exception ex) { throw new McpException($"PlcSimReadTags failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimWriteTag"), Description("[L2][PLCSIM][Write] Write a symbolic tag value to a running PLCSIM instance.")]
        public static ResponseJsonReport PlcSimWriteTag(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("Symbolic tag name")] string tagName,
            [Description("Value to write")] string value)
        {
            try { return ResponseJsonReport.Success(PlcSimRuntime.WriteTag(instanceName, tagName, value)); }
            catch (Exception ex) { throw new McpException($"PlcSimWriteTag failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PlcSimWriteTags"), Description("[L2][PLCSIM][Write] Batch-write multiple symbolic tag values to a running PLCSIM instance.")]
        public static ResponseJsonReport PlcSimWriteTags(
            [Description("PLCSIM instance name")] string instanceName,
            [Description("JSON object mapping tagName -> value")] string valuesJson)
        {
            try
            {
                var obj = JsonNode.Parse(valuesJson) as JsonObject
                    ?? throw new ArgumentException("valuesJson must be a JSON object.");
                return ResponseJsonReport.Success(PlcSimRuntime.WriteTagsBatch(instanceName, obj));
            }
            catch (Exception ex) { throw new McpException($"PlcSimWriteTags failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
