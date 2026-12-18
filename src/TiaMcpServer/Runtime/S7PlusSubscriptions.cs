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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
#if HAS_S7COMMPLUS
using S7CommPlusDriver;
using S7CommPlusDriver.ClientApi;
#endif

namespace TiaMcpServer.Runtime
{
    internal static class S7PlusSubscriptions
    {
#if HAS_S7COMMPLUS
        private sealed class SubSession
        {
            public string Id { get; set; } = "";
            public string Ip { get; set; } = "";
            public string DeviceIdentity { get; set; } = "";
            public ushort CycleTimeMs { get; set; }
            public int LanguageId { get; set; } = 1033;
            public bool IsAlarm { get; set; }
            public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
            public S7CommPlusConnection Conn { get; set; } = null!;
            public List<string> Symbols { get; set; } = new();
            public object Gate { get; } = new();
        }

        private static readonly ConcurrentDictionary<string, SubSession> Sessions = new(StringComparer.Ordinal);
#endif

        public static JsonObject Create(
            string ip, string symbolsJson, int cycleTimeMs = 500,
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            var names = (JsonNode.Parse(string.IsNullOrWhiteSpace(symbolsJson) ? "[]" : symbolsJson)?.AsArray() ?? new JsonArray())
                .Select(n => n?.GetValue<string>() ?? "")
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (names.Count == 0)
                throw new ArgumentException("symbolsJson must contain at least one symbol name.");

            if (Sessions.Count >= 8)
                return new JsonObject { ["error"] = "Max active S7Plus subscriptions (8) reached. Delete an existing subscription first." };

            ushort cycle = (ushort)Math.Max(100, Math.Min(60000, cycleTimeMs));
            int clamped = S7PlusSymbolSelect.ClampTimeout(timeoutMs);

            var conn = new S7CommPlusConnection { AllowPlaintextSession = allowPlaintext };
            int res = conn.Connect(ip, password ?? "", username ?? "", clamped);
            if (res != 0)
                return new JsonObject { ["connected"] = false, ["error"] = $"S7CommPlus connect to {ip} failed (res={res})." };

            try
            {
                string identity = conn.CpuSystemVersion ?? $"{conn.CpuOrderNumber} {conn.CpuFirmwareVersion}".Trim();
                if (!string.IsNullOrWhiteSpace(expectIdentityContains) &&
                    identity.IndexOf(expectIdentityContains, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    conn.Disconnect();
                    return new JsonObject { ["connected"] = true, ["deviceIdentity"] = identity, ["error"] = $"Identity guard tripped: '{identity}' does not contain '{expectIdentityContains}'." };
                }

                int bRes = conn.Browse(out var vars);
                if (bRes != 0 || vars == null)
                {
                    conn.Disconnect();
                    return new JsonObject { ["error"] = $"Browse failed (res={bRes})." };
                }

                var byName = vars.Where(v => v?.Name != null)
                    .GroupBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                var tags = new List<PlcTag>();
                var missing = new JsonArray();
                foreach (var name in names)
                {
                    if (!byName.TryGetValue(name, out var vi))
                    {
                        missing.Add(name);
                        continue;
                    }
                    var tag = PlcTags.TagFactory(vi.Name, new ItemAddress(vi.AccessSequence), vi.Softdatatype);
                    if (tag != null) tags.Add(tag);
                    else missing.Add(name);
                }

                if (tags.Count == 0)
                {
                    conn.Disconnect();
                    return new JsonObject { ["error"] = "No valid/supported symbols found for subscription.", ["missing"] = missing };
                }

                int subRes = conn.SubscriptionCreate(tags, cycle);
                if (subRes != 0)
                {
                    conn.Disconnect();
                    return new JsonObject { ["error"] = $"SubscriptionCreate failed (res={subRes})." };
                }

                string id = "s7sub_" + Guid.NewGuid().ToString("N").Substring(0, 10);
                Sessions[id] = new SubSession
                {
                    Id = id,
                    Ip = ip,
                    DeviceIdentity = identity,
                    CycleTimeMs = cycle,
                    Conn = conn,
                    Symbols = tags.Select(t => t.Name).ToList()
                };

                var arr = new JsonArray();
                foreach (var s in tags) arr.Add(s.Name);

                return new JsonObject
                {
                    ["created"] = true,
                    ["subscriptionId"] = id,
                    ["subscriptionObjectId"] = conn.ActiveSubscriptionObjectId,
                    ["ip"] = ip,
                    ["deviceIdentity"] = identity,
                    ["cycleTimeMs"] = cycle,
                    ["subscribedSymbols"] = arr,
                    ["missing"] = missing
                };
            }
            catch
            {
                try { conn.Disconnect(); } catch { }
                throw;
            }
#endif
        }

        public static JsonObject Poll(string subscriptionId, int timeoutMs = 5000, int maxNotifications = 1)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            if (!Sessions.TryGetValue(subscriptionId ?? "", out var session))
                return new JsonObject { ["error"] = $"Unknown subscriptionId '{subscriptionId}'." };

            int count = Math.Max(1, Math.Min(20, maxNotifications));
            int clamped = S7PlusSymbolSelect.ClampTimeout(timeoutMs);
            var frames = new JsonArray();

            lock (session.Gate)
            {
                for (int i = 0; i < count; i++)
                {
                    int res = session.Conn.SubscriptionPollOnce(clamped, out var updates, out var plcTs);
                    if (res != 0)
                    {
                        if (i == 0)
                            return new JsonObject { ["subscriptionId"] = subscriptionId, ["status"] = res, ["error"] = $"SubscriptionPollOnce failed/timed out (res={res})." };
                        break;
                    }

                    var vals = new JsonArray();
                    foreach (var u in updates)
                    {
                        vals.Add(new JsonObject
                        {
                            ["name"] = u.Name,
                            ["value"] = S7PlusSymbolSelect.ToJson(u.Value),
                            ["quality"] = S7PlusSymbolSelect.QualityText(u.Quality)
                        });
                    }
                    frames.Add(new JsonObject
                    {
                        ["plcTimestampUtc"] = plcTs == DateTime.MinValue ? null : plcTs.ToString("O"),
                        ["updates"] = vals
                    });
                }
            }

            return new JsonObject
            {
                ["subscriptionId"] = subscriptionId,
                ["framesCount"] = frames.Count,
                ["frames"] = frames
            };
#endif
        }

        public static JsonObject Delete(string subscriptionId)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            if (!Sessions.TryRemove(subscriptionId ?? "", out var session))
                return new JsonObject { ["deleted"] = false, ["error"] = $"Unknown subscriptionId '{subscriptionId}'." };

            lock (session.Gate)
            {
                int delRes = 0;
                try { delRes = session.IsAlarm ? session.Conn.AlarmSubscriptionDelete() : session.Conn.SubscriptionDelete(); } catch { }
                try { session.Conn.Disconnect(); } catch { }
                return new JsonObject { ["deleted"] = true, ["subscriptionId"] = subscriptionId, ["status"] = delRes };
            }
#endif
        }

        public static JsonObject CreateAlarm(
            string ip, int languageId = 1033,
            string password = "", string username = "", bool allowPlaintext = false,
            string expectIdentityContains = "", int timeoutMs = 5000)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            if (Sessions.Count >= 8)
                return new JsonObject { ["error"] = "Max active S7Plus subscriptions (8) reached. Delete an existing subscription first." };

            int clamped = S7PlusSymbolSelect.ClampTimeout(timeoutMs);
            var conn = new S7CommPlusConnection { AllowPlaintextSession = allowPlaintext };
            int res = conn.Connect(ip, password ?? "", username ?? "", clamped);
            if (res != 0)
                return new JsonObject { ["connected"] = false, ["error"] = $"S7CommPlus connect to {ip} failed (res={res})." };

            try
            {
                string identity = conn.CpuSystemVersion ?? $"{conn.CpuOrderNumber} {conn.CpuFirmwareVersion}".Trim();
                if (!string.IsNullOrWhiteSpace(expectIdentityContains) &&
                    identity.IndexOf(expectIdentityContains, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    conn.Disconnect();
                    return new JsonObject { ["connected"] = true, ["deviceIdentity"] = identity, ["error"] = $"Identity guard tripped: '{identity}' does not contain '{expectIdentityContains}'." };
                }

                int subRes = conn.AlarmSubscriptionCreate();
                if (subRes != 0)
                {
                    conn.Disconnect();
                    return new JsonObject { ["error"] = $"AlarmSubscriptionCreate failed (res={subRes})." };
                }

                string id = "s7alm_" + Guid.NewGuid().ToString("N").Substring(0, 10);
                Sessions[id] = new SubSession
                {
                    Id = id,
                    Ip = ip,
                    DeviceIdentity = identity,
                    LanguageId = languageId,
                    IsAlarm = true,
                    Conn = conn
                };

                return new JsonObject
                {
                    ["created"] = true,
                    ["subscriptionId"] = id,
                    ["alarmSubscriptionObjectId"] = conn.ActiveAlarmSubscriptionObjectId,
                    ["ip"] = ip,
                    ["deviceIdentity"] = identity,
                    ["languageId"] = languageId
                };
            }
            catch
            {
                try { conn.Disconnect(); } catch { }
                throw;
            }
#endif
        }

        public static JsonObject PollAlarm(string subscriptionId, int timeoutMs = 5000, int maxNotifications = 1)
        {
#if !HAS_S7COMMPLUS
            return new JsonObject { ["error"] = "S7CommPlusDriver is not included in this build." };
#else
            if (!Sessions.TryGetValue(subscriptionId ?? "", out var session) || !session.IsAlarm)
                return new JsonObject { ["error"] = $"Unknown alarm subscriptionId '{subscriptionId}'." };

            int count = Math.Max(1, Math.Min(20, maxNotifications));
            int clamped = S7PlusSymbolSelect.ClampTimeout(timeoutMs);
            var frames = new JsonArray();

            lock (session.Gate)
            {
                for (int i = 0; i < count; i++)
                {
                    int res = session.Conn.AlarmSubscriptionPollOnce(clamped, session.LanguageId, out var alarms, out var plcTs);
                    if (res != 0)
                    {
                        if (i == 0)
                            return new JsonObject { ["subscriptionId"] = subscriptionId, ["status"] = res, ["error"] = $"AlarmSubscriptionPollOnce failed/timed out (res={res})." };
                        break;
                    }

                    var arr = new JsonArray();
                    foreach (var a in alarms)
                        arr.Add(a.ToString());

                    frames.Add(new JsonObject
                    {
                        ["plcTimestampUtc"] = plcTs == DateTime.MinValue ? null : plcTs.ToString("O"),
                        ["alarms"] = arr
                    });
                }
            }

            return new JsonObject
            {
                ["subscriptionId"] = subscriptionId,
                ["framesCount"] = frames.Count,
                ["frames"] = frames
            };
#endif
        }
    }
}
