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

using Siemens.Engineering;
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
        // --- O13: Station Upload, Fingerprint & Hardware Compare ---

        public string UploadStationFromPlc(string ipAddress, string pcInterfaceName = "PLCSIM", string modeName = "PN/IE", int interfaceNumber = 1, bool dryRun = true)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                if (string.IsNullOrWhiteSpace(ipAddress))
                    throw new ArgumentException("ipAddress is required.");

                var uploadProvider = TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.Upload.StationUploadProvider, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "StationUploadProvider is unavailable on the current project.");

                if (dryRun)
                {
                    return JsonSerializer.Serialize(new
                    {
                        dryRun = true,
                        project = CurrentProject.Name,
                        ipAddress,
                        modeName,
                        pcInterfaceName,
                        interfaceNumber,
                        note = "Pass dryRun=false to execute StationUpload into the open project.",
                    });
                }

                var cfg = TryGetPropertyValue(uploadProvider, "Configuration")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "StationUploadProvider.Configuration not found.");
                var modes = TryGetPropertyValue(cfg, "Modes");
                var mode = modes?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(modes, new object[] { modeName })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Connection mode '{modeName}' not found.");
                var pcInterfaces = TryGetPropertyValue(mode, "PcInterfaces");
                var pcIf = pcInterfaces?.GetType().GetMethod("Find", new[] { typeof(string), typeof(int) })?.Invoke(pcInterfaces, new object[] { pcInterfaceName, interfaceNumber })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"PC interface '{pcInterfaceName}' (#{interfaceNumber}) not found.");
                var addresses = TryGetPropertyValue(pcIf, "Addresses");
                var addr = addresses?.GetType().GetMethod("Create", new[] { typeof(string) })?.Invoke(addresses, new object[] { ipAddress.Trim() })
                    ?? throw new PortalException(PortalErrorCode.OpennessError, $"Failed to create ConfigurationAddress '{ipAddress}'.");

                var uploadMethod = uploadProvider.GetType().GetMethods()
                    .FirstOrDefault(m => m.Name == "StationUpload" && m.GetParameters().Length == 2)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "StationUpload(ConfigurationAddress, UploadConfigurationDelegate) not found.");

                var delType = uploadMethod.GetParameters()[1].ParameterType;
                var noOpDelegate = CreateNoOpConfigurationDelegate(delType);
                var result = uploadMethod.Invoke(uploadProvider, new[] { addr, noOpDelegate });
                var station = TryGetPropertyValue(result, "UploadedStation");

                return JsonSerializer.Serialize(new
                {
                    dryRun = false,
                    ipAddress,
                    uploadedStationName = TryGetPropertyValue(station, "Name")?.ToString(),
                    status = "ok",
                });
            });
        }

        private static Delegate CreateNoOpConfigurationDelegate(Type delegateType)
        {
            var invoke = delegateType.GetMethod("Invoke")!;
            var paramExpr = System.Linq.Expressions.Expression.Parameter(invoke.GetParameters()[0].ParameterType, "cfg");
            var body = System.Linq.Expressions.Expression.Empty();
            return System.Linq.Expressions.Expression.Lambda(delegateType, body, paramExpr).Compile();
        }

        public string GetBlockFingerprint(string softwarePath, string blockName)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(GetBlockFingerprint), softwarePath);
                var block = FindBlockRecursive(plc.BlockGroup, blockName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in '{softwarePath}'.");

                var fp = TryGetServiceByTypeName(block, "Siemens.Engineering.SW.FingerprintProvider, Siemens.Engineering.Step7")
                    ?? TryGetServiceByTypeName(block, "Siemens.Engineering.SW.FingerprintProvider, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "FingerprintProvider is unavailable for this block.");

                var getM = fp.GetType().GetMethod("GetFingerprint", Type.EmptyTypes)
                    ?? fp.GetType().GetMethods().FirstOrDefault(m => m.Name.Contains("Fingerprint") && m.GetParameters().Length == 0)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "FingerprintProvider.GetFingerprint() not found.");
                var value = getM.Invoke(fp, null);

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    blockName = block.Name,
                    fingerprint = value?.ToString(),
                });
            });
        }

        public string ComparePlcHardware(string devicePath)
        {
            return RunOnSta(() =>
            {
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                var online = TryGetServiceByTypeName(device, "Siemens.Engineering.Online.OnlineProvider, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "OnlineProvider unavailable for hardware compare.");

                var compareM = online.GetType().GetMethod("ComparePlcHardware", Type.EmptyTypes)
                    ?? online.GetType().GetMethod("CompareHardware", Type.EmptyTypes)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Hardware compare method not found on OnlineProvider.");
                var res = compareM.Invoke(online, null);

                return JsonSerializer.Serialize(new
                {
                    devicePath,
                    compareResult = TryGetPropertyValue(res, "CompareResult")?.ToString() ?? res?.ToString(),
                });
            });
        }

        // --- O14: PLC Master Secret & Access Level ---

        public string SetPlcMasterSecret(string devicePath, string password, bool deleteExisting = false)
        {
            return RunOnSta(() =>
            {
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                object? mgr = null;
                foreach (var item in WalkDeviceItems(device.DeviceItems))
                {
                    mgr = TryGetServiceByTypeName(item, "Siemens.Engineering.HW.Features.PlcMasterSecretConfigurator, Siemens.Engineering")
                       ?? TryGetServiceByTypeName(item, "Siemens.Engineering.Security.PlcMasterSecretConfigurator, Siemens.Engineering");
                    if (mgr != null) break;
                }
                if (mgr == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"PlcMasterSecretConfigurator not found on '{devicePath}'.");

                if (deleteExisting)
                {
                    var del = mgr.GetType().GetMethod("DeleteMasterSecret", Type.EmptyTypes)
                        ?? mgr.GetType().GetMethod("Delete", Type.EmptyTypes)
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "DeleteMasterSecret not available.");
                    del.Invoke(mgr, null);
                    return JsonSerializer.Serialize(new { devicePath, action = "deleteMasterSecret", status = "ok" });
                }

                if (string.IsNullOrEmpty(password))
                    throw new ArgumentException("password is required when deleteExisting=false.");

                using var sec = ToSecureString(password);
                var setM = mgr.GetType().GetMethod("SetMasterSecret", new[] { typeof(SecureString) })
                    ?? mgr.GetType().GetMethod("SetPassword", new[] { typeof(SecureString) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SetMasterSecret(SecureString) not available.");
                setM.Invoke(mgr, new object[] { sec });

                return JsonSerializer.Serialize(new { devicePath, action = "setMasterSecret", status = "ok" });
            });
        }

        public string SetPlcAccessLevel(string devicePath, string accessLevel, string? password = null)
        {
            return RunOnSta(() =>
            {
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                object? provider = null;
                foreach (var item in WalkDeviceItems(device.DeviceItems))
                {
                    provider = TryGetServiceByTypeName(item, "Siemens.Engineering.HW.Features.PlcAccessLevelProvider, Siemens.Engineering");
                    if (provider != null) break;
                }
                if (provider == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"PlcAccessLevelProvider not found on '{devicePath}'.");

                var levelProp = provider.GetType().GetProperty("PlcAccessLevel")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "PlcAccessLevel property not found.");
                var parsedLevel = Enum.Parse(levelProp.PropertyType, accessLevel.Trim(), ignoreCase: true);
                levelProp.SetValue(provider, parsedLevel);

                if (!string.IsNullOrEmpty(password))
                {
                    using var sec = ToSecureString(password);
                    var setPw = provider.GetType().GetMethod("SetPassword", new[] { levelProp.PropertyType, typeof(SecureString) })
                        ?? provider.GetType().GetMethod("SetPassword", new[] { typeof(SecureString) });
                    if (setPw != null)
                    {
                        var ps = setPw.GetParameters();
                        setPw.Invoke(provider, ps.Length == 2 ? new object[] { parsedLevel, sec } : new object[] { sec });
                    }
                }

                return JsonSerializer.Serialize(new
                {
                    devicePath,
                    accessLevel = levelProp.GetValue(provider)?.ToString(),
                    passwordSet = !string.IsNullOrEmpty(password),
                });
            });
        }

        // --- O15: UMAC Unprotect & Roles ---

        public string UnprotectProject(string userName, string password)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                var m = CurrentProject.GetType().GetMethod("UnprotectProject", new[] { typeof(string), typeof(SecureString) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.UnprotectProject(string, SecureString) not available.");
                using var sec = ToSecureString(password);
                m.Invoke(CurrentProject, new object[] { userName, sec });
                return JsonSerializer.Serialize(new { project = CurrentProject.Name, unprotected = true });
            });
        }

        public string ListUmacRoles()
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                var umac = TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.Umac.UmacConfigurator, Siemens.Engineering");
                if (umac == null)
                    return JsonSerializer.Serialize(new { umacEnabled = false, roles = Array.Empty<object>() });

                var rolesProp = TryGetPropertyValue(umac, "Roles") as IEnumerable;
                var roles = new List<object>();
                if (rolesProp != null)
                {
                    foreach (var r in rolesProp)
                    {
                        if (r == null) continue;
                        roles.Add(new
                        {
                            name = TryGetPropertyValue(r, "Name")?.ToString(),
                            comment = TryGetPropertyValue(r, "Comment")?.ToString(),
                        });
                    }
                }
                return JsonSerializer.Serialize(new { umacEnabled = true, count = roles.Count, roles });
            });
        }

        public string CreateUmacRole(string roleName, string? comment = null)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                var umac = TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.Umac.UmacConfigurator, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "UmacConfigurator unavailable (is UMAC enabled on the project?).");

                var roles = TryGetPropertyValue(umac, "Roles")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "UmacConfigurator.Roles not found.");
                var createM = roles.GetType().GetMethod("Create", new[] { typeof(string) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Roles.Create(string) not found.");
                var role = createM.Invoke(roles, new object[] { roleName });
                if (role != null && !string.IsNullOrEmpty(comment))
                {
                    var cProp = role.GetType().GetProperty("Comment");
                    if (cProp != null && cProp.CanWrite) cProp.SetValue(role, comment);
                }
                return JsonSerializer.Serialize(new { roleName = TryGetPropertyValue(role, "Name")?.ToString() ?? roleName, created = true });
            });
        }

        public string AssignUmacRoleToUser(string userName, string roleName)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                var umac = TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.Umac.UmacConfigurator, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "UmacConfigurator unavailable.");

                var users = TryGetPropertyValue(umac, "ProjectUsers")
                    ?? TryGetPropertyValue(umac, "Users");
                var user = users?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(users, new object[] { userName })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"UMAC user '{userName}' not found.");

                var roles = TryGetPropertyValue(umac, "Roles");
                var role = roles?.GetType().GetMethod("Find", new[] { typeof(string) })?.Invoke(roles, new object[] { roleName })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"UMAC role '{roleName}' not found.");

                var userRoles = TryGetPropertyValue(user, "Roles")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.Roles collection not found.");
                var assignM = userRoles.GetType().GetMethod("Assign", new[] { role.GetType() })
                    ?? userRoles.GetType().GetMethod("Add", new[] { role.GetType() })
                    ?? userRoles.GetType().GetMethods().FirstOrDefault(m => (m.Name == "Assign" || m.Name == "Add") && m.GetParameters().Length == 1)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.Roles.Assign/Add not found.");
                assignM.Invoke(userRoles, new[] { role });

                return JsonSerializer.Serialize(new { userName, roleName, assigned = true });
            });
        }

        // --- O16: Safety Settings & Printout ---

        public string PrintSafetySummary(string devicePath, string outputPdfPath, bool compact = false)
        {
            return RunOnSta(() =>
            {
                if (string.IsNullOrWhiteSpace(outputPdfPath))
                    throw new ArgumentException("outputPdfPath is required.");
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                object? printout = null;
                foreach (var item in WalkDeviceItems(device.DeviceItems))
                {
                    printout = TryGetServiceByTypeName(item, "Siemens.Engineering.Safety.SafetyPrintout, Siemens.Engineering.Safety");
                    if (printout != null) break;
                }
                if (printout == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"SafetyPrintout service not found on '{devicePath}'.");

                var fi = new FileInfo(Path.GetFullPath(outputPdfPath));
                fi.Directory?.Create();
                if (fi.Exists) fi.Delete();

                var printM = printout.GetType().GetMethods().FirstOrDefault(m => m.Name == "Print" && m.GetParameters().Length == 4)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SafetyPrintout.Print(4 args) not found.");
                var ps = printM.GetParameters();
                var printer = Enum.Parse(ps[0].ParameterType, "MicrosoftPrintToPdf", ignoreCase: true);
                var option = Enum.Parse(ps[3].ParameterType, compact ? "Compact" : "All", ignoreCase: true);

                bool ok = (bool)(printM.Invoke(printout, new object[] { printer, fi, "DocuInfo_ISO_A4_Portrait", option }) ?? false);
                fi.Refresh();

                return JsonSerializer.Serialize(new
                {
                    devicePath,
                    outputPdfPath = fi.FullName,
                    printed = ok,
                    exists = fi.Exists,
                    sizeBytes = fi.Exists ? fi.Length : 0,
                });
            });
        }

        public string GetSafetySettings(string softwarePath)
        {
            return RunOnSta(() =>
            {
                var admin = ResolveSafetyAdministrationOrThrow(softwarePath);
                var settings = TryGetPropertyValue(admin, "Settings")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SafetyAdministration.Settings not available.");

                var dict = new Dictionary<string, object?>();
                foreach (var prop in settings.GetType().GetProperties())
                {
                    if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                    try
                    {
                        var val = prop.GetValue(settings);
                        dict[prop.Name] = val is ValueType || val is string ? val : val?.ToString();
                    }
                    catch { }
                }

                return JsonSerializer.Serialize(new { softwarePath, settings = dict });
            });
        }
    }
}
