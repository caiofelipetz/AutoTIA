/*
 * MIT License
 *
 * Block properties & IdentES decoder ported from gijzelaerr/s7commplus (block_properties.py).
 * Copyright (c) s7commplus contributors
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
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml.Linq;
#if HAS_S7COMMPLUS
using S7CommPlusDriver;
#endif

namespace TiaMcpServer.Runtime
{
    internal static class S7PlusBlockProperties
    {
        private static readonly List<uint> BlockPropertyAttributes = new()
        {
            233,  // ObjectVariableTypeName
            2521, // Block.BlockNumber
            2523, // Block.BlockLanguage
            2454, // Block.LoadMemory
            2451, // Block.WorkMemory
            2453, // Block.CodeModified
            2543, // Block.InterfaceModified
            2529, // Block.DataModified
            8067, // Block.LastLoaded
            4287, // ASObjectES.Title
            4288, // ASObjectES.Comment
            2449, // Block.IdentES
            7833, // DB TypeInfo RID
        };

        private static string MapBlockLanguage(uint lang) => lang switch
        {
            1 => "AWL/STL",
            2 => "KOP/LAD",
            3 => "FUP/FBD",
            4 => "SCL",
            5 => "DB",
            6 => "GRAPH",
            7 => "SDB",
            8 => "CPU_DB",
            17 => "F-STL",
            18 => "F-LAD",
            19 => "F-FBD",
            20 => "F-DB",
            _ => $"LANG_{lang}"
        };

#if HAS_S7COMMPLUS
        internal static JsonObject Query(S7CommPlusConnection conn, string block, string blockType = "DB")
        {
            if (string.IsNullOrWhiteSpace(block))
                throw new ArgumentException("block name or number is required.");

            string kind = (blockType ?? "DB").Trim().ToUpperInvariant();
            uint targetRid = 0;

            if (kind == "DB")
            {
                if (uint.TryParse(block.Trim(), out uint dbNum))
                {
                    targetRid = 0x8A0E0000u | dbNum;
                }
                else
                {
                    int dbRes = conn.GetListOfDatablocks(out var dbs);
                    if (dbRes != 0 || dbs == null)
                        return new JsonObject { ["error"] = $"GetListOfDatablocks failed (res={dbRes})." };

                    var match = dbs.FirstOrDefault(d => string.Equals(d.db_name?.Trim('"'), block.Trim().Trim('"'), StringComparison.OrdinalIgnoreCase));
                    if (match.db_block_relid == 0)
                        return new JsonObject { ["error"] = $"DataBlock '{block}' not found on PLC." };
                    targetRid = match.db_block_relid;
                }
            }
            else
            {
                // For FB/FC/OB, resolve via Browse or explicit RID if numeric > 0x00010000
                if (uint.TryParse(block.Trim(), out uint rawRid) && rawRid > 0xFFFF)
                {
                    targetRid = rawRid;
                }
                else
                {
                    return new JsonObject { ["error"] = $"Block type '{kind}' requires a DataBlock name/number or a full block RelId." };
                }
            }

            int res = conn.ExploreWithAttributes(targetRid, BlockPropertyAttributes, out var objs, childsRecursive: 0);
            if (res != 0 || objs.Count == 0)
                return new JsonObject { ["error"] = $"ExploreWithAttributes failed for RID 0x{targetRid:X8} (res={res})." };

            var obj = objs[0];
            var result = new JsonObject
            {
                ["relId"] = $"0x{targetRid:X8}",
                ["classId"] = obj.ClassId
            };

            foreach (var kv in obj.Attributes)
            {
                switch (kv.Key)
                {
                    case 233:
                        result["name"] = kv.Value?.ToString() ?? "";
                        break;
                    case 2521:
                        if (TryToUInt64(kv.Value, out ulong num)) result["blockNumber"] = num;
                        break;
                    case 2523:
                        if (TryToUInt64(kv.Value, out ulong lang))
                        {
                            result["blockLanguageId"] = lang;
                            result["blockLanguage"] = MapBlockLanguage((uint)lang);
                        }
                        break;
                    case 2454:
                        if (TryToUInt64(kv.Value, out ulong loadMem)) result["loadMemoryBytes"] = loadMem;
                        break;
                    case 2451:
                        if (TryToUInt64(kv.Value, out ulong workMem)) result["workMemoryBytes"] = workMem;
                        break;
                    case 2453:
                        if (TryToUtcIso(kv.Value, out string? codeMod)) result["codeModifiedUtc"] = codeMod;
                        break;
                    case 2543:
                        if (TryToUtcIso(kv.Value, out string? ifaceMod)) result["interfaceModifiedUtc"] = ifaceMod;
                        break;
                    case 2529:
                        if (TryToUtcIso(kv.Value, out string? dataMod)) result["dataModifiedUtc"] = dataMod;
                        break;
                    case 8067:
                        if (TryToUtcIso(kv.Value, out string? lastLoad)) result["lastLoadedUtc"] = lastLoad;
                        break;
                    case 4287:
                        result["title"] = kv.Value?.ToString() ?? "";
                        break;
                    case 4288:
                        result["comment"] = kv.Value?.ToString() ?? "";
                        break;
                    case 7833:
                        if (TryToUInt64(kv.Value, out ulong tiRid)) result["dbTypeInfoRid"] = $"0x{tiRid:X8}";
                        break;
                    case 2449:
                        ParseIdentEs(kv.Value, result);
                        break;
                }
            }

            return result;
        }

        private static bool TryToUInt64(PValue? val, out ulong number)
        {
            number = 0;
            if (val == null) return false;
            return ulong.TryParse(val.ToString(), out number);
        }

        private static bool TryToUtcIso(PValue? val, out string? iso)
        {
            iso = null;
            if (!TryToUInt64(val, out ulong ns) || ns == 0) return false;
            try
            {
                long ticks = (long)(ns / 100);
                var dt = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(ticks);
                iso = dt.ToString("O");
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void ParseIdentEs(PValue? val, JsonObject result)
        {
            if (val is not ValueBlob blob) return;
            try
            {
                byte[]? raw = blob.GetValue();
                if (raw == null || raw.Length <= 4) return;
                var bd = new BlobDecompressor();
                string xml = bd.decompress(raw, 4);
                if (string.IsNullOrWhiteSpace(xml)) return;

                result["identEsXml"] = xml;
                var doc = XDocument.Parse(xml);
                var header = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "HeaderData");
                if (header != null)
                {
                    var ident = new JsonObject();
                    foreach (var el in header.Elements())
                    {
                        ident[el.Name.LocalName] = el.Value;
                        if (el.Name.LocalName == "DatablockType")
                        {
                            foreach (var attr in el.Attributes())
                                ident["datablockType_" + attr.Name.LocalName] = attr.Value;
                        }
                    }
                    result["identEs"] = ident;
                }
            }
            catch
            {
                // Keep non-fatal if IdentES XML cannot be decompressed/parsed on a particular firmware
            }
        }
#endif
    }
}
