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

using Siemens.Engineering.HW;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        public string SaveDriveRamToRom(string devicePath)
        {
            return RunOnSta(() =>
            {
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                object? driveObj = null;
                foreach (var item in WalkDeviceItems(device.DeviceItems))
                {
                    driveObj = TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObject, Siemens.Engineering.Startdrive")
                            ?? TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObject, Siemens.Engineering");
                    if (driveObj != null) break;
                }
                if (driveObj == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"Startdrive DriveObject service not found on '{devicePath}'.");

                var saveM = driveObj.GetType().GetMethod("SaveRamToRom", Type.EmptyTypes)
                    ?? driveObj.GetType().GetMethod("CopyRamToRom", Type.EmptyTypes)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SaveRamToRom / CopyRamToRom method not found on DriveObject.");
                saveM.Invoke(driveObj, null);

                return JsonSerializer.Serialize(new { devicePath, savedRamToRom = true });
            });
        }

        public string RunSivarcGeneration(bool dryRun = true)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var sivarc = TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.SiVArc.SiVArc, Siemens.Engineering.SiVArc")
                    ?? TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.SiVArc.SiVArc, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SiVArc service is unavailable (requires SiVArc installed/licensed).");

                if (dryRun)
                    return JsonSerializer.Serialize(new { dryRun = true, project = CurrentProject.Name, sivarcAvailable = true, note = "Pass dryRun=false to run SiVArc generation." });

                var genM = sivarc.GetType().GetMethods().FirstOrDefault(m => m.Name == "Generate" && m.GetParameters().Length == 0)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SiVArc.Generate() not found.");
                var res = genM.Invoke(sivarc, null);

                return JsonSerializer.Serialize(new
                {
                    dryRun = false,
                    project = CurrentProject.Name,
                    result = res?.ToString() ?? "Generated",
                });
            });
        }

        public string ListOptionalCharts(string softwarePath, string chartKind = "cfc")
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(ListOptionalCharts), softwarePath);
                string svcType = (chartKind ?? "cfc").Trim().ToLowerInvariant() switch
                {
                    "cfc" => "Siemens.Engineering.CFC.CfcChartProvider, Siemens.Engineering.CFC",
                    "dcc" => "Siemens.Engineering.DCC.DccChartProvider, Siemens.Engineering.DCC",
                    _ => throw new ArgumentException($"Unsupported chartKind '{chartKind}'. Use cfc or dcc."),
                };

                var provider = TryGetServiceByTypeName(plc, svcType)
                    ?? TryGetServiceByTypeName(plc, svcType.Split(',')[0] + ", Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"{chartKind.ToUpperInvariant()} service unavailable (optional package may not be installed or was removed in V21.1).");

                var charts = TryGetPropertyValue(provider, "Charts") as IEnumerable;
                var names = new List<string>();
                if (charts != null)
                {
                    foreach (var c in charts)
                    {
                        var n = TryGetPropertyValue(c, "Name")?.ToString();
                        if (!string.IsNullOrEmpty(n)) names.Add(n);
                    }
                }
                return JsonSerializer.Serialize(new { softwarePath, chartKind, count = names.Count, charts = names });
            });
        }

        public string ListRhSystems()
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var rhList = new List<object>();
                foreach (var dev in CurrentProject.Devices)
                {
                    var rh = TryGetServiceByTypeName(dev, "Siemens.Engineering.HW.RHSystem, Siemens.Engineering")
                        ?? (dev.GetType().Name.Contains("RH", StringComparison.OrdinalIgnoreCase) ? dev : null);
                    if (rh == null) continue;

                    rhList.Add(new
                    {
                        name = dev.Name,
                        typeName = dev.GetType().Name,
                        primaryPlc = TryGetPropertyValue(rh, "PrimaryPlc")?.ToString(),
                        backupPlc = TryGetPropertyValue(rh, "BackupPlc")?.ToString(),
                    });
                }

                return JsonSerializer.Serialize(new { project = CurrentProject.Name, count = rhList.Count, rhSystems = rhList });
            });
        }
    }
}
