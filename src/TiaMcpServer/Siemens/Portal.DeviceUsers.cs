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

using Microsoft.Win32;
using Siemens.Engineering.HW;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        private object ResolveDeviceUserService(string devicePath, string family, string? itemName = null)
        {
            var device = GetDevice(devicePath)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

            string serviceType = (family ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "webserver" => "Siemens.Engineering.HW.Features.WebserverUserManagement, Siemens.Engineering",
                "simplewebserver" => "Siemens.Engineering.HW.Features.SimpleWebserverUserManagement, Siemens.Engineering",
                "opcua" => "Siemens.Engineering.HW.Features.OpcUaUserManagement, Siemens.Engineering",
                _ => throw new ArgumentException($"Unsupported family '{family}'. Use webserver, simpleWebserver, or opcUa."),
            };

            foreach (var item in WalkDeviceItems(device.DeviceItems))
            {
                if (!string.IsNullOrWhiteSpace(itemName)
                    && !string.Equals(item.Name, itemName, StringComparison.OrdinalIgnoreCase))
                    continue;
                var svc = TryGetServiceByTypeName(item, serviceType);
                if (svc != null) return svc;
            }

            throw new PortalException(PortalErrorCode.NotSupportedOnVersion,
                $"Service '{family}' not found on device '{devicePath}' (check TIA version or CPU/OPC UA firmware capabilities).");
        }

        private static string[] DecodePermissionFlags(object? permissions)
        {
            if (permissions == null || !permissions.GetType().IsEnum) return Array.Empty<string>();
            long val = Convert.ToInt64(permissions);
            var names = new List<string>();
            foreach (var member in Enum.GetValues(permissions.GetType()))
            {
                long bit = Convert.ToInt64(member);
                if (bit != 0 && (val & bit) == bit)
                    names.Add(member.ToString()!);
            }
            if (names.Count == 0)
                names.Add(Enum.GetName(permissions.GetType(), Enum.ToObject(permissions.GetType(), 0)) ?? "None");
            return names.ToArray();
        }

        public string ManageDeviceUsers(
            string devicePath,
            string family,
            string action = "read",
            string userName = "",
            string password = "",
            string[]? permissions = null,
            bool? active = null,
            string? newName = null,
            string? itemName = null,
            bool dryRun = true)
        {
            return RunOnSta(() =>
            {
                var svc = ResolveDeviceUserService(devicePath, family, itemName);
                string compPropName = family.Equals("opcUa", StringComparison.OrdinalIgnoreCase) ? "OpcUaUsers" : "WebserverUsers";
                var comp = TryGetPropertyValue(svc, compPropName)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"Property '{compPropName}' not found on {family} service.");

                var users = new List<object>();
                if (comp is IEnumerable en)
                {
                    foreach (var u in en)
                        if (u != null) users.Add(u);
                }

                string act = (action ?? "read").Trim().ToLowerInvariant();
                if (act == "read")
                {
                    var rows = users.Select(u => new
                    {
                        userName = TryGetPropertyValue(u, "UserName")?.ToString(),
                        active = TryGetPropertyValue(u, "Active") as bool?,
                        permissions = DecodePermissionFlags(TryGetPropertyValue(u, "Permissions")),
                    }).ToArray();

                    return JsonSerializer.Serialize(new
                    {
                        devicePath,
                        family,
                        count = rows.Length,
                        users = rows,
                    });
                }

                if (string.IsNullOrWhiteSpace(userName))
                    throw new ArgumentException("userName is required for write actions.");

                var existing = users.FirstOrDefault(u =>
                    string.Equals(TryGetPropertyValue(u, "UserName")?.ToString(), userName, StringComparison.Ordinal));

                if (act == "create" && existing != null)
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"User '{userName}' already exists.");
                if (act != "create" && existing == null)
                    throw new PortalException(PortalErrorCode.NotFound, $"User '{userName}' not found.");

                if (dryRun)
                {
                    return JsonSerializer.Serialize(new
                    {
                        dryRun = true,
                        devicePath,
                        family,
                        action = act,
                        userName,
                        permissions = permissions ?? Array.Empty<string>(),
                        note = "Pass dryRun=false to apply (requires Webserver/OPC UA authentication enabled on CPU).",
                    });
                }

                switch (act)
                {
                    case "create":
                    {
                        using var sec = ToSecureString(password);
                        if (family.Equals("opcUa", StringComparison.OrdinalIgnoreCase))
                        {
                            var m = comp.GetType().GetMethod("Create", new[] { typeof(string), typeof(SecureString) })
                                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "OpcUaUsers.Create(string, SecureString) not found.");
                            m.Invoke(comp, new object[] { userName, sec });
                        }
                        else
                        {
                            var createMethods = comp.GetType().GetMethods().Where(m => m.Name == "Create").ToArray();
                            var m3 = createMethods.FirstOrDefault(m => m.GetParameters().Length == 3 && m.GetParameters()[2].ParameterType == typeof(SecureString));
                            if (m3 != null)
                            {
                                var permType = m3.GetParameters()[1].ParameterType;
                                object permVal = ParseEnumFlags(permType, permissions);
                                m3.Invoke(comp, new object[] { userName, permVal, sec });
                            }
                            else
                            {
                                var m2 = createMethods.FirstOrDefault(m => m.GetParameters().Length == 2 && m.GetParameters()[1].ParameterType == typeof(SecureString))
                                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "WebserverUsers.Create method not found.");
                                m2.Invoke(comp, new object[] { userName, sec });
                            }
                        }
                        break;
                    }
                    case "delete":
                    {
                        var del = existing!.GetType().GetMethod("Delete", Type.EmptyTypes)
                            ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.Delete() not found.");
                        del.Invoke(existing, null);
                        break;
                    }
                    case "setpassword":
                    {
                        using var sec = ToSecureString(password);
                        var setPw = existing!.GetType().GetMethod("SetPassword", new[] { typeof(SecureString) })
                            ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.SetPassword(SecureString) not found.");
                        setPw.Invoke(existing, new object[] { sec });
                        break;
                    }
                    case "setpermissions":
                    {
                        var pProp = existing!.GetType().GetProperty("Permissions")
                            ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.Permissions property not found.");
                        pProp.SetValue(existing, ParseEnumFlags(pProp.PropertyType, permissions));
                        break;
                    }
                    case "setactive":
                    {
                        if (!active.HasValue) throw new ArgumentException("active bool is required for setActive.");
                        var aProp = existing!.GetType().GetProperty("Active")
                            ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.Active property not found.");
                        aProp.SetValue(existing, active.Value);
                        break;
                    }
                    case "rename":
                    {
                        if (string.IsNullOrWhiteSpace(newName)) throw new ArgumentException("newName is required for rename.");
                        var nProp = existing!.GetType().GetProperty("UserName")
                            ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.UserName property not writable.");
                        nProp.SetValue(existing, newName);
                        break;
                    }
                    default:
                        throw new ArgumentException($"Unsupported action '{action}'. Use read, create, delete, setPassword, setPermissions, setActive, or rename.");
                }

                return JsonSerializer.Serialize(new
                {
                    dryRun = false,
                    devicePath,
                    family,
                    action = act,
                    userName = newName ?? userName,
                    status = "ok",
                });
            });
        }

        private static object ParseEnumFlags(Type enumType, string[]? names)
        {
            if (names == null || names.Length == 0)
                return Enum.ToObject(enumType, 0);
            long combined = 0;
            foreach (var n in names.Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                var parsed = Enum.Parse(enumType, n.Trim(), ignoreCase: true);
                combined |= Convert.ToInt64(parsed);
            }
            return Enum.ToObject(enumType, combined);
        }

        public string GetPgPcDiagnostic()
        {
            var regEntries = new List<object>();
            string[] regPaths =
            {
                @"SOFTWARE\WOW6432Node\Siemens\SINEC\LogDevices",
                @"SOFTWARE\Siemens\SINEC\LogDevices",
            };

            foreach (var path in regPaths)
            {
                try
                {
                    using var baseKey = Registry.LocalMachine.OpenSubKey(path, writable: false);
                    if (baseKey == null) continue;
                    foreach (var subName in baseKey.GetSubKeyNames())
                    {
                        using var sub = baseKey.OpenSubKey(subName, writable: false);
                        if (sub == null) continue;
                        var vals = new Dictionary<string, string?>();
                        foreach (var vName in sub.GetValueNames())
                            vals[vName] = sub.GetValue(vName)?.ToString();
                        regEntries.Add(new { registryPath = $@"HKLM\{path}\{subName}", accessPoint = subName, values = vals });
                    }
                }
                catch { }
            }

            var oamFiles = new List<object>();
            var oamDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Siemens", "Automation", "Simatic OAM", "data", "LogDevices");
            if (Directory.Exists(oamDir))
            {
                foreach (var file in Directory.GetFiles(oamDir, "*.xml"))
                {
                    oamFiles.Add(new { fileName = Path.GetFileName(file), fullPath = file });
                }
            }

            return JsonSerializer.Serialize(new
            {
                registryAccessPointsCount = regEntries.Count,
                registryAccessPoints = regEntries,
                simaticOamDir = oamDir,
                simaticOamXmlCount = oamFiles.Count,
                simaticOamXmlFiles = oamFiles,
            });
        }
    }
}
