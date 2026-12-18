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
using System.Linq;
using TiaMcpServer.Runtime;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        // ── S7CommPlus Extended Diagnostics, Alarms, DBs, Write & Start/Stop ─────

        private static ResponseJsonReport? RejectIfClassicS7(string? devicePath)
        {
            if (string.IsNullOrWhiteSpace(devicePath)) return null;
            try
            {
                var dev = Portal.GetDevice(devicePath!);
                string? typeId = dev?.DeviceItems?.FirstOrDefault()?.TypeIdentifier;
                if (S7PlusDeviceCatalog.IsClassicS7OrderOrType(typeId))
                    return new ResponseJsonReport { Ok = false, Message = $"Device '{devicePath}' ({typeId}) is a classic S7-300/400 CPU, which does not support S7CommPlus. Use ReadPlcLiveValuesS7 instead." };
            }
            catch { /* best-effort precheck */ }
            return null;
        }

        [McpServerTool(Name = "GetPlcStateAndProtectionS7Plus"), Description("[L1][Online][S7Plus] Read real CPU operating state (RUN/STOP), protection levels, and free communication resources via S7CommPlus.")]
        public static ResponseJsonReport GetPlcStateAndProtectionS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session for older S7-1200/1500 firmware (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusControlAndDiag.GetStateAndProtection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"GetPlcStateAndProtectionS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetPlcAlarmsS7Plus"), Description("[L1][Online][S7Plus] Read active (and optionally configured) CPU alarms via S7CommPlus.")]
        public static ResponseJsonReport GetPlcAlarmsS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("Alarm text LCID (default 1033 en-US)")] int languageId = 1033,
            [Description("Also explore configured AS alarms (default false)")] bool includeConfigured = false,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusControlAndDiag.GetAlarms(ip, languageId, includeConfigured, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"GetPlcAlarmsS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListPlcDatablocksS7Plus"), Description("[L1][Online][S7Plus] List PLC DataBlocks (and optional DB/line comments) directly from a live S7-1200/1500 via S7CommPlus.")]
        public static ResponseJsonReport ListPlcDatablocksS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("Include DB comments XML (default false)")] bool includeComments = false,
            [Description("Max DBs to fetch comments for (default 20)")] int maxComments = 20,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Also include raw lineCommentXml per DB when includeComments=true (default false)")] bool includeLineComments = false,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusControlAndDiag.ListDatablocks(ip, includeComments, maxComments, includeLineComments, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"ListPlcDatablocksS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "BrowsePlcSymbolsS7Plus"), Description("[L1][Online][S7Plus] Browse symbolic PLC tags and datatypes (without reading live values) from a live S7-1200/1500 via S7CommPlus.")]
        public static ResponseJsonReport BrowsePlcSymbolsS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("Optional symbol name prefix filter, e.g. 'MyDB.'")] string prefix = "",
            [Description("Max symbols to return (default 200, hard max 2000)")] int maxItems = 200,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                var r = S7PlusSymbolReader.Read(ip, Array.Empty<string>(), prefix, maxItems, password, username, allowPlaintext, expectIdentityContains, timeoutMs, browseOnly: true);
                var arr = new System.Text.Json.Nodes.JsonArray();
                foreach (var it in r.Items)
                    arr.Add(new System.Text.Json.Nodes.JsonObject { ["name"] = it.Name, ["type"] = it.Type });
                var data = new System.Text.Json.Nodes.JsonObject
                {
                    ["connected"] = r.Connected,
                    ["deviceIdentity"] = r.DeviceIdentity,
                    ["browsedSymbols"] = r.BrowsedCount,
                    ["returnedCount"] = arr.Count,
                    ["symbols"] = arr
                };
                if (r.DeviceName != null) data["deviceName"] = r.DeviceName;
                if (r.DeviceFamily != null) data["deviceFamily"] = r.DeviceFamily;
                if (r.Error != null) data["error"] = r.Error;
                return new ResponseJsonReport { Ok = r.Error == null && r.Connected, Message = r.Error ?? $"Browsed {arr.Count}/{r.BrowsedCount} symbol(s) from {ip}.", Data = data };
            }
            catch (Exception ex) { throw new McpException($"BrowsePlcSymbolsS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetPlcBlockPropertiesS7Plus"), Description("[L1][Online][S7Plus] Read block properties (load/work memory, modified timestamps, language, IdentES metadata, DB kind) from a live S7-1200/1500 via S7CommPlus.")]
        public static ResponseJsonReport GetPlcBlockPropertiesS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("Block name (for DB) or block number (e.g. '1' or 'Data_block_1')")] string block,
            [Description("Block type: 'DB' (default), or 'FB'/'FC'/'OB' with full RelId")] string blockType = "DB",
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusControlAndDiag.GetBlockProperties(ip, block, blockType, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"GetPlcBlockPropertiesS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreatePlcSubscriptionS7Plus"), Description("[L2][Online][S7Plus] Create a persistent S7CommPlus data-change subscription on an S7-1200/1500 and return subscriptionId for PollPlcSubscriptionS7Plus.")]
        public static ResponseJsonReport CreatePlcSubscriptionS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("JSON array of symbolic tag names, e.g. [\"MyDB.Speed\",\"MyDB.Run\"]")] string symbolsJson,
            [Description("Cycle time in ms (100..60000, default 500)")] int cycleTimeMs = 500,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusSubscriptions.Create(ip, symbolsJson, cycleTimeMs, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"CreatePlcSubscriptionS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PollPlcSubscriptionS7Plus"), Description("[L2][Online][S7Plus] Receive one or more notification frames from an active S7CommPlus subscription.")]
        public static ResponseJsonReport PollPlcSubscriptionS7Plus(
            [Description("subscriptionId returned by CreatePlcSubscriptionS7Plus")] string subscriptionId,
            [Description("Wait timeout per frame in ms (default 5000)")] int timeoutMs = 5000,
            [Description("Max notification frames to read (1..20, default 1)")] int maxNotifications = 1)
        {
            try { return ResponseJsonReport.Success(S7PlusSubscriptions.Poll(subscriptionId, timeoutMs, maxNotifications).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"PollPlcSubscriptionS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeletePlcSubscriptionS7Plus"), Description("[L2][Online][S7Plus] Delete an active S7CommPlus subscription and close its session.")]
        public static ResponseJsonReport DeletePlcSubscriptionS7Plus(
            [Description("subscriptionId returned by CreatePlcSubscriptionS7Plus")] string subscriptionId)
        {
            try { return ResponseJsonReport.Success(S7PlusSubscriptions.Delete(subscriptionId).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"DeletePlcSubscriptionS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreatePlcAlarmSubscriptionS7Plus"), Description("[L2][Online][S7Plus] Create a persistent S7CommPlus alarm push subscription on an S7-1200/1500 and return subscriptionId.")]
        public static ResponseJsonReport CreatePlcAlarmSubscriptionS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("Alarm text LCID (default 1033 en-US)")] int languageId = 1033,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusSubscriptions.CreateAlarm(ip, languageId, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"CreatePlcAlarmSubscriptionS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "PollPlcAlarmSubscriptionS7Plus"), Description("[L2][Online][S7Plus] Receive one or more alarm notification frames from an active S7CommPlus alarm subscription.")]
        public static ResponseJsonReport PollPlcAlarmSubscriptionS7Plus(
            [Description("subscriptionId returned by CreatePlcAlarmSubscriptionS7Plus")] string subscriptionId,
            [Description("Wait timeout per frame in ms (default 5000)")] int timeoutMs = 5000,
            [Description("Max notification frames to read (1..20, default 1)")] int maxNotifications = 1)
        {
            try { return ResponseJsonReport.Success(S7PlusSubscriptions.PollAlarm(subscriptionId, timeoutMs, maxNotifications).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"PollPlcAlarmSubscriptionS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeletePlcAlarmSubscriptionS7Plus"), Description("[L2][Online][S7Plus] Delete an active S7CommPlus alarm subscription and close its session.")]
        public static ResponseJsonReport DeletePlcAlarmSubscriptionS7Plus(
            [Description("subscriptionId returned by CreatePlcAlarmSubscriptionS7Plus")] string subscriptionId)
        {
            try { return ResponseJsonReport.Success(S7PlusSubscriptions.Delete(subscriptionId).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"DeletePlcAlarmSubscriptionS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ReadPlcAreaS7Plus"), Description("[L2][Online][S7Plus] Raw byte read from a non-optimized DB or controller area ('DB', 'M', 'I', 'Q') over S7CommPlus.")]
        public static ResponseJsonReport ReadPlcAreaS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("Area: 'DB' (default), 'M', 'I', or 'Q'")] string area = "DB",
            [Description("DB number when area='DB' (default 1)")] int dbNumber = 1,
            [Description("Starting byte offset (default 0)")] int startByte = 0,
            [Description("Number of bytes to read (1..256, default 4)")] int byteCount = 4,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Optional substring that CPU DeviceIdentity must contain")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusControlAndDiag.ReadAreaRaw(ip, area, dbNumber, startByte, byteCount, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"ReadPlcAreaS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "WritePlcSymbolsS7Plus"), Description("[L2][Online][S7Plus][Write] Write symbolic PLC tags (including optimized DBs and nested struct/UDT/array JSON objects) via S7CommPlus. Defaults to dryRun=true; requires expectIdentityContains when dryRun=false.")]
        public static ResponseJsonReport WritePlcSymbolsS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("JSON array of {name, value} objects (value can be scalar or nested struct/array JSON)")] string writesJson,
            [Description("Preview/validate without writing (default true)")] bool dryRun = true,
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Mandatory substring in CPU DeviceIdentity when dryRun=false")] string expectIdentityContains = "",
            [Description("Max tags per call (default 50)")] int maxItems = 50,
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusControlAndDiag.WriteSymbols(ip, writesJson, dryRun, password, username, allowPlaintext, expectIdentityContains, maxItems, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"WritePlcSymbolsS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SetPlcOperatingStateS7Plus"), Description("[L2][Online][S7Plus][Destructive] Switch a live S7-1200/1500 CPU to RUN or STOP via S7CommPlus. Defaults to dryRun=true; requires expectIdentityContains and confirmAction ('CONFIRM_RUN'|'CONFIRM_STOP') when dryRun=false.")]
        public static ResponseJsonReport SetPlcOperatingStateS7Plus(
            [Description("PLC IP address")] string ip,
            [Description("'RUN' or 'STOP'")] string targetState,
            [Description("Preview without changing CPU state (default true)")] bool dryRun = true,
            [Description("Must be 'CONFIRM_RUN' or 'CONFIRM_STOP' when dryRun=false")] string confirmAction = "",
            [Description("Optional CPU access password")] string password = "",
            [Description("Optional UMAC username")] string username = "",
            [Description("Allow plaintext session (default false)")] bool allowPlaintext = false,
            [Description("Mandatory substring in CPU DeviceIdentity when dryRun=false")] string expectIdentityContains = "",
            [Description("Per-request timeout ms (default 5000)")] int timeoutMs = 5000,
            [Description("Optional TIA device name (e.g. 'PLC_1') to pre-check S7-1200/1500 compatibility")] string devicePath = "")
        {
            try
            {
                if (RejectIfClassicS7(devicePath) is { } rej) return rej;
                return ResponseJsonReport.Success(S7PlusControlAndDiag.SetOperatingState(ip, targetState, dryRun, confirmAction, password, username, allowPlaintext, expectIdentityContains, timeoutMs).ToJsonString());
            }
            catch (Exception ex) { throw new McpException($"SetPlcOperatingStateS7Plus failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // ── Watch & Force Tables CRUD ────────────────────────────────────────────

        [McpServerTool(Name = "GetPlcWatchTableEntries"), Description("[L1][Watch] List all entries of a PLC watch table (name, address, displayFormat, modifyValue).")]
        public static ResponseJsonReport GetPlcWatchTableEntries(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Watch table name or path")] string watchTableName)
        {
            try { return ResponseJsonReport.Success(Portal.GetPlcWatchTableEntries(softwarePath, watchTableName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"GetPlcWatchTableEntries failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetPlcForceTableEntries"), Description("[L1][Watch] List all entries of a PLC force table (name, address, displayFormat, forceValue, forceIntention).")]
        public static ResponseJsonReport GetPlcForceTableEntries(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Force table name or path")] string forceTableName)
        {
            try { return ResponseJsonReport.Success(Portal.GetPlcForceTableEntries(softwarePath, forceTableName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"GetPlcForceTableEntries failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "AddPlcWatchTableEntries"), Description("[L2][Watch][Write] Add entries to an existing PLC watch table via XML roundtrip.")]
        public static ResponseJsonReport AddPlcWatchTableEntries(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Watch table name or path")] string watchTableName,
            [Description("JSON array of {name?, address?, displayFormat?, modifyValue?}")] string entriesJson)
        {
            try { return ResponseJsonReport.Success(Portal.AddPlcWatchTableEntries(softwarePath, watchTableName, entriesJson).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"AddPlcWatchTableEntries failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RemovePlcWatchTableEntries"), Description("[L2][Watch][Write] Remove specific entries from a PLC watch table by name or address.")]
        public static ResponseJsonReport RemovePlcWatchTableEntries(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Watch table name or path")] string watchTableName,
            [Description("Entry names or addresses to remove")] string[] namesOrAddresses)
        {
            try { return ResponseJsonReport.Success(Portal.RemovePlcWatchTableEntries(softwarePath, watchTableName, namesOrAddresses).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"RemovePlcWatchTableEntries failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ClearPlcWatchTableEntries"), Description("[L2][Watch][Destructive] Remove all entries from a PLC watch table (keeps the table itself).")]
        public static ResponseJsonReport ClearPlcWatchTableEntries(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Watch table name or path")] string watchTableName)
        {
            try { return ResponseJsonReport.Success(Portal.ClearPlcWatchTableEntries(softwarePath, watchTableName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ClearPlcWatchTableEntries failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // ── Tags & TagTables Granular ────────────────────────────────────────────

        [McpServerTool(Name = "RenamePlcTagTable"), Description("[L2][PLC-Tags][Write] Rename an existing PLC tag table.")]
        public static ResponseJsonReport RenamePlcTagTable(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Current tag table name or path")] string tagTableName,
            [Description("New tag table name")] string newName)
        {
            try { return ResponseJsonReport.Success(Portal.RenamePlcTagTable(softwarePath, tagTableName, newName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"RenamePlcTagTable failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "UpdatePlcTag"), Description("[L2][PLC-Tags][Write] Update properties of an existing PLC tag (dataType, logicalAddress, externalAccessible/Visible/Writable).")]
        public static ResponseJsonReport UpdatePlcTag(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Tag table name or path")] string tagTableName,
            [Description("Tag name")] string tagName,
            [Description("Optional new data type")] string? dataType = null,
            [Description("Optional new logical address")] string? logicalAddress = null,
            [Description("Optional ExternalAccessible flag")] bool? externalAccessible = null,
            [Description("Optional ExternalVisible flag")] bool? externalVisible = null,
            [Description("Optional ExternalWritable flag")] bool? externalWritable = null)
        {
            try { return ResponseJsonReport.Success(Portal.UpdatePlcTag(softwarePath, tagTableName, tagName, dataType, logicalAddress, externalAccessible, externalVisible, externalWritable).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"UpdatePlcTag failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "RenamePlcTag"), Description("[L2][PLC-Tags][Write] Rename an existing PLC tag while preserving its data type, address, and access flags.")]
        public static ResponseJsonReport RenamePlcTag(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("Tag table name or path")] string tagTableName,
            [Description("Current tag name")] string oldName,
            [Description("New tag name")] string newName)
        {
            try { return ResponseJsonReport.Success(Portal.RenamePlcTag(softwarePath, tagTableName, oldName, newName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"RenamePlcTag failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // ── Global Libraries ─────────────────────────────────────────────────────

        [McpServerTool(Name = "ListGlobalLibraries"), Description("[L1][Libraries] List currently open and registered TIA Portal global libraries.")]
        public static ResponseJsonReport ListGlobalLibraries()
        {
            try { return ResponseJsonReport.Success(Portal.ListGlobalLibraries().ToJsonString()); }
            catch (Exception ex) { throw new McpException($"ListGlobalLibraries failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "OpenGlobalLibrary"), Description("[L2][Libraries] Open a TIA Portal global library (.al17/.al18/.al19/.al20/.al21).")]
        public static ResponseJsonReport OpenGlobalLibrary(
            [Description("Full path to .alXX global library file")] string path,
            [Description("Upgrade library if created with an older TIA version (default false)")] bool upgradeIfNeeded = false)
        {
            try { return ResponseJsonReport.Success(Portal.OpenGlobalLibrary(path, upgradeIfNeeded).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"OpenGlobalLibrary failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CreateGlobalLibrary"), Description("[L2][Libraries][Write] Create a new TIA Portal global library.")]
        public static ResponseJsonReport CreateGlobalLibrary(
            [Description("Target directory where the library folder will be created")] string directoryPath,
            [Description("Library name")] string name)
        {
            try { return ResponseJsonReport.Success(Portal.CreateGlobalLibrary(directoryPath, name).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"CreateGlobalLibrary failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "SaveGlobalLibrary"), Description("[L2][Libraries][Write] Save changes to an open writable global library.")]
        public static ResponseJsonReport SaveGlobalLibrary(
            [Description("Open global library name")] string name)
        {
            try { return ResponseJsonReport.Success(Portal.SaveGlobalLibrary(name).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"SaveGlobalLibrary failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "CloseGlobalLibrary"), Description("[L2][Libraries] Close an open global library.")]
        public static ResponseJsonReport CloseGlobalLibrary(
            [Description("Open global library name")] string name)
        {
            try { return ResponseJsonReport.Success(Portal.CloseGlobalLibrary(name).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"CloseGlobalLibrary failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        // ── Safety Runtime Groups ────────────────────────────────────────────────

        [McpServerTool(Name = "CreateSafetyRuntimeGroup"), Description("[L2][Safety][Write] Create a new F-Runtime group on an F-CPU.")]
        public static ResponseJsonReport CreateSafetyRuntimeGroup(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("F-Runtime group name")] string groupName)
        {
            try { return ResponseJsonReport.Success(Portal.CreateSafetyRuntimeGroup(softwarePath, groupName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"CreateSafetyRuntimeGroup failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "DeleteSafetyRuntimeGroup"), Description("[L2][Safety][Destructive] Delete an F-Runtime group from an F-CPU.")]
        public static ResponseJsonReport DeleteSafetyRuntimeGroup(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath,
            [Description("F-Runtime group name")] string groupName)
        {
            try { return ResponseJsonReport.Success(Portal.DeleteSafetyRuntimeGroup(softwarePath, groupName).ToJsonString()); }
            catch (Exception ex) { throw new McpException($"DeleteSafetyRuntimeGroup failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
