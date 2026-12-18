/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using ModelContextProtocol;
using ModelContextProtocol.Server;
using System;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using TiaMcp.Bridge;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        private static readonly Lazy<OfflineReaderWarmPool> OfflineWarmPool = new(() =>
        {
            var pool = new OfflineReaderWarmPool();
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                try { pool.Dispose(); } catch { }
            };
            return pool;
        });

        private static string? FindOfflineReaderExe()
        {
            string baseDir = AppContext.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDir, "TiaMcp.OfflineReader.exe"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "OfflineReader", "bin", "Release", "net10.0", "win-x64", "publish", "TiaMcp.OfflineReader.exe")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "OfflineReader", "bin", "Release", "net10.0", "win-x64", "publish", "TiaMcp.OfflineReader.exe")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "OfflineReader", "bin", "Release", "net10.0", "win-x64", "TiaMcp.OfflineReader.exe")),
            };
            foreach (var c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        [McpServerTool(Name = "ProbeOfflineProject"), Description(
            "[L1][Offline] Inspect a TIA Portal project (.apXX/.alXX/.zapXX) without opening TIA Portal, using TiaMcp.OfflineReader (OpenPEData) with a persistent warm worker pool. " +
            "Operations: 'probe', 'readState', 'structure', 'content', 'xref', 'programInfo', 'communication', 'sources', 'search', 'kinds', 'list', 'get', 'compare', 'verify'.")]
        public static ResponseJsonReport ProbeOfflineProject(
            [Description("Path to .apXX / .alXX / .zapXX archive")] string projectPath,
            [Description("Operation: probe | readState | structure | content | xref | programInfo | communication | sources | search | kinds | list | get | compare | verify")] string operation = "structure",
            [Description("Optional filter/query string (for search/list/kinds)")] string filter = "",
            [Description("Optional JSON object of extra arguments (e.g. '{\"otherPath\":\"...\",\"scope\":\"...\",\"id\":\"...\",\"name\":\"...\"}')")] string argumentsJson = "")
        {
            try
            {
                var exe = FindOfflineReaderExe()
                    ?? throw new FileNotFoundException("TiaMcp.OfflineReader.exe not found next to TiaMcpServer.exe or in OfflineReader build output.");

                var argsObj = new JsonObject
                {
                    ["allowUnknownVersion"] = true
                };
                if (!string.IsNullOrWhiteSpace(filter))
                    argsObj["query"] = filter;

                if (!string.IsNullOrWhiteSpace(argumentsJson))
                {
                    var parsed = JsonNode.Parse(argumentsJson) as JsonObject
                        ?? throw new ArgumentException("argumentsJson must be a JSON object.");
                    foreach (var kv in parsed)
                    {
                        argsObj[kv.Key] = kv.Value?.DeepClone();
                    }
                }

                var payload = new JsonObject
                {
                    ["operation"] = operation,
                    ["path"] = projectPath,
                    ["arguments"] = argsObj
                }.ToJsonString();

                var runOptions = new OfflineReaderRunOptions
                {
                    ExecutablePath = exe,
                    TimeoutMs = 60000
                };

                string key = string.IsNullOrWhiteSpace(projectPath)
                    ? "__default__"
                    : Path.GetFullPath(projectPath);

                var result = OfflineWarmPool.Value
                    .RunAsync(key, runOptions, payload, CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();

                string stdout = result.StandardOutput != null && result.StandardOutput.Length > 0
                    ? Encoding.UTF8.GetString(result.StandardOutput)
                    : string.Empty;

                if (result.Outcome != OfflineReaderOutcome.Exited)
                    throw new InvalidOperationException($"OfflineReader {result.Outcome}: {result.StandardError}");

                if ((result.ExitCode ?? 0) != 0 && string.IsNullOrWhiteSpace(stdout))
                    throw new InvalidOperationException($"OfflineReader exited with code {result.ExitCode}: {result.StandardError}");

                return ResponseJsonReport.Success(string.IsNullOrWhiteSpace(stdout) ? "{}" : stdout);
            }
            catch (Exception ex)
            {
                throw new McpException($"ProbeOfflineProject failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
