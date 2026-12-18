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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
#if HAS_S7COMMPLUS
using S7CommPlusDriver;
using S7CommPlusDriver.ClientApi;
#endif

namespace TiaMcpServer.Runtime
{
    /// <summary>
    /// Extended S7CommPlus diagnostics, alarm reading, DB listing, symbolic writes,
    /// and CPU RUN/STOP control. Kept separate from S7PlusSymbolReader.cs so
    /// S7PlusSymbolReadTests' read-only static check on S7PlusSymbolReader remains intact.
    /// </summary>
    internal static class S7PlusControlAndDiag
    {
        private static readonly BoundedExclusiveRunner Runner = new BoundedExclusiveRunner();

#if HAS_S7COMMPLUS
        private sealed class ConnHolder
        {
            private volatile S7CommPlusConnection? _conn;
            public void Set(S7CommPlusConnection? c) => _conn = c;
            public void Abort() { try { _conn?.Disconnect(); } catch { } }
        }

        private static string MapActualOperatingState(int raw) => raw switch
        {
            0x08 => "RUN",
            0x04 => "STOP",
            0x06 => "STARTUP",
            _ => $"UNKNOWN(0x{raw:X2})"
        };

        private static string GetIdentity(S7CommPlusConnection conn) =>
            conn.CpuSystemVersion ?? $"{conn.CpuOrderNumber} {conn.CpuFirmwareVersion}".Trim();

        private static JsonObject RunWithConnection(
            string ip, string password, string username, bool allowPlaintext,
            string expectIdentityContains, int timeoutMs,
            Func<S7CommPlusConnection, string, JsonObject> work)
        {
            var holder = new ConnHolder();
            int clamped = S7PlusSymbolSelect.ClampTimeout(timeoutMs);
            int budget = Math.Min(300000, clamped * 6 + 15000);

            var st = Runner.Run(() =>
            {
                var origOut = Console.Out;
                var captured = new StringWriter();
                Console.SetOut(TextWriter.Synchronized(captured));
                S7CommPlusConnection? conn = null;
                try
                {
                    conn = new S7CommPlusConnection { AllowPlaintextSession = allowPlaintext };
                    holder.Set(conn);
                    int res = conn.Connect(ip, password ?? "", username ?? "", clamped);
                    if (res != 0)
                    {
                        conn = null;
                        return new JsonObject
                        {
                            ["connected"] = false,
                            ["error"] = $"S7CommPlus connect to {ip} failed (res={res}). Ensure port 102 is reachable, the PLC is S7-1200/1500 (S7-300/400 do not support S7CommPlus — use ReadPlcLiveValuesS7), and TLS/allowPlaintext or UMAC credentials match."
                        };
                    }

                    string identity = GetIdentity(conn);
                    string? devName = S7PlusDeviceCatalog.DeviceName(identity);
                    string? devFamily = S7PlusDeviceCatalog.DeviceFamily(identity);
                    if (!string.IsNullOrWhiteSpace(expectIdentityContains) &&
                        identity.IndexOf(expectIdentityContains, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        return new JsonObject
                        {
                            ["connected"] = true,
                            ["deviceIdentity"] = identity,
                            ["deviceName"] = devName,
                            ["deviceFamily"] = devFamily,
                            ["identityConfirmed"] = false,
                            ["error"] = $"Identity guard tripped: '{identity}' does not contain '{expectIdentityContains}'."
                        };
                    }

                    var result = work(conn, identity);
                    result["connected"] = true;
                    result["deviceIdentity"] = identity;
                    if (devName != null) result["deviceName"] = devName;
                    if (devFamily != null) result["deviceFamily"] = devFamily;
                    if (!string.IsNullOrWhiteSpace(expectIdentityContains))
                        result["identityConfirmed"] = true;
                    return result;
                }
                finally
                {
                    holder.Set(null);
                    try { conn?.Disconnect(); } catch { }
                    Console.SetOut(origOut);
                }
            }, budget, holder.Abort, 3000, out var done, out var thrown);

            return st switch
            {
                BoundedExclusiveRunner.Status.Completed => done!,
                BoundedExclusiveRunner.Status.Busy => new JsonObject { ["connected"] = false, ["error"] = $"S7CommPlus runner busy ({Runner.BusySeconds}s)." },
                BoundedExclusiveRunner.Status.TimedOut => new JsonObject { ["connected"] = false, ["error"] = $"S7CommPlus call to {ip} timed out after {budget / 1000}s." },
                _ => new JsonObject { ["connected"] = false, ["error"] = $"S7CommPlus threw {thrown?.GetType().Name}: {thrown?.Message}" }
            };
        }
#endif

        public static JsonObject GetStateAndProtection(
            string ip, string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            return RunWithConnection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs, (conn, _) =>
            {
                int opRes = conn.GetPlcOperatingStateActual(out int rawState);
                int protRes = conn.GetProtectionLevels(out uint effProt, out uint actProt);

                var comm = new CommRessources();
                int commRes = comm.ReadFree(conn);

                return new JsonObject
                {
                    ["operatingState"] = opRes == 0 ? MapActualOperatingState(rawState) : $"ERROR({opRes})",
                    ["operatingStateRaw"] = rawState,
                    ["plaintextSession"] = conn.PlaintextSessionActive,
                    ["protectionLevelKnown"] = conn.ProtectionLevelKnown,
                    ["effectiveProtectionLevel"] = protRes == 0 && conn.ProtectionLevelKnown ? (JsonNode)effProt : null,
                    ["activeProtectionLevel"] = protRes == 0 && conn.ProtectionLevelKnown ? (JsonNode)actProt : null,
                    ["freeResources"] = commRes == 0 ? new JsonObject
                    {
                        ["subscriptionsFree"] = comm.PlcSubscriptionsFree,
                        ["attributesFree"] = comm.PlcAttributesFree,
                        ["subscriptionMemoryFree"] = comm.SubscriptionMemoryFree
                    } : null
                };
            });
#endif
        }

        public static JsonObject GetAlarms(
            string ip, int languageId = 1033, bool includeConfigured = false,
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            return RunWithConnection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs, (conn, _) =>
            {
                int activeRes = conn.GetActiveAlarms(out var activeList, languageId);
                var activeArr = new JsonArray();
                if (activeRes == 0 && activeList != null)
                {
                    foreach (var a in activeList.Take(200))
                    {
                        activeArr.Add(new JsonObject
                        {
                            ["cpuAlarmId"] = a.CpuAlarmId,
                            ["messageType"] = a.MessageType,
                            ["alarmDomain"] = a.AlarmDomain,
                            ["sequenceCounter"] = a.SequenceCounter,
                            ["allStatesInfo"] = a.AllStatesInfo,
                            ["alarmText"] = a.AlarmTexts?.AlarmText ?? "",
                            ["infoText"] = a.AlarmTexts?.Infotext ?? ""
                        });
                    }
                }

                var obj = new JsonObject
                {
                    ["languageId"] = languageId,
                    ["activeAlarmsStatus"] = activeRes,
                    ["activeCount"] = activeArr.Count,
                    ["activeAlarms"] = activeArr
                };

                if (includeConfigured)
                {
                    var dict = new Dictionary<ulong, AlarmData>();
                    int expRes = conn.ExploreASAlarms(ref dict, languageId);
                    var cfgArr = new JsonArray();
                    if (expRes == 0)
                    {
                        foreach (var kv in dict.Take(200))
                        {
                            cfgArr.Add(new JsonObject
                            {
                                ["alarmId"] = kv.Key,
                                ["relationId"] = kv.Value.RelationId,
                                ["alarmText"] = kv.Value.AlText?.AlarmText ?? ""
                            });
                        }
                    }
                    obj["configuredAlarmsStatus"] = expRes;
                    obj["configuredCount"] = dict.Count;
                    obj["configuredAlarms"] = cfgArr;
                }

                return obj;
            });
#endif
        }

        public static JsonObject ListDatablocks(
            string ip, bool includeComments = false, int maxComments = 20, bool includeLineComments = false,
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            return RunWithConnection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs, (conn, _) =>
            {
                int res = conn.GetListOfDatablocks(out var dbs);
                var arr = new JsonArray();
                int commented = 0;
                if (res == 0 && dbs != null)
                {
                    foreach (var db in dbs)
                    {
                        var item = new JsonObject
                        {
                            ["name"] = db.db_name ?? "",
                            ["number"] = db.db_number,
                            ["relId"] = db.db_block_relid,
                            ["typeInfoRelId"] = db.db_block_ti_relid
                        };
                        if (includeComments && commented < maxComments)
                        {
                            if (conn.GetCommentsXml(db.db_block_relid, out string lineXml, out string dbXml) == 0)
                            {
                                item["dbCommentXml"] = dbXml ?? "";
                                item["lineCommentXmlLength"] = lineXml?.Length ?? 0;
                                if (includeLineComments)
                                    item["lineCommentXml"] = lineXml ?? "";
                            }
                            commented++;
                        }
                        arr.Add(item);
                    }
                }
                return new JsonObject
                {
                    ["status"] = res,
                    ["count"] = arr.Count,
                    ["datablocks"] = arr
                };
            });
#endif
        }

        public static JsonObject GetBlockProperties(
            string ip, string block, string blockType = "DB",
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            return RunWithConnection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs,
                (conn, _) => S7PlusBlockProperties.Query(conn, block, blockType));
#endif
        }

        public static JsonObject ReadAreaRaw(
            string ip, string area = "DB", int dbNumber = 1, int startByte = 0, int byteCount = 4,
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            int clampedCount = Math.Max(1, Math.Min(256, byteCount));
            if (startByte < 0) throw new ArgumentException("startByte must be >= 0.");
            string normArea = (area ?? "DB").Trim().ToUpperInvariant();
            uint areaId = normArea switch
            {
                "DB" => 0x8A0E0000u | (uint)Math.Max(1, dbNumber),
                "I" or "E" or "PE" => (uint)Ids.NativeObjects_theIArea_Rid,
                "Q" or "A" or "PA" => (uint)Ids.NativeObjects_theQArea_Rid,
                "M" or "MK" => (uint)Ids.NativeObjects_theMArea_Rid,
                _ => throw new ArgumentException("area must be 'DB', 'M', 'I', or 'Q'.")
            };

            return RunWithConnection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs, (conn, _) =>
            {
                var tags = new List<PlcTag>(clampedCount);
                for (int i = 0; i < clampedCount; i++)
                {
                    var addr = new ItemAddress(areaId, (uint)(startByte + i));
                    tags.Add(new PlcTagByte($"{normArea}{(normArea == "DB" ? dbNumber.ToString() : "")}.B{startByte + i}", addr, Softdatatype.S7COMMP_SOFTDATATYPE_BYTE));
                }
                int res = conn.ReadTags(tags);
                var bytesArr = new JsonArray();
                var hexParts = new List<string>(clampedCount);
                foreach (var t in tags.Cast<PlcTagByte>())
                {
                    bytesArr.Add(t.Value);
                    hexParts.Add(t.Value.ToString("X2"));
                }
                return new JsonObject
                {
                    ["status"] = res,
                    ["area"] = normArea,
                    ["dbNumber"] = normArea == "DB" ? dbNumber : 0,
                    ["startByte"] = startByte,
                    ["byteCount"] = clampedCount,
                    ["hex"] = string.Join(" ", hexParts),
                    ["bytes"] = bytesArr
                };
            });
#endif
        }

        public static JsonObject WriteSymbols(
            string ip, string writesJson, bool dryRun = true,
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int maxItems = 50, int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            if (!dryRun && string.IsNullOrWhiteSpace(expectIdentityContains))
                throw new ArgumentException("expectIdentityContains is required when dryRun=false to prevent writing to the wrong PLC.");

            var parsed = JsonNode.Parse(string.IsNullOrWhiteSpace(writesJson) ? "[]" : writesJson)?.AsArray()
                ?? throw new ArgumentException("writesJson must be a JSON array of {name, value} objects.");
            if (parsed.Count == 0 || parsed.Count > maxItems)
                throw new ArgumentException($"writesJson must contain between 1 and {maxItems} entries.");

            return RunWithConnection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs, (conn, _) =>
            {
                int bRes = conn.Browse(out var varList);
                if (bRes != 0 || varList == null)
                    return new JsonObject { ["error"] = $"Browse failed (res={bRes})." };

                var byName = varList.GroupBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var tags = new List<PlcTag>();
                var plan = new JsonArray();

                foreach (var node in parsed)
                {
                    var obj = node?.AsObject() ?? throw new ArgumentException("Each write entry must be a JSON object.");
                    string sym = obj["name"]?.GetValue<string>() ?? "";
                    JsonNode? valNode = obj["value"];

                    var expanded = new List<(string Symbol, JsonNode? Value)>();
                    ExpandWriteTarget(sym, valNode, expanded);
                    if (expanded.Count == 0)
                        return new JsonObject { ["error"] = $"Empty write entry for '{sym}'. Nothing was written." };

                    foreach (var entry in expanded)
                    {
                        if (!byName.TryGetValue(entry.Symbol, out var info))
                            return new JsonObject { ["error"] = $"Symbol '{entry.Symbol}' not found on PLC. Nothing was written." };

                        var tag = PlcTags.TagFactory(entry.Symbol, new ItemAddress(info.AccessSequence), info.Softdatatype);
                        if (tag == null)
                            return new JsonObject { ["error"] = $"Symbol '{entry.Symbol}' has unsupported datatype for S7CommPlus tag write. Nothing was written." };

                        if (!TryAssignTagValue(tag, entry.Value, out string err))
                            return new JsonObject { ["error"] = $"Invalid value for '{entry.Symbol}': {err}. Nothing was written." };

                        tags.Add(tag);
                        plan.Add(new JsonObject { ["name"] = entry.Symbol, ["targetValue"] = entry.Value?.DeepClone() });
                    }
                }

                if (dryRun)
                {
                    return new JsonObject
                    {
                        ["dryRun"] = true,
                        ["plannedWrites"] = plan
                    };
                }

                int wRes = conn.WriteTags(tags);
                var results = new JsonArray();
                foreach (var t in tags)
                {
                    results.Add(new JsonObject
                    {
                        ["name"] = t.Name,
                        ["lastWriteError"] = t.LastWriteError
                    });
                }

                return new JsonObject
                {
                    ["dryRun"] = false,
                    ["writeStatus"] = wRes,
                    ["results"] = results
                };
            });
#endif
        }

        public static JsonObject SetOperatingState(
            string ip, string targetState, bool dryRun = true, string confirmAction = "",
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            string norm = (targetState ?? "").Trim().ToUpperInvariant();
            int stateCode = norm switch
            {
                "RUN" => 0x03,
                "STOP" => 0x01,
                _ => throw new ArgumentException("targetState must be 'RUN' or 'STOP'.")
            };

            if (!dryRun)
            {
                if (string.IsNullOrWhiteSpace(expectIdentityContains))
                    throw new ArgumentException("expectIdentityContains is mandatory when dryRun=false.");
                string expectedConfirm = norm == "RUN" ? "CONFIRM_RUN" : "CONFIRM_STOP";
                if (!string.Equals(confirmAction, expectedConfirm, StringComparison.Ordinal))
                    throw new ArgumentException($"confirmAction must be '{expectedConfirm}' when dryRun=false.");
            }

            return RunWithConnection(ip, password, username, allowPlaintext, expectIdentityContains, timeoutMs, (conn, _) =>
            {
                conn.GetPlcOperatingStateActual(out int beforeRaw);
                string before = MapActualOperatingState(beforeRaw);

                if (dryRun)
                {
                    return new JsonObject
                    {
                        ["dryRun"] = true,
                        ["currentState"] = before,
                        ["plannedTargetState"] = norm
                    };
                }

                int setRes = conn.SetPlcOperatingState(stateCode);
                System.Threading.Thread.Sleep(300);
                conn.GetPlcOperatingStateActual(out int afterRaw);

                return new JsonObject
                {
                    ["dryRun"] = false,
                    ["commandStatus"] = setRes,
                    ["stateBefore"] = before,
                    ["stateAfter"] = MapActualOperatingState(afterRaw)
                };
            });
#endif
        }

#if HAS_S7COMMPLUS
        private static bool TryAssignTagValue(PlcTag tag, JsonNode? valNode, out string error)
        {
            error = "";
            if (valNode == null) { error = "value is null"; return false; }
            try
            {
                switch (tag)
                {
                    case PlcTagBool t: t.Value = valNode.GetValue<bool>(); return true;
                    case PlcTagByte t: t.Value = valNode.GetValue<byte>(); return true;
                    case PlcTagSInt t: t.Value = valNode.GetValue<sbyte>(); return true;
                    case PlcTagUSInt t: t.Value = valNode.GetValue<byte>(); return true;
                    case PlcTagInt t: t.Value = valNode.GetValue<short>(); return true;
                    case PlcTagUInt t: t.Value = valNode.GetValue<ushort>(); return true;
                    case PlcTagWord t: t.Value = valNode.GetValue<ushort>(); return true;
                    case PlcTagDInt t: t.Value = valNode.GetValue<int>(); return true;
                    case PlcTagUDInt t: t.Value = valNode.GetValue<uint>(); return true;
                    case PlcTagDWord t: t.Value = valNode.GetValue<uint>(); return true;
                    case PlcTagLInt t: t.Value = valNode.GetValue<long>(); return true;
                    case PlcTagULInt t: t.Value = valNode.GetValue<ulong>(); return true;
                    case PlcTagLWord t: t.Value = valNode.GetValue<ulong>(); return true;
                    case PlcTagReal t: t.Value = valNode.GetValue<float>(); return true;
                    case PlcTagLReal t: t.Value = valNode.GetValue<double>(); return true;
                    case PlcTagChar t:
                        string ch = valNode.GetValue<string>();
                        if (string.IsNullOrEmpty(ch)) { error = "char string is empty"; return false; }
                        t.Value = ch[0];
                        return true;
                    case PlcTagWChar t:
                        string wch = valNode.GetValue<string>();
                        if (string.IsNullOrEmpty(wch)) { error = "wchar string is empty"; return false; }
                        t.Value = wch[0];
                        return true;
                    case PlcTagString t: t.Value = valNode.GetValue<string>(); return true;
                    case PlcTagWString t: t.Value = valNode.GetValue<string>(); return true;
                    case PlcTagDate t: t.Value = DateTime.Parse(valNode.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture); return true;
                    case PlcTagTimeOfDay t:
                        t.Value = valNode.GetValueKind() == System.Text.Json.JsonValueKind.Number
                            ? valNode.GetValue<uint>()
                            : (uint)TimeSpan.Parse(valNode.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture).TotalMilliseconds;
                        return true;
                    case PlcTagTime t:
                        t.Value = valNode.GetValueKind() == System.Text.Json.JsonValueKind.Number
                            ? valNode.GetValue<int>()
                            : (int)TimeSpan.Parse(valNode.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture).TotalMilliseconds;
                        return true;
                    case PlcTagDTL t:
                        var dt = DateTime.Parse(valNode.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture);
                        t.Value = dt;
                        return true;
                    case PlcTagS5Time t:
                        long ms = valNode.GetValueKind() == System.Text.Json.JsonValueKind.Number
                            ? valNode.GetValue<long>()
                            : (long)TimeSpan.Parse(valNode.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture).TotalMilliseconds;
                        if (ms < 0) { error = "S5Time cannot be negative"; return false; }
                        if (ms <= 9990) { t.TimeBase = 0; t.TimeValue = (ushort)(ms / 10); }
                        else if (ms <= 99900) { t.TimeBase = 1; t.TimeValue = (ushort)(ms / 100); }
                        else if (ms <= 999000) { t.TimeBase = 2; t.TimeValue = (ushort)(ms / 1000); }
                        else { t.TimeBase = 3; t.TimeValue = (ushort)Math.Min(999, ms / 10000); }
                        return true;
                    default:
                        error = $"unsupported tag CLR type {tag.GetType().Name}";
                        return false;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
        private static void ExpandWriteTarget(string prefix, JsonNode? valNode, List<(string Symbol, JsonNode? Value)> output)
        {
            if (valNode is JsonObject obj)
            {
                foreach (var kv in obj)
                    ExpandWriteTarget(string.IsNullOrEmpty(prefix) ? kv.Key : $"{prefix}.{kv.Key}", kv.Value, output);
            }
            else if (valNode is JsonArray arr)
            {
                for (int i = 0; i < arr.Count; i++)
                    ExpandWriteTarget($"{prefix}[{i}]", arr[i], output);
            }
            else
            {
                output.Add((prefix, valNode));
            }
        }
#endif
    }
}
