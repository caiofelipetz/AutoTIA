/*
 * MIT License
 *
 * Copyright (c) 2026 TiaMcpServer contributors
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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        // --- O20: PLCSIM Advanced SDK Extras ---

        private static Type ResolvePlcSimRuntimeManager()
        {
            var mgr = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => { try { return a.GetType("Siemens.Simatic.Simulation.Runtime.SimulationRuntimeManager", false); } catch { return null; } })
                .FirstOrDefault(t => t != null);
            if (mgr != null) return mgr;

            try
            {
                var asm = Assembly.Load("Siemens.Simatic.Simulation.Runtime.Api.x64");
                mgr = asm.GetType("Siemens.Simatic.Simulation.Runtime.SimulationRuntimeManager", false);
                if (mgr != null) return mgr;
            }
            catch { }

            throw new PortalException(PortalErrorCode.NotSupportedOnVersion,
                "PLCSIM Advanced runtime API (Siemens.Simatic.Simulation.Runtime.Api.x64) is not loaded/installed.");
        }

        public string PlcSimGetNetworkMode()
        {
            var mgr = ResolvePlcSimRuntimeManager();
            var prop = mgr.GetProperty("NetworkMode", BindingFlags.Public | BindingFlags.Static);
            var mode = prop?.GetValue(null);
            return JsonSerializer.Serialize(new
            {
                supported = prop != null,
                networkMode = mode?.ToString(),
            });
        }

        public string PlcSimSetNetworkMode(string networkMode)
        {
            var mgr = ResolvePlcSimRuntimeManager();
            var prop = mgr.GetProperty("NetworkMode", BindingFlags.Public | BindingFlags.Static)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SimulationRuntimeManager.NetworkMode is only available in PLCSIM Advanced 6+.");
            if (!prop.CanWrite)
                throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SimulationRuntimeManager.NetworkMode is read-only.");

            var before = prop.GetValue(null)?.ToString();
            var parsed = Enum.Parse(prop.PropertyType, networkMode.Trim(), ignoreCase: true);
            prop.SetValue(null, parsed);
            var after = prop.GetValue(null)?.ToString();

            return JsonSerializer.Serialize(new { previousNetworkMode = before, networkMode = after });
        }

        public string PlcSimCreateVirtualInterface(string interfaceName)
        {
            if (string.IsNullOrWhiteSpace(interfaceName))
                throw new ArgumentException("interfaceName is required.");
            var mgr = ResolvePlcSimRuntimeManager();
            var m = mgr.GetMethod("CreateInterface", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SimulationRuntimeManager.CreateInterface(string) not found.");
            m.Invoke(null, new object[] { interfaceName.Trim() });
            return JsonSerializer.Serialize(new { interfaceName = interfaceName.Trim(), created = true });
        }

        private static object ResolvePlcSimInstance(string instanceName)
        {
            var mgr = ResolvePlcSimRuntimeManager();
            var m = mgr.GetMethod("CreateInterface", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SimulationRuntimeManager.CreateInterface(string) not found.");
            return m.Invoke(null, new object[] { instanceName })
                ?? throw new PortalException(PortalErrorCode.NotFound, $"PLCSIM instance '{instanceName}' not found.");
        }

        public string PlcSimGetInstanceDiagnostics(string instanceName)
        {
            var inst = ResolvePlcSimInstance(instanceName);
            var opState = TryGetPropertyValue(inst, "OperatingState")?.ToString();
            var leds = TryGetPropertyValue(inst, "ControllerLEDs");
            var ledDict = new Dictionary<string, string?>();
            if (leds != null)
            {
                foreach (var p in leds.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (p.GetIndexParameters().Length == 0)
                        ledDict[p.Name] = p.GetValue(leds)?.ToString();
                }
            }
            return JsonSerializer.Serialize(new
            {
                instanceName,
                operatingState = opState,
                controllerLeds = ledDict,
                cpuType = TryGetPropertyValue(inst, "CPUType")?.ToString(),
                communicationInterface = TryGetPropertyValue(inst, "CommunicationInterface")?.ToString(),
            });
        }

        public string PlcSimGetInstanceConfig(string instanceName)
        {
            var inst = ResolvePlcSimInstance(instanceName);
            return JsonSerializer.Serialize(new
            {
                instanceName,
                scaleFactor = TryGetPropertyValue(inst, "ScaleFactor"),
                isStrictMotionTiming = TryGetPropertyValue(inst, "IsStrictMotionTiming"),
                communicationInterface = TryGetPropertyValue(inst, "CommunicationInterface")?.ToString(),
                cpuType = TryGetPropertyValue(inst, "CPUType")?.ToString(),
                operatingState = TryGetPropertyValue(inst, "OperatingState")?.ToString(),
            });
        }

        public string PlcSimSetInstanceConfig(string instanceName, double? scaleFactor = null, bool? strictMotionTiming = null, string? communicationInterface = null)
        {
            var inst = ResolvePlcSimInstance(instanceName);
            if (scaleFactor.HasValue)
            {
                var p = inst.GetType().GetProperty("ScaleFactor");
                if (p != null && p.CanWrite)
                    p.SetValue(inst, Convert.ChangeType(scaleFactor.Value, p.PropertyType));
            }
            if (strictMotionTiming.HasValue)
            {
                var p = inst.GetType().GetProperty("IsStrictMotionTiming");
                if (p != null && p.CanWrite)
                    p.SetValue(inst, strictMotionTiming.Value);
            }
            if (!string.IsNullOrWhiteSpace(communicationInterface))
            {
                var p = inst.GetType().GetProperty("CommunicationInterface");
                if (p != null && p.CanWrite)
                    p.SetValue(inst, Enum.Parse(p.PropertyType, communicationInterface.Trim(), ignoreCase: true));
            }
            return PlcSimGetInstanceConfig(instanceName);
        }

        private static string GetPlcSimPersistenceRoot()
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var candidate = System.IO.Path.Combine(localAppData, "Siemens", "Automation", "PLCSIM", "Runtime", "Persistence");
            if (System.IO.Directory.Exists(candidate)) return candidate;
            var progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return System.IO.Path.Combine(progData, "Siemens", "Automation", "PLCSIM", "Runtime", "Persistence");
        }

        public string PlcSimListPersistence()
        {
            var root = GetPlcSimPersistenceRoot();
            var dirs = new List<object>();
            if (System.IO.Directory.Exists(root))
            {
                foreach (var d in System.IO.Directory.GetDirectories(root))
                {
                    var di = new System.IO.DirectoryInfo(d);
                    long size = 0;
                    try { size = di.EnumerateFiles("*", System.IO.SearchOption.AllDirectories).Sum(f => f.Length); } catch { }
                    dirs.Add(new { name = di.Name, fullPath = di.FullName, sizeBytes = size, lastWriteUtc = di.LastWriteTimeUtc });
                }
            }
            return JsonSerializer.Serialize(new { persistenceRoot = root, count = dirs.Count, folders = dirs });
        }

        public string PlcSimDeletePersistence(string instanceName, bool dryRun = true)
        {
            if (string.IsNullOrWhiteSpace(instanceName))
                throw new ArgumentException("instanceName is required.");
            var root = GetPlcSimPersistenceRoot();
            var target = System.IO.Path.Combine(root, instanceName.Trim());
            bool exists = System.IO.Directory.Exists(target);
            if (dryRun || !exists)
            {
                return JsonSerializer.Serialize(new
                {
                    dryRun,
                    instanceName,
                    path = target,
                    exists,
                    deleted = false,
                });
            }
            System.IO.Directory.Delete(target, recursive: true);
            return JsonSerializer.Serialize(new { dryRun = false, instanceName, path = target, deleted = true });
        }

        // --- O23: TIA Portal Test Suite Advanced (Optional DLL via reflection) ---

        private object ResolveTestSuiteService()
        {
            if (CurrentProject == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

            return TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.TestSuite.TestSuiteService, Siemens.Engineering.TestSuite")
                ?? TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.TestSuite.TestSuiteService, Siemens.Engineering")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion,
                    "TestSuiteService is unavailable (requires TIA Portal Test Suite Advanced installed/licensed, and is removed in V21.1).");
        }

        private static object SummarizeTestResults(object? res)
        {
            var msgs = new List<object>();
            if (TryGetPropertyValue(res, "Messages") is IEnumerable en)
            {
                foreach (var m in en)
                {
                    if (m == null) continue;
                    msgs.Add(new
                    {
                        path = TryGetPropertyValue(m, "Path")?.ToString(),
                        state = TryGetPropertyValue(m, "State")?.ToString(),
                        description = TryGetPropertyValue(m, "Description")?.ToString(),
                        errorCount = TryGetPropertyValue(m, "ErrorCount"),
                        warningCount = TryGetPropertyValue(m, "WarningCount"),
                    });
                }
            }
            return new
            {
                state = TryGetPropertyValue(res, "State")?.ToString(),
                errorCount = TryGetPropertyValue(res, "ErrorCount"),
                warningCount = TryGetPropertyValue(res, "WarningCount"),
                messages = msgs,
            };
        }

        public string RunStyleGuideCheck(string? ruleSetName = null)
        {
            return RunOnSta(() =>
            {
                var ts = ResolveTestSuiteService();
                var sgGroup = TryGetPropertyValue(ts, "StyleGuideGroup")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TestSuiteService.StyleGuideGroup not found.");
                var executor = TryGetServiceByTypeName(sgGroup, "Siemens.Engineering.TestSuite.StyleGuide.RuleSetExecutor, Siemens.Engineering.TestSuite")
                    ?? TryGetServiceByTypeName(sgGroup, "Siemens.Engineering.TestSuite.StyleGuide.RuleSetExecutor, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "RuleSetExecutor service not found.");

                object target = sgGroup;
                if (!string.IsNullOrWhiteSpace(ruleSetName))
                {
                    var ruleSets = TryGetPropertyValue(sgGroup, "RuleSets");
                    target = ruleSets?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(ruleSets, new object[] { ruleSetName })
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"StyleGuide RuleSet '{ruleSetName}' not found.");
                }

                var runM = executor.GetType().GetMethod("Run", new[] { target.GetType() })
                    ?? executor.GetType().GetMethods().FirstOrDefault(m => m.Name == "Run" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsInstanceOfType(target))
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "RuleSetExecutor.Run method not found.");

                var res = runM.Invoke(executor, new[] { target });
                return JsonSerializer.Serialize(new { ruleSetName, result = SummarizeTestResults(res) });
            });
        }

        public string RunApplicationTest(string? testCaseName = null)
        {
            return RunOnSta(() =>
            {
                var ts = ResolveTestSuiteService();
                var appGroup = TryGetPropertyValue(ts, "ApplicationTestGroup")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TestSuiteService.ApplicationTestGroup not found.");
                var testCases = TryGetPropertyValue(appGroup, "TestCases");
                int count = 0;
                if (testCases is IEnumerable en)
                {
                    foreach (var _ in en) count++;
                }
                if (count == 0)
                {
                    return JsonSerializer.Serialize(new
                    {
                        skipped = true,
                        reason = "ApplicationTestGroup.TestCases is empty (avoids TIA NullReferenceException on empty Run).",
                    });
                }

                var executor = TryGetServiceByTypeName(appGroup, "Siemens.Engineering.TestSuite.ApplicationTest.TestCaseExecutor, Siemens.Engineering.TestSuite")
                    ?? TryGetServiceByTypeName(appGroup, "Siemens.Engineering.TestSuite.ApplicationTest.TestCaseExecutor, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TestCaseExecutor service not found.");

                object target = appGroup;
                if (!string.IsNullOrWhiteSpace(testCaseName))
                {
                    target = testCases?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(testCases, new object[] { testCaseName })
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"ApplicationTest TestCase '{testCaseName}' not found.");
                }

                var runM = executor.GetType().GetMethod("Run", new[] { target.GetType() })
                    ?? executor.GetType().GetMethods().FirstOrDefault(m => m.Name == "Run" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsInstanceOfType(target))
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TestCaseExecutor.Run method not found.");

                var res = runM.Invoke(executor, new[] { target });
                return JsonSerializer.Serialize(new { testCaseName, result = SummarizeTestResults(res) });
            });
        }
    }
}
