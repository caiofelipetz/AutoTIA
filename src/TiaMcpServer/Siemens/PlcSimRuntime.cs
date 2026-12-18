/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */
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

using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TiaMcpServer.Siemens
{
    /// <summary>
    /// Reflection-based wrapper for S7-PLCSIM Runtime API
    /// (Siemens.Simatic.Simulation.Runtime.Api.x64.dll) across V19/V20/V21 and PLCSIM Advanced.
    /// Zero compile-time dependency on PLCSIM DLLs.
    /// </summary>
    public static class PlcSimRuntime
    {
        private static Assembly? _runtimeAsm;
        private static string? _runtimePath;

        private static string? FindPlcSimRuntimeDll()
        {
            string[] regKeys =
            {
                @"SOFTWARE\Siemens\Automation\_InstalledSW\PLCSIM_V21\Global",
                @"SOFTWARE\Siemens\Automation\_InstalledSW\PLCSIM_V20\Global",
                @"SOFTWARE\Siemens\Automation\_InstalledSW\PLCSIM_V19\Global",
                @"SOFTWARE\Siemens\Automation\_InstalledSW\PLCSIMADV\Global"
            };

            foreach (var subKey in regKeys)
            {
                try
                {
                    using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(subKey);
                    var installPath = key?.GetValue("Path") as string;
                    if (string.IsNullOrWhiteSpace(installPath)) continue;

                    string[] relPaths =
                    {
                        Path.Combine("resources", "bin", "wwwroot", "assets", "lib", "runtime", "Siemens.Simatic.Simulation.Runtime.Api.x64.dll"),
                        Path.Combine("API", "x64", "Siemens.Simatic.Simulation.Runtime.Api.x64.dll"),
                        "Siemens.Simatic.Simulation.Runtime.Api.x64.dll"
                    };
                    foreach (var rel in relPaths)
                    {
                        var full = Path.Combine(installPath, rel);
                        if (File.Exists(full)) return full;
                    }
                }
                catch { }
            }
            return null;
        }

        private static Assembly EnsureLoaded()
        {
            if (_runtimeAsm != null) return _runtimeAsm;
            var dll = FindPlcSimRuntimeDll()
                ?? throw new FileNotFoundException("S7-PLCSIM Runtime API DLL (Siemens.Simatic.Simulation.Runtime.Api.x64.dll) was not found in the Windows Registry.");
            _runtimePath = dll;
            _runtimeAsm = Assembly.LoadFrom(dll);
            return _runtimeAsm;
        }

        private static Type GetManagerType()
        {
            var asm = EnsureLoaded();
            return asm.GetType("Siemens.Simatic.Simulation.Runtime.SimulationRuntimeManager")
                ?? throw new InvalidOperationException("SimulationRuntimeManager type not found in PLCSIM Runtime DLL.");
        }

        private static object CreateInterface(string instanceName)
        {
            var mgr = GetManagerType();
            var m = mgr.GetMethod("CreateInterface", new[] { typeof(string) })
                ?? throw new InvalidOperationException("SimulationRuntimeManager.CreateInterface(string) not found.");
            return m.Invoke(null, new object[] { instanceName })
                ?? throw new InvalidOperationException($"PLCSIM instance '{instanceName}' could not be attached.");
        }

        private static object? InvokeSimple(object target, string methodName, params object[] args)
        {
            var methods = target.GetType().GetMethods().Where(m => m.Name == methodName && m.GetParameters().Length == args.Length).ToList();
            var m = methods.FirstOrDefault()
                ?? throw new InvalidOperationException($"Method '{methodName}' with {args.Length} parameter(s) not found on {target.GetType().Name}.");
            try
            {
                return m.Invoke(target, args);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        public static string Info()
        {
            var asm = EnsureLoaded();
            var mgr = GetManagerType();
            var isInit = mgr.GetProperty("IsInitialized")?.GetValue(null);
            var version = asm.GetName().Version?.ToString();
            return JsonSerializer.Serialize(new
            {
                apiPath = _runtimePath,
                apiVersion = version,
                isInitialized = isInit
            });
        }

        public static string ListInstances()
        {
            var mgr = GetManagerType();
            var prop = mgr.GetProperty("RegisteredInstanceInfo");
            var arr = prop?.GetValue(null) as Array;
            var items = new List<object>();
            if (arr != null)
            {
                foreach (var info in arr)
                {
                    var it = info.GetType();
                    var name = it.GetField("Name")?.GetValue(info)?.ToString() ?? it.GetProperty("Name")?.GetValue(info)?.ToString();
                    var id = it.GetField("ID")?.GetValue(info)?.ToString() ?? it.GetProperty("ID")?.GetValue(info)?.ToString();
                    string? state = null;
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        try
                        {
                            var inst = CreateInterface(name!);
                            state = inst.GetType().GetProperty("OperatingState")?.GetValue(inst)?.ToString();
                        }
                        catch { }
                    }
                    items.Add(new { name, id, operatingState = state });
                }
            }
            return JsonSerializer.Serialize(new { count = items.Count, instances = items });
        }

        public static string CreateInstance(string instanceName, string cpuType = "CPU1500")
        {
            var mgr = GetManagerType();
            var asm = EnsureLoaded();
            var cpuEnum = asm.GetType("Siemens.Simatic.Simulation.Runtime.ECPUType");
            object? cpuVal = null;
            if (cpuEnum != null)
            {
                try { cpuVal = Enum.Parse(cpuEnum, cpuType, true); }
                catch { cpuVal = Enum.GetValues(cpuEnum).GetValue(0); }
            }

            var registerMethod = mgr.GetMethods().FirstOrDefault(m => m.Name == "RegisterInstance" && m.GetParameters().Length >= 1)
                ?? throw new InvalidOperationException("SimulationRuntimeManager.RegisterInstance not found.");
            var ps = registerMethod.GetParameters();
            object? inst = ps.Length switch
            {
                1 => registerMethod.Invoke(null, new object?[] { instanceName }),
                2 => registerMethod.Invoke(null, new object?[] { cpuVal, instanceName }),
                _ => throw new InvalidOperationException("Unsupported RegisterInstance signature.")
            };
            return JsonSerializer.Serialize(new { instanceName, cpuType, action = "Create", status = inst != null ? "ok" : "created" });
        }

        public static string DeleteInstance(string instanceName)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "UnregisterInstance");
            return JsonSerializer.Serialize(new { instanceName, action = "Delete", status = "ok" });
        }

        public static string PowerOn(string instanceName, int timeoutMs = 30000)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "PowerOn", (uint)timeoutMs);
            return JsonSerializer.Serialize(new { instanceName, action = "PowerOn", status = "ok" });
        }

        public static string PowerOff(string instanceName, int timeoutMs = 30000)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "PowerOff", (uint)timeoutMs);
            return JsonSerializer.Serialize(new { instanceName, action = "PowerOff", status = "ok" });
        }

        public static string Run(string instanceName, int timeoutMs = 30000)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "Run", (uint)timeoutMs);
            return JsonSerializer.Serialize(new { instanceName, action = "Run", status = "ok" });
        }

        public static string Stop(string instanceName, int timeoutMs = 30000)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "Stop", (uint)timeoutMs);
            return JsonSerializer.Serialize(new { instanceName, action = "Stop", status = "ok" });
        }

        public static string MemoryReset(string instanceName, int timeoutMs = 30000)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "MemoryReset", (uint)timeoutMs);
            return JsonSerializer.Serialize(new { instanceName, action = "MemoryReset", status = "ok" });
        }

        public static string SetIp(string instanceName, string ipAddress, string subnetMask = "255.255.255.0", string gateway = "0.0.0.0")
        {
            var inst = CreateInterface(instanceName);
            var asm = EnsureLoaded();
            var sipType = asm.GetType("Siemens.Simatic.Simulation.Runtime.SIPSuite4")
                ?? throw new InvalidOperationException("SIPSuite4 type not found in PLCSIM Runtime DLL.");
            var sip = Activator.CreateInstance(sipType, ipAddress, subnetMask, gateway)
                ?? throw new InvalidOperationException("Failed to construct SIPSuite4.");
            InvokeSimple(inst, "SetIPSuite", (uint)0, sip, true);
            return JsonSerializer.Serialize(new { instanceName, ipAddress, subnetMask, gateway, action = "SetIp", status = "ok" });
        }

        public static string Archive(string instanceName, string archivePath)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "ArchiveStorage", archivePath);
            return JsonSerializer.Serialize(new { instanceName, archivePath, action = "Archive", status = "ok" });
        }

        public static string Retrieve(string instanceName, string archivePath)
        {
            var inst = CreateInterface(instanceName);
            InvokeSimple(inst, "RetrieveStorage", archivePath);
            return JsonSerializer.Serialize(new { instanceName, archivePath, action = "Retrieve", status = "ok" });
        }

        public static string ListTags(string instanceName, string pattern = "*", int limit = 200)
        {
            var inst = CreateInterface(instanceName);
            var updateM = inst.GetType().GetMethods().FirstOrDefault(m => m.Name == "UpdateTagList");
            if (updateM != null)
            {
                var ps = updateM.GetParameters();
                if (ps.Length == 0) updateM.Invoke(inst, null);
                else if (ps.Length == 1) updateM.Invoke(inst, new object?[] { Enum.ToObject(ps[0].ParameterType, 0) });
                else if (ps.Length == 2) updateM.Invoke(inst, new object?[] { Enum.ToObject(ps[0].ParameterType, 0), false });
            }

            var tagInfos = inst.GetType().GetProperty("TagInfos")?.GetValue(inst) as Array;
            var regex = string.IsNullOrWhiteSpace(pattern) || pattern == "*"
                ? null
                : new Regex("^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase);

            var tags = new List<object>();
            if (tagInfos != null)
            {
                foreach (var ti in tagInfos)
                {
                    var t = ti.GetType();
                    var name = t.GetField("Name")?.GetValue(ti)?.ToString() ?? t.GetProperty("Name")?.GetValue(ti)?.ToString() ?? "";
                    if (regex != null && !regex.IsMatch(name)) continue;
                    var dataType = t.GetField("DataType")?.GetValue(ti)?.ToString() ?? t.GetProperty("DataType")?.GetValue(ti)?.ToString();
                    tags.Add(new { name, dataType });
                    if (tags.Count >= Math.Max(1, limit)) break;
                }
            }
            return JsonSerializer.Serialize(new { instanceName, count = tags.Count, tags });
        }

        public static string NormalizeTagName(string tagName)
        {
            var trimmed = (tagName ?? string.Empty).Trim();
            if (trimmed.StartsWith("\"", StringComparison.Ordinal) && trimmed.EndsWith("\"", StringComparison.Ordinal) && trimmed.Length >= 2)
                return trimmed.Substring(1, trimmed.Length - 2);
            return trimmed;
        }

        public static string ReadTag(string instanceName, string tagName)
        {
            var inst = CreateInterface(instanceName);
            var norm = NormalizeTagName(tagName);
            var val = InvokeSimple(inst, "Read", norm);
            return JsonSerializer.Serialize(new { instanceName, tagName = norm, value = val?.ToString() });
        }

        public static string ReadTagsBatch(string instanceName, IEnumerable<string> tagNames)
        {
            var inst = CreateInterface(instanceName);
            var items = new List<object>();
            foreach (var raw in tagNames)
            {
                var norm = NormalizeTagName(raw);
                try
                {
                    var val = InvokeSimple(inst, "Read", norm);
                    items.Add(new { tagName = norm, ok = true, value = val?.ToString() });
                }
                catch (Exception ex)
                {
                    items.Add(new { tagName = norm, ok = false, error = ex.Message });
                }
            }
            return JsonSerializer.Serialize(new { instanceName, count = items.Count, items });
        }

        public static string WriteTag(string instanceName, string tagName, string value)
        {
            var inst = CreateInterface(instanceName);
            var norm = NormalizeTagName(tagName);
            var cur = InvokeSimple(inst, "Read", norm);
            object typed = CoercePlcSimValue(value, cur?.GetType());

            var writeM = inst.GetType().GetMethods()
                .FirstOrDefault(x => x.Name == "Write" && x.GetParameters().Length == 2 && x.GetParameters()[0].ParameterType == typeof(string))
                ?? throw new InvalidOperationException("IInstance.Write(string, object) not found.");
            writeM.Invoke(inst, new[] { norm, typed });
            return JsonSerializer.Serialize(new { instanceName, tagName = norm, written = typed?.ToString() });
        }

        public static string WriteTagsBatch(string instanceName, JsonObject valuesByTag)
        {
            var inst = CreateInterface(instanceName);
            var writeM = inst.GetType().GetMethods()
                .FirstOrDefault(x => x.Name == "Write" && x.GetParameters().Length == 2 && x.GetParameters()[0].ParameterType == typeof(string))
                ?? throw new InvalidOperationException("IInstance.Write(string, object) not found.");

            var results = new List<object>();
            foreach (var kv in valuesByTag)
            {
                var norm = NormalizeTagName(kv.Key);
                try
                {
                    var cur = InvokeSimple(inst, "Read", norm);
                    object typed = CoercePlcSimValue(kv.Value?.ToString() ?? "", cur?.GetType());
                    writeM.Invoke(inst, new[] { norm, typed });
                    results.Add(new { tagName = norm, ok = true, written = typed?.ToString() });
                }
                catch (Exception ex)
                {
                    results.Add(new { tagName = norm, ok = false, error = ex.Message });
                }
            }
            return JsonSerializer.Serialize(new { instanceName, count = results.Count, results });
        }

        private static object CoercePlcSimValue(string raw, Type? targetType)
        {
            if (targetType == null) return raw;
            if (targetType == typeof(bool))
            {
                if (raw == "1") return true;
                if (raw == "0") return false;
                return bool.Parse(raw);
            }
            if (targetType == typeof(char)) return raw.Length > 0 ? raw[0] : '\0';
            if (targetType == typeof(float)) return float.Parse(raw, CultureInfo.InvariantCulture);
            if (targetType == typeof(double)) return double.Parse(raw, CultureInfo.InvariantCulture);
            return Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
        }
    }
}
