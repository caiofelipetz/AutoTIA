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

using Siemens.Engineering.HW;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    /// <summary>
    /// SINAMICS Startdrive Openness support via runtime reflection over
    /// Siemens.Engineering.MC.Drives (zero compile-time dependency on Startdrive).
    /// </summary>
    public partial class Portal
    {
        private static object? ResolveDriveObject(DeviceItem item)
        {
            return TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObjectContainer, Siemens.Engineering.MC.Drives")
                ?? TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObject, Siemens.Engineering.MC.Drives");
        }

        private IEnumerable<(Device Device, DeviceItem Item, object DriveObj)> EnumerateDriveObjects()
        {
            foreach (var dev in EnumerateAllDevices())
            {
                foreach (var item in WalkDeviceItems(dev.DeviceItems))
                {
                    var svc = TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObjectContainer, Siemens.Engineering.MC.Drives");
                    if (svc != null)
                    {
                        var driveObjs = svc.GetType().GetProperty("DriveObjects")?.GetValue(svc) as IEnumerable;
                        if (driveObjs != null)
                        {
                            foreach (var d in driveObjs)
                                yield return (dev, item, d);
                        }
                        continue;
                    }
                    var direct = TryGetServiceByTypeName(item, "Siemens.Engineering.MC.Drives.DriveObject, Siemens.Engineering.MC.Drives");
                    if (direct != null)
                        yield return (dev, item, direct);
                }
            }
        }

        private static IEnumerable<DeviceItem> WalkDeviceItems(DeviceItemComposition? items)
        {
            if (items == null) yield break;
            foreach (DeviceItem item in items)
            {
                yield return item;
                foreach (var child in WalkDeviceItems(item.DeviceItems))
                    yield return child;
            }
        }

        public string ListDriveDevices()
        {
            if (CurrentProject == null) throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");
            var list = new List<object>();
            foreach (var (dev, item, driveObj) in EnumerateDriveObjects())
            {
                var dt = driveObj.GetType();
                list.Add(new
                {
                    deviceName = dev.Name,
                    deviceItemName = item.Name,
                    driveObjectName = dt.GetProperty("Name")?.GetValue(driveObj)?.ToString()
                });
            }
            return JsonSerializer.Serialize(new
            {
                count = list.Count,
                drives = list,
                note = list.Count == 0 ? "No SINAMICS DriveObjects found (requires Startdrive Openness and drive devices in project)." : null
            });
        }

        private object FindDriveObjectOrThrow(string deviceName, string? driveObjectName = null)
        {
            var matches = EnumerateDriveObjects()
                .Where(x => string.Equals(x.Device.Name, deviceName, StringComparison.OrdinalIgnoreCase)
                         || string.Equals(x.Item.Name, deviceName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (!string.IsNullOrWhiteSpace(driveObjectName))
            {
                matches = matches.Where(x =>
                    string.Equals(x.DriveObj.GetType().GetProperty("Name")?.GetValue(x.DriveObj)?.ToString(),
                                  driveObjectName, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (matches.Count == 0)
                throw new PortalException(PortalErrorCode.NotFound, $"DriveObject not found for device '{deviceName}'.");
            return matches[0].DriveObj;
        }

        public string GetDriveParameters(string deviceName, string? driveObjectName = null, string? parameterFilter = null, int maxParams = 200)
        {
            var driveObj = FindDriveObjectOrThrow(deviceName, driveObjectName);
            var paramsProp = driveObj.GetType().GetProperty("Parameters")?.GetValue(driveObj) as IEnumerable;
            var results = new List<object>();
            if (paramsProp != null)
            {
                foreach (var p in paramsProp)
                {
                    var pt = p.GetType();
                    string name = pt.GetProperty("Name")?.GetValue(p)?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(parameterFilter) &&
                        name.IndexOf(parameterFilter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    results.Add(new
                    {
                        name,
                        value = pt.GetProperty("Value")?.GetValue(p)?.ToString(),
                        unit = pt.GetProperty("Unit")?.GetValue(p)?.ToString()
                    });
                    if (results.Count >= maxParams) break;
                }
            }
            return JsonSerializer.Serialize(new { deviceName, count = results.Count, parameters = results });
        }

        public string SetDriveParameter(string deviceName, string parameterName, string value, string? driveObjectName = null)
        {
            var driveObj = FindDriveObjectOrThrow(deviceName, driveObjectName);
            var paramsProp = driveObj.GetType().GetProperty("Parameters")?.GetValue(driveObj);
            if (paramsProp == null)
                throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "DriveObject.Parameters not available.");

            var findMethod = paramsProp.GetType().GetMethod("Find", new[] { typeof(string) });
            var param = findMethod?.Invoke(paramsProp, new object[] { parameterName });
            if (param == null)
                throw new PortalException(PortalErrorCode.NotFound, $"Drive parameter '{parameterName}' not found on '{deviceName}'.");

            var valProp = param.GetType().GetProperty("Value")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"Parameter '{parameterName}' has no writable Value property.");
            object converted = Convert.ChangeType(value, valProp.PropertyType);
            valProp.SetValue(param, converted);
            return JsonSerializer.Serialize(new
            {
                deviceName,
                parameterName,
                newValue = valProp.GetValue(param)?.ToString()
            });
        }

        public string GetDriveTelegrams(string deviceName, string? driveObjectName = null)
        {
            var driveObj = FindDriveObjectOrThrow(deviceName, driveObjectName);
            var telegrams = driveObj.GetType().GetProperty("Telegrams")?.GetValue(driveObj) as IEnumerable;
            var list = new List<object>();
            if (telegrams != null)
            {
                foreach (var tg in telegrams)
                {
                    var tt = tg.GetType();
                    list.Add(new
                    {
                        type = tt.GetProperty("Type")?.GetValue(tg)?.ToString(),
                        telegramNumber = tt.GetProperty("TelegramNumber")?.GetValue(tg)?.ToString(),
                        pkWLength = tt.GetProperty("PkwLength")?.GetValue(tg)?.ToString()
                    });
                }
            }
            return JsonSerializer.Serialize(new { deviceName, count = list.Count, telegrams = list });
        }
    }
}
