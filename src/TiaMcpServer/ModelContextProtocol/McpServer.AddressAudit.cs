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
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        private static readonly Regex PlcAddrRegex = new Regex(@"^%?([IQM])([XBWD])?(\d+)(?:\.([0-7]))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        [McpServerTool(Name = "AuditPlcAddressConflicts"), Description("[L2][PLC-Audit][Offline] Detect overlapping %I/%Q/%M addresses (bit vs byte/word/dword) from a JSON list of {name, address} tag entries.")]
        public static ResponseJsonReport AuditPlcAddressConflicts(
            [Description("JSON array of {name, address} objects")] string tagsJson)
        {
            try
            {
                var items = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(
                    tagsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<Dictionary<string, string>>();

                var spans = new List<(string Name, string Raw, string Area, Dictionary<int, int> Bytes)>();
                foreach (var item in items)
                {
                    item.TryGetValue("name", out var name);
                    item.TryGetValue("address", out var addr);
                    if (string.IsNullOrWhiteSpace(addr)) continue;

                    var m = PlcAddrRegex.Match(addr!.Trim());
                    if (!m.Success) continue;

                    string area = m.Groups[1].Value.ToUpperInvariant();
                    string width = m.Groups[2].Success ? m.Groups[2].Value.ToUpperInvariant() : "";
                    int byteIdx = int.Parse(m.Groups[3].Value);
                    var map = new Dictionary<int, int>();

                    if (m.Groups[4].Success)
                    {
                        int bit = int.Parse(m.Groups[4].Value);
                        map[byteIdx] = 1 << bit;
                    }
                    else
                    {
                        int len = width switch { "B" => 1, "W" => 2, "D" => 4, _ => 1 };
                        for (int k = 0; k < len; k++) map[byteIdx + k] = 0xFF;
                    }
                    spans.Add((name ?? "", addr.Trim(), area, map));
                }

                var conflicts = new List<object>();
                for (int i = 0; i < spans.Count; i++)
                {
                    for (int j = i + 1; j < spans.Count; j++)
                    {
                        if (spans[i].Area != spans[j].Area) continue;
                        var shared = spans[i].Bytes.Keys.Intersect(spans[j].Bytes.Keys)
                            .Where(b => (spans[i].Bytes[b] & spans[j].Bytes[b]) != 0)
                            .OrderBy(b => b)
                            .ToList();
                        if (shared.Count > 0)
                        {
                            conflicts.Add(new
                            {
                                area = spans[i].Area,
                                tagA = new { name = spans[i].Name, address = spans[i].Raw },
                                tagB = new { name = spans[j].Name, address = spans[j].Raw },
                                overlappingBytes = shared
                            });
                        }
                    }
                }

                return ResponseJsonReport.Success(JsonSerializer.Serialize(new
                {
                    checkedTags = spans.Count,
                    conflictCount = conflicts.Count,
                    conflicts
                }));
            }
            catch (Exception ex)
            {
                throw new McpException($"AuditPlcAddressConflicts failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
