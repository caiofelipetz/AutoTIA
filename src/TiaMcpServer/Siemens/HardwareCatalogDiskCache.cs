/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TiaMcpServer.ModelContextProtocol;

namespace TiaMcpServer.Siemens
{
    /// <summary>
    /// Disk cache for <c>HardwareCatalog.Find</c> results per TIA Portal version (7-day TTL, max 500 entries).
    /// Avoids the ~17s cold catalog load on repeated searches.
    /// </summary>
    internal static class HardwareCatalogDiskCache
    {
        internal static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);
        private const int MaxEntries = 500;
        private static readonly object Gate = new();

        private sealed class CacheEntry
        {
            public DateTime SavedUtc { get; set; }
            public List<HardwareCatalogCandidate> Rows { get; set; } = new();
        }

        private sealed class CacheFile
        {
            public Dictionary<string, CacheEntry> Entries { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        }

        private static string GetCachePath(int tiaMajorVersion)
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
                localAppData = Path.GetTempPath();
            var dir = Path.Combine(localAppData, "TiaMcpServer", "cache");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, $"hardware-catalog-V{tiaMajorVersion}.json");
        }

        private static string BuildKey(string keyword, int limit)
            => $"{(keyword ?? string.Empty).Trim().ToUpperInvariant()}|{Math.Max(1, limit)}";

        internal static List<HardwareCatalogCandidate>? TryGet(int tiaMajorVersion, string keyword, int limit)
        {
            if (tiaMajorVersion <= 0 || string.IsNullOrWhiteSpace(keyword)) return null;
            var key = BuildKey(keyword, limit);
            var now = DateTime.UtcNow;

            lock (Gate)
            {
                try
                {
                    var path = GetCachePath(tiaMajorVersion);
                    if (!File.Exists(path)) return null;
                    var file = JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(path));
                    if (file?.Entries != null && file.Entries.TryGetValue(key, out var entry)
                        && entry?.Rows != null && entry.Rows.Count > 0
                        && now - entry.SavedUtc <= MaxAge
                        && entry.SavedUtc <= now.AddMinutes(5))
                    {
                        return entry.Rows;
                    }
                }
                catch
                {
                    // Cache corruption must never break live catalog search.
                }
                return null;
            }
        }

        internal static void Put(int tiaMajorVersion, string keyword, int limit, List<HardwareCatalogCandidate> rows)
        {
            if (tiaMajorVersion <= 0 || string.IsNullOrWhiteSpace(keyword) || rows == null || rows.Count == 0) return;
            var key = BuildKey(keyword, limit);
            var now = DateTime.UtcNow;

            lock (Gate)
            {
                try
                {
                    var path = GetCachePath(tiaMajorVersion);
                    CacheFile? file = null;
                    if (File.Exists(path))
                    {
                        try { file = JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(path)); } catch { }
                    }
                    file ??= new CacheFile();
                    file.Entries ??= new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);

                    // Prune expired or excess entries
                    foreach (var expired in file.Entries.Where(kv => now - kv.Value.SavedUtc > MaxAge).Select(kv => kv.Key).ToList())
                        file.Entries.Remove(expired);

                    while (file.Entries.Count >= MaxEntries)
                    {
                        var oldest = file.Entries.OrderBy(kv => kv.Value.SavedUtc).FirstOrDefault().Key;
                        if (oldest == null) break;
                        file.Entries.Remove(oldest);
                    }

                    file.Entries[key] = new CacheEntry { SavedUtc = now, Rows = rows };
                    File.WriteAllText(path, JsonSerializer.Serialize(file));
                }
                catch
                {
                    // Ignore cache write errors.
                }
            }
        }
    }
}
