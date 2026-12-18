/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using ModelContextProtocol;
using ModelContextProtocol.Server;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        private sealed class BackgroundJobEntry
        {
            public string Id { get; set; } = "";
            public string ToolName { get; set; } = "";
            public DateTime CreatedUtc { get; set; }
            public DateTime? CompletedUtc { get; set; }
            public string Status { get; set; } = "Running";
            public string? ResultJson { get; set; }
            public string? Error { get; set; }
            public CancellationTokenSource Cts { get; } = new();
        }

        private static readonly ConcurrentDictionary<string, BackgroundJobEntry> BackgroundJobs = new(StringComparer.OrdinalIgnoreCase);

        private static readonly Lazy<Dictionary<string, MethodInfo>> ToolMethodMap = new(() =>
        {
            var map = new Dictionary<string, MethodInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in typeof(McpServer).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                var attr = m.GetCustomAttribute<McpServerToolAttribute>();
                if (attr != null && !string.IsNullOrWhiteSpace(attr.Name))
                    map[attr.Name] = m;
            }
            return map;
        });

        private static object? InvokeRegisteredTool(string toolName, JsonObject? args)
        {
            if (!ToolMethodMap.Value.TryGetValue(toolName, out var method))
                throw new ArgumentException($"Unknown tool '{toolName}'.");

            var parameters = method.GetParameters();
            var callArgs = new object?[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                if (args != null && args.TryGetPropertyValue(p.Name ?? string.Empty, out var node))
                {
                    callArgs[i] = node == null
                        ? null
                        : JsonSerializer.Deserialize(node.ToJsonString(), p.ParameterType);
                }
                else if (p.HasDefaultValue)
                {
                    callArgs[i] = p.DefaultValue;
                }
                else
                {
                    throw new ArgumentException($"Tool '{toolName}' is missing required parameter '{p.Name}'.");
                }
            }

            try
            {
                return Portal.RunOnSta(() => method.Invoke(null, callArgs));
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        [McpServerTool(Name = "TiaBatch"), Description(
            "[L2][Automation] Pre-validate and execute a JSON array of MCP tool calls sequentially in a single roundtrip. " +
            "Input callsJson: '[{\"tool\":\"CompileSoftware\",\"args\":{\"softwarePath\":\"PLC_1\"}},{\"tool\":\"SaveProject\",\"args\":{}}]'.")]
        public static ResponseJsonReport TiaBatch(
            [Description("JSON array of { tool: string, args?: object }")] string callsJson,
            [Description("Stop on first failed step (default true)")] bool stopOnError = true)
        {
            try
            {
                var array = JsonNode.Parse(callsJson) as JsonArray
                    ?? throw new ArgumentException("callsJson must be a JSON array.");

                var parsedCalls = new List<(string Tool, JsonObject? Args)>();
                foreach (var item in array)
                {
                    if (item is not JsonObject obj)
                        throw new ArgumentException("Each batch item must be a JSON object.");
                    var tool = obj["tool"]?.GetValue<string>()?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(tool))
                        throw new ArgumentException("Each batch item must specify 'tool'.");
                    if (string.Equals(tool, "TiaBatch", StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("Nested TiaBatch calls are not allowed.");
                    if (!ToolMethodMap.Value.ContainsKey(tool))
                        throw new ArgumentException($"Unknown tool '{tool}' in batch.");

                    var args = obj["args"] as JsonObject;
                    parsedCalls.Add((tool, args));
                }

                var results = new JsonArray();
                int succeeded = 0;
                int failed = 0;

                for (int i = 0; i < parsedCalls.Count; i++)
                {
                    var (tool, args) = parsedCalls[i];
                    var stepObj = new JsonObject
                    {
                        ["index"] = i,
                        ["tool"] = tool
                    };
                    try
                    {
                        var res = InvokeRegisteredTool(tool, args);
                        stepObj["ok"] = true;
                        stepObj["result"] = JsonSerializer.SerializeToNode(res);
                        succeeded++;
                    }
                    catch (Exception ex)
                    {
                        stepObj["ok"] = false;
                        stepObj["error"] = ex.Message;
                        failed++;
                        results.Add(stepObj);
                        if (stopOnError) break;
                        continue;
                    }
                    results.Add(stepObj);
                }

                var report = new JsonObject
                {
                    ["total"] = parsedCalls.Count,
                    ["executed"] = results.Count,
                    ["succeeded"] = succeeded,
                    ["failed"] = failed,
                    ["results"] = results
                };
                return ResponseJsonReport.Success(report.ToJsonString());
            }
            catch (Exception ex)
            {
                throw new McpException($"TiaBatch failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "TiaJob"), Description(
            "[L2][Automation] Run long-running MCP tools asynchronously or check/list/cancel background jobs. " +
            "action: 'start' | 'status' | 'list' | 'cancel'.")]
        public static ResponseJsonReport TiaJob(
            [Description("action: 'start' | 'status' | 'list' | 'cancel'")] string action = "list",
            [Description("Tool name to run when action='start'")] string toolName = "",
            [Description("JSON object of arguments when action='start'")] string argsJson = "{}",
            [Description("Job ID when action='status' or 'cancel'")] string jobId = "")
        {
            try
            {
                var act = (action ?? "list").Trim().ToLowerInvariant();
                if (act == "list")
                {
                    var arr = new JsonArray();
                    foreach (var j in BackgroundJobs.Values.OrderByDescending(x => x.CreatedUtc))
                    {
                        arr.Add(new JsonObject
                        {
                            ["jobId"] = j.Id,
                            ["tool"] = j.ToolName,
                            ["status"] = j.Status,
                            ["createdUtc"] = j.CreatedUtc,
                            ["completedUtc"] = j.CompletedUtc
                        });
                    }
                    return ResponseJsonReport.Success(new JsonObject { ["jobs"] = arr }.ToJsonString());
                }

                if (act == "status")
                {
                    if (!BackgroundJobs.TryGetValue(jobId, out var j))
                        throw new ArgumentException($"Job '{jobId}' not found.");
                    var obj = new JsonObject
                    {
                        ["jobId"] = j.Id,
                        ["tool"] = j.ToolName,
                        ["status"] = j.Status,
                        ["createdUtc"] = j.CreatedUtc,
                        ["completedUtc"] = j.CompletedUtc,
                        ["error"] = j.Error,
                        ["result"] = string.IsNullOrEmpty(j.ResultJson) ? null : JsonNode.Parse(j.ResultJson)
                    };
                    return ResponseJsonReport.Success(obj.ToJsonString());
                }

                if (act == "cancel")
                {
                    if (!BackgroundJobs.TryGetValue(jobId, out var j))
                        throw new ArgumentException($"Job '{jobId}' not found.");
                    j.Cts.Cancel();
                    if (j.Status == "Running") j.Status = "Cancelled";
                    return ResponseJsonReport.Success(new JsonObject { ["jobId"] = j.Id, ["status"] = j.Status }.ToJsonString());
                }

                if (act == "start")
                {
                    if (string.IsNullOrWhiteSpace(toolName) || string.Equals(toolName, "TiaJob", StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("Valid toolName is required for action='start'.");
                    if (!ToolMethodMap.Value.ContainsKey(toolName))
                        throw new ArgumentException($"Unknown tool '{toolName}'.");

                    var argsObj = string.IsNullOrWhiteSpace(argsJson)
                        ? new JsonObject()
                        : JsonNode.Parse(argsJson) as JsonObject ?? throw new ArgumentException("argsJson must be a JSON object.");

                    var id = Guid.NewGuid().ToString("N").Substring(0, 12);
                    var entry = new BackgroundJobEntry
                    {
                        Id = id,
                        ToolName = toolName,
                        CreatedUtc = DateTime.UtcNow
                    };
                    BackgroundJobs[id] = entry;

                    _ = Task.Run(() =>
                    {
                        try
                        {
                            entry.Cts.Token.ThrowIfCancellationRequested();
                            var res = InvokeRegisteredTool(toolName, argsObj);
                            entry.ResultJson = JsonSerializer.Serialize(res);
                            entry.Status = entry.Cts.IsCancellationRequested ? "Cancelled" : "Succeeded";
                        }
                        catch (OperationCanceledException)
                        {
                            entry.Status = "Cancelled";
                        }
                        catch (Exception ex)
                        {
                            entry.Error = ex.Message;
                            entry.Status = "Failed";
                        }
                        finally
                        {
                            entry.CompletedUtc = DateTime.UtcNow;
                        }
                    });

                    return ResponseJsonReport.Success(new JsonObject
                    {
                        ["jobId"] = entry.Id,
                        ["tool"] = entry.ToolName,
                        ["status"] = entry.Status
                    }.ToJsonString());
                }

                throw new ArgumentException($"Unknown action '{action}'. Expected start | status | list | cancel.");
            }
            catch (Exception ex)
            {
                throw new McpException($"TiaJob failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
