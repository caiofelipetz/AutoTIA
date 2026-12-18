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

using Siemens.Engineering.Compiler;
using Siemens.Engineering.SW;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        private static object? FindTechnologyObjectRecursive(PlcSoftware plc, string name)
        {
            var rootGroup = TryGetPropertyValue(plc, "TechnologicalObjectGroup", "TechnologyObjectGroup");
            if (rootGroup == null) return null;

            object? SearchGroup(object group)
            {
                var col = TryGetPropertyValue(group, "TechnologicalObjects", "TechnologyObjects", "Instances", "Objects");
                if (col is IEnumerable en)
                {
                    foreach (var to in en)
                    {
                        if (to != null && string.Equals(TryGetPropertyValue(to, "Name")?.ToString(), name, StringComparison.OrdinalIgnoreCase))
                            return to;
                    }
                }
                if (TryGetPropertyValue(group, "Groups") is IEnumerable subGroups)
                {
                    foreach (var sub in subGroups)
                    {
                        if (sub == null) continue;
                        var found = SearchGroup(sub);
                        if (found != null) return found;
                    }
                }
                return null;
            }

            return SearchGroup(rootGroup);
        }

        public string CreateTechnologyObject(string softwarePath, string name, string typeIdentifier, string version)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(CreateTechnologyObject), softwarePath);
                var col = ResolveTechnologyObjectCollection(plc)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TechnologicalObjects collection unavailable.");

                var ver = Version.Parse(version.Trim().TrimStart('V', 'v'));
                var create = col.GetType().GetMethod("Create", new[] { typeof(string), typeof(string), typeof(Version) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TechnologicalObjects.Create(string, string, Version) not available.");

                var created = create.Invoke(col, new object[] { name, typeIdentifier, ver })
                    ?? throw new PortalException(PortalErrorCode.OpennessError, $"Failed to create Technology Object '{name}'.");

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    name = TryGetPropertyValue(created, "Name")?.ToString() ?? name,
                    number = TryGetPropertyValue(created, "Number"),
                    typeIdentifier = TryGetPropertyValue(created, "OfSystemLibElement")?.ToString() ?? typeIdentifier,
                    version = TryGetPropertyValue(created, "OfSystemLibVersion")?.ToString() ?? ver.ToString(),
                });
            });
        }

        public string DeleteTechnologyObject(string softwarePath, string name, bool dryRun = true)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(DeleteTechnologyObject), softwarePath);
                var to = FindTechnologyObjectRecursive(plc, name)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Technology Object '{name}' not found in '{softwarePath}'.");

                if (dryRun)
                {
                    return JsonSerializer.Serialize(new
                    {
                        dryRun = true,
                        softwarePath,
                        name,
                        typeIdentifier = TryGetPropertyValue(to, "OfSystemLibElement")?.ToString(),
                        note = "Pass dryRun=false to delete.",
                    });
                }

                var del = to.GetType().GetMethod("Delete", Type.EmptyTypes)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TechnologicalInstanceDB.Delete() not found.");
                del.Invoke(to, null);

                return JsonSerializer.Serialize(new { dryRun = false, softwarePath, name, deleted = true });
            });
        }

        public string GetTechnologyObjectParameters(string softwarePath, string name, string[]? parameterNames = null, int maxItems = 100)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(GetTechnologyObjectParameters), softwarePath);
                var to = FindTechnologyObjectRecursive(plc, name)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Technology Object '{name}' not found in '{softwarePath}'.");

                var paramsComp = TryGetPropertyValue(to, "Parameters")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Technology Object Parameters collection unavailable.");

                var results = new List<object>();
                if (parameterNames != null && parameterNames.Length > 0)
                {
                    var findM = paramsComp.GetType().GetMethod("Find", new[] { typeof(string) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Parameters.Find(string) not available.");
                    foreach (var pName in parameterNames.Where(s => !string.IsNullOrWhiteSpace(s)))
                    {
                        var p = findM.Invoke(paramsComp, new object[] { pName.Trim() });
                        results.Add(new
                        {
                            name = pName.Trim(),
                            found = p != null,
                            value = p != null ? TryGetPropertyValue(p, "Value")?.ToString() : null,
                        });
                    }
                }
                else if (paramsComp is IEnumerable en)
                {
                    int cap = Math.Max(1, Math.Min(maxItems, 500));
                    foreach (var p in en)
                    {
                        if (results.Count >= cap) break;
                        if (p == null) continue;
                        results.Add(new
                        {
                            name = TryGetPropertyValue(p, "Name")?.ToString(),
                            value = TryGetPropertyValue(p, "Value")?.ToString(),
                        });
                    }
                }

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    technologyObject = name,
                    count = results.Count,
                    parameters = results,
                });
            });
        }

        public string SetTechnologyObjectParameter(string softwarePath, string name, string parameterName, string valueText)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(SetTechnologyObjectParameter), softwarePath);
                var to = FindTechnologyObjectRecursive(plc, name)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Technology Object '{name}' not found in '{softwarePath}'.");

                var paramsComp = TryGetPropertyValue(to, "Parameters")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Technology Object Parameters collection unavailable.");
                var findM = paramsComp.GetType().GetMethod("Find", new[] { typeof(string) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Parameters.Find(string) not available.");

                var p = findM.Invoke(paramsComp, new object[] { parameterName.Trim() })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Parameter '{parameterName}' not found on '{name}'.");

                var valProp = p.GetType().GetProperty("Value")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Parameter.Value property not found.");

                object? oldVal = valProp.GetValue(p);
                object coerced = CoerceToSample(oldVal, valueText);
                valProp.SetValue(p, coerced);
                object? newVal = valProp.GetValue(p);

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    technologyObject = name,
                    parameterName,
                    previousValue = oldVal?.ToString(),
                    value = newVal?.ToString(),
                });
            });
        }

        private static object CoerceToSample(object? sample, string text)
        {
            if (sample is bool)
            {
                if (bool.TryParse(text, out var b)) return b;
                if (text == "1") return true;
                if (text == "0") return false;
            }
            if (sample is int && int.TryParse(text, out var i32)) return i32;
            if (sample is long && long.TryParse(text, out var i64)) return i64;
            if (sample is float && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var f32)) return f32;
            if (sample is double && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var f64)) return f64;
            return text;
        }

        public string CompileTechnologyObject(string softwarePath, string name)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(CompileTechnologyObject), softwarePath);
                var to = FindTechnologyObjectRecursive(plc, name)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Technology Object '{name}' not found in '{softwarePath}'.");

                var compilable = TryGetServiceByTypeName(to, "Siemens.Engineering.Compiler.ICompilable, Siemens.Engineering")
                    ?? (to is ICompilable c ? (object)c : null)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"Technology Object '{name}' does not expose ICompilable.");

                var compileM = compilable.GetType().GetMethod("Compile", Type.EmptyTypes)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ICompilable.Compile() not found.");
                var res = compileM.Invoke(compilable, null);

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    technologyObject = name,
                    state = TryGetPropertyValue(res, "State")?.ToString(),
                    errorCount = TryGetPropertyValue(res, "ErrorCount"),
                    warningCount = TryGetPropertyValue(res, "WarningCount"),
                });
            });
        }
    }
}
