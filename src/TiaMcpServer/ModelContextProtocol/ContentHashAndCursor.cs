/*
 * MIT License
 *
 * Copyright (c) 2026 Åukasz Czarnacki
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
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace TiaMcpServer.ModelContextProtocol
{
    internal static class ContentHashHelper
    {
        internal static string ComputeSha256(string content, string format = "xml")
        {
            var normalized = (content ?? string.Empty).Replace("\r\n", "\n");
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(normalized));
            var hex = BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
            return $"{format}:sha256:{hex}";
        }

        internal static string? TryComputeFileSha256(string path, string format = "xml")
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            return ComputeSha256(File.ReadAllText(path, Encoding.UTF8), format);
        }

        internal static string? TryExtractXmlBlockName(string xmlPath)
        {
            try
            {
                var doc = XDocument.Load(xmlPath);
                return doc.Descendants("Name").FirstOrDefault()?.Value?.Trim();
            }
            catch
            {
                return null;
            }
        }
    }

    internal static class CursorPaginationHelper
    {
        internal static (List<T> Items, string? NextCursor, int Total, int Offset) Paginate<T>(
            IReadOnlyList<T> allItems,
            string? cursor,
            int pageSize = 50)
        {
            int size = Math.Max(1, Math.Min(500, pageSize));
            int offset = DecodeOffset(cursor);
            if (offset < 0) offset = 0;
            if (offset >= allItems.Count)
                return (new List<T>(), null, allItems.Count, offset);

            var page = allItems.Skip(offset).Take(size).ToList();
            int nextOffset = offset + page.Count;
            string? nextCursor = nextOffset < allItems.Count ? EncodeOffset(nextOffset) : null;
            return (page, nextCursor, allItems.Count, offset);
        }

        private static string EncodeOffset(int offset)
            => Convert.ToBase64String(Encoding.UTF8.GetBytes($"v1:{offset}"));

        private static int DecodeOffset(string? cursor)
        {
            if (string.IsNullOrWhiteSpace(cursor)) return 0;
            try
            {
                var raw = Encoding.UTF8.GetString(Convert.FromBase64String(cursor.Trim()));
                if (raw.StartsWith("v1:", StringComparison.Ordinal) && int.TryParse(raw.Substring(3), out int offset))
                    return offset;
            }
            catch { }
            throw new ArgumentException($"Invalid pagination cursor '{cursor}'.");
        }
    }

    public static partial class McpServer
    {
        [McpServerTool(Name = "ListPlcBlocksPaged"), Description(
            "[L1][PLC-Software] List PLC blocks with cursor pagination to avoid huge JSON payloads on large projects.")]
        public static ResponseJsonReport ListPlcBlocksPaged(
            [Description("softwarePath: e.g. 'PLC_1'")] string softwarePath = "PLC_1",
            [Description("Optional block group path filter")] string groupPath = "",
            [Description("Optional opaque cursor from previous response")] string cursor = "",
            [Description("Page size (1..500, default 50)")] int pageSize = 50)
        {
            try
            {
                var all = Portal.GetBlocks(softwarePath, groupPath)
                    .Select(b => new JsonObject
                    {
                        ["name"] = b.Name,
                        ["number"] = b.Number,
                        ["programmingLanguage"] = b.ProgrammingLanguage.ToString(),
                        ["isConsistent"] = b.IsConsistent
                    })
                    .ToList();

                var (items, nextCursor, total, offset) = CursorPaginationHelper.Paginate(all, cursor, pageSize);
                var arr = new JsonArray();
                foreach (var item in items) arr.Add(item);

                var res = new JsonObject
                {
                    ["total"] = total,
                    ["offset"] = offset,
                    ["pageSize"] = pageSize,
                    ["nextCursor"] = nextCursor,
                    ["items"] = arr
                };
                return ResponseJsonReport.Success(res.ToJsonString());
            }
            catch (Exception ex)
            {
                throw new McpException($"ListPlcBlocksPaged failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
