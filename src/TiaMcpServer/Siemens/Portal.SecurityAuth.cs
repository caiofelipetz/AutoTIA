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

using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    /// <summary>
    /// Security, authentication, and protection helpers (Know-How Protection,
    /// Safety F-program login/signatures/groups, and UMAC project login/users).
    /// Uses reflection for Safety/UMAC APIs so V19/V20/V21 compile cleanly.
    /// </summary>
    public partial class Portal
    {
        private static SecureString ToSecureString(string value)
        {
            var ss = new SecureString();
            if (!string.IsNullOrEmpty(value))
            {
                foreach (char c in value) ss.AppendChar(c);
            }
            ss.MakeReadOnly();
            return ss;
        }

        // -------------------- Know-How Protection --------------------

        private PlcBlock? FindBlockByName(string softwarePath, string blockName)
            => FindBlockRecursive(GetPlcSoftware(softwarePath).BlockGroup, blockName);

        public string GetBlockProtectionStatus(string softwarePath, string blockName)
        {
            var block = FindBlockByName(softwarePath, blockName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in '{softwarePath}'.");
            bool isKnowHow = block.IsKnowHowProtected;
            return JsonSerializer.Serialize(new
            {
                softwarePath,
                blockName = block.Name,
                programmingLanguage = block.ProgrammingLanguage.ToString(),
                isKnowHowProtected = isKnowHow
            });
        }

        public string ProtectPlcBlock(string softwarePath, string blockName, string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Password must not be empty.", nameof(password));
            var block = FindBlockByName(softwarePath, blockName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in '{softwarePath}'.");
            var provider = block.GetService<PlcBlockProtectionProvider>()
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"PlcBlockProtectionProvider is not available on '{block.Name}'.");
            using var ss = ToSecureString(password);
            provider.Protect(ss);
            return JsonSerializer.Serialize(new { blockName = block.Name, isKnowHowProtected = block.IsKnowHowProtected });
        }

        public string UnprotectPlcBlock(string softwarePath, string blockName, string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Password must not be empty.", nameof(password));
            var block = FindBlockByName(softwarePath, blockName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in '{softwarePath}'.");
            var provider = block.GetService<PlcBlockProtectionProvider>()
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"PlcBlockProtectionProvider is not available on '{block.Name}'.");
            using var ss = ToSecureString(password);
            provider.Unprotect(ss);
            return JsonSerializer.Serialize(new { blockName = block.Name, isKnowHowProtected = block.IsKnowHowProtected });
        }

        // -------------------- Safety (F-Systems) --------------------

        private object ResolveSafetyAdministrationOrThrow(string softwarePath)
        {
            var plcSw = GetPlcSoftware(softwarePath);
            var container = plcSw.Parent as DeviceItem;
            var device = container?.Parent as Device;

            object? admin = null;
            if (device != null)
            {
                foreach (DeviceItem item in device.DeviceItems)
                {
                    if (item.Classification == DeviceItemClassifications.CPU)
                    {
                        admin = TryGetServiceByTypeName(item, "Siemens.Engineering.Safety.SafetyAdministration, Siemens.Engineering.Safety");
                        if (admin != null) break;
                    }
                }
            }
            admin ??= TryGetServiceByTypeName(plcSw, "Siemens.Engineering.Safety.SafetyAdministration, Siemens.Engineering.Safety");
            if (admin == null)
                throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"SafetyAdministration service not found for '{softwarePath}' (is this an F-CPU with Safety Advanced?).");
            return admin;
        }

        private static Type? ResolveEngineeringType(string typeOrAssemblyQualifiedName)
        {
            Type? t = null;
            try { t = Type.GetType(typeOrAssemblyQualifiedName, throwOnError: false); } catch { }
            if (t != null) return t;

            var parts = typeOrAssemblyQualifiedName.Split(',');
            var shortName = parts[0].Trim();
            t = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => { try { return a.GetType(shortName, false); } catch { return null; } })
                .FirstOrDefault(x => x != null);
            if (t != null) return t;

            foreach (var asmName in new[] { "Siemens.Engineering", "Siemens.Engineering.Base", "Siemens.Engineering.Step7", "Siemens.Engineering.Safety", "Siemens.Engineering.TestSuite", "Siemens.Engineering.Startdrive" })
            {
                try
                {
                    var asm = System.Reflection.Assembly.Load(asmName);
                    t = asm.GetType(shortName, false);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }

        private static object? TryGetServiceByTypeName(object target, string assemblyQualifiedTypeName)
        {
            var t = ResolveEngineeringType(assemblyQualifiedTypeName);
            if (t == null) return null;
            var m = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(x => x.Name == "GetService" && x.IsGenericMethodDefinition && x.GetParameters().Length == 0);
            if (m == null) return null;
            try
            {
                return m.MakeGenericMethod(t).Invoke(target, null);
            }
            catch
            {
                return null;
            }
        }

        public string GetSafetyStatus(string softwarePath)
        {
            var admin = ResolveSafetyAdministrationOrThrow(softwarePath);
            var t = admin.GetType();
            bool passwordSet = (bool)(t.GetProperty("IsSafetyOfflineProgramPasswordSet")?.GetValue(admin) ?? false);
            bool loggedOn = (bool)(t.GetProperty("IsLoggedOnToSafetyOfflineProgram")?.GetValue(admin) ?? false);
            return JsonSerializer.Serialize(new
            {
                softwarePath,
                isSafetyOfflineProgramPasswordSet = passwordSet,
                isLoggedOnToSafetyOfflineProgram = loggedOn
            });
        }

        public string LoginSafetyOfflineProgram(string softwarePath, string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Safety password must not be empty.", nameof(password));
            var admin = ResolveSafetyAdministrationOrThrow(softwarePath);
            var t = admin.GetType();
            var m = t.GetMethod("LoginToSafetyOfflineProgram", new[] { typeof(SecureString) })
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "LoginToSafetyOfflineProgram(SecureString) not found.");
            using var ss = ToSecureString(password);
            m.Invoke(admin, new object[] { ss });
            bool loggedOn = (bool)(t.GetProperty("IsLoggedOnToSafetyOfflineProgram")?.GetValue(admin) ?? false);
            return JsonSerializer.Serialize(new { softwarePath, isLoggedOnToSafetyOfflineProgram = loggedOn });
        }

        public string LogoffSafetyOfflineProgram(string softwarePath)
        {
            var admin = ResolveSafetyAdministrationOrThrow(softwarePath);
            var t = admin.GetType();
            var m = t.GetMethod("LogoffFromSafetyOfflineProgram", Type.EmptyTypes)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "LogoffFromSafetyOfflineProgram() not found.");
            m.Invoke(admin, null);
            bool loggedOn = (bool)(t.GetProperty("IsLoggedOnToSafetyOfflineProgram")?.GetValue(admin) ?? false);
            return JsonSerializer.Serialize(new { softwarePath, isLoggedOnToSafetyOfflineProgram = loggedOn });
        }

        public string ListSafetyRuntimeGroups(string softwarePath)
        {
            var admin = ResolveSafetyAdministrationOrThrow(softwarePath);
            var groupsObj = admin.GetType().GetProperty("RuntimeGroups")?.GetValue(admin) as System.Collections.IEnumerable;
            var groups = new List<object>();
            if (groupsObj != null)
            {
                foreach (var g in groupsObj)
                {
                    var gt = g.GetType();
                    groups.Add(new
                    {
                        name = gt.GetProperty("Name")?.GetValue(g)?.ToString(),
                        mainSafetyBlockName = gt.GetProperty("MainSafetyBlockName")?.GetValue(g)?.ToString(),
                        mainSafetyBlockIDbName = gt.GetProperty("MainSafetyBlockIDbName")?.GetValue(g)?.ToString(),
                        fobName = gt.GetProperty("FOBName")?.GetValue(g)?.ToString(),
                        maximumCycleTime = gt.GetProperty("MaximumCycleTime")?.GetValue(g)?.ToString(),
                        warnCycleTime = gt.GetProperty("WarnCycleTime")?.GetValue(g)?.ToString()
                    });
                }
            }
            return JsonSerializer.Serialize(new { softwarePath, count = groups.Count, runtimeGroups = groups });
        }

        public string GetSafetySignatures(string softwarePath)
        {
            var admin = ResolveSafetyAdministrationOrThrow(softwarePath);
            var progSigs = admin.GetType().GetProperty("ProgramSignatures")?.GetValue(admin);
            var sigsEnum = progSigs?.GetType().GetProperty("Signatures")?.GetValue(progSigs) as System.Collections.IEnumerable;
            var items = new List<object>();
            if (sigsEnum != null)
            {
                foreach (var s in sigsEnum)
                {
                    var st = s.GetType();
                    var rawVal = st.GetProperty("Value")?.GetValue(s);
                    ulong numVal = rawVal != null ? Convert.ToUInt64(rawVal) : 0UL;
                    items.Add(new
                    {
                        name = st.GetProperty("Name")?.GetValue(s)?.ToString(),
                        valueHex = $"0x{numVal:X8}",
                        missing = numVal == 0UL
                    });
                }
            }
            return JsonSerializer.Serialize(new { softwarePath, count = items.Count, signatures = items });
        }

        // -------------------- UMAC / Project Login --------------------

        public string OpenProjectWithCredentials(string projectPath, string userName, string password, string userType = "Project", bool closeForeignProject = false)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) throw new ArgumentException("projectPath is required.");
            if (string.IsNullOrWhiteSpace(userName)) throw new ArgumentException("userName is required.");

            return RunOnSta(() =>
            {
                if (IsPortalNull()) ConnectPortal();
                var fi = new FileInfo(projectPath);
                if (!fi.Exists) throw new FileNotFoundException($"Project file not found: {projectPath}", projectPath);
                TiaRobustnessGuards.CheckFileNotNewerThanPortal(projectPath);

                if (_project != null)
                {
                    var foreign = ForeignOpenProjectName();
                    if (foreign != null && !closeForeignProject)
                        throw new PortalException(PortalErrorCode.InvalidState, ForeignProjectRefusal(foreign, "OpenProjectWithCredentials"));
                    CloseProject();
                }

                var projects = _portal!.Projects;
                var umacDelegateType = typeof(ProjectComposition).Assembly.GetType("Siemens.Engineering.UmacDelegate");
                MethodInfo? openMethod = umacDelegateType == null
                    ? null
                    : projects.GetType().GetMethod("Open", new[] { typeof(FileInfo), umacDelegateType });

                if (openMethod == null || umacDelegateType == null)
                {
                    _project = projects.Open(fi);
                }
                else
                {
                    var helper = new UmacCredentialSupply(userName, password ?? "", userType);
                    var supplyMethod = typeof(UmacCredentialSupply).GetMethod(nameof(UmacCredentialSupply.Supply), BindingFlags.Public | BindingFlags.Instance)!;
                    var del = Delegate.CreateDelegate(umacDelegateType, helper, supplyMethod);
                    _project = (Project?)openMethod.Invoke(projects, new object[] { fi, del });
                }
                _projectOpenedByUs = _project != null;

                return JsonSerializer.Serialize(new
                {
                    opened = _project != null,
                    projectPath = _project?.Path?.FullName ?? projectPath,
                    name = _project?.Name
                });
            });
        }

        private sealed class UmacCredentialSupply
        {
            private readonly string _user;
            private readonly string _password;
            private readonly string _userType;

            public UmacCredentialSupply(string user, string password, string userType)
            {
                _user = user;
                _password = password;
                _userType = string.IsNullOrWhiteSpace(userType) ? "Project" : userType;
            }

            public void Supply(object credentials)
            {
                var ct = credentials.GetType();
                var nameProp = ct.GetProperty("Name");
                nameProp?.SetValue(credentials, _user);

                var typeProp = ct.GetProperty("Type");
                if (typeProp != null && typeProp.PropertyType.IsEnum)
                {
                    var enumVal = Enum.Parse(typeProp.PropertyType, _userType, ignoreCase: true);
                    typeProp.SetValue(credentials, enumVal);
                }

                var setPwd = ct.GetMethod("SetPassword", new[] { typeof(SecureString) });
                if (setPwd != null)
                {
                    using var ss = ToSecureString(_password);
                    setPwd.Invoke(credentials, new object[] { ss });
                }
            }
        }

        public string ProtectProjectWithAdmin(string userName, string password)
        {
            if (CurrentProject == null) throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
                throw new ArgumentException("userName and password are required.");

            var m = CurrentProject.GetType().GetMethod("ProtectProject", new[] { typeof(string), typeof(SecureString) })
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.ProtectProject(string, SecureString) not available in this TIA version.");
            using var ss = ToSecureString(password);
            m.Invoke(CurrentProject, new object[] { userName, ss });
            return JsonSerializer.Serialize(new { protectedByAdmin = userName, project = CurrentProject.Name });
        }

        public string ListProjectUsers()
        {
            if (CurrentProject == null) throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
            var umac = TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.Umac.UmacConfigurator, Siemens.Engineering");
            if (umac == null)
                return JsonSerializer.Serialize(new { umacEnabled = false, users = Array.Empty<object>() });

            var usersProp = umac.GetType().GetProperty("ProjectUsers")?.GetValue(umac) as System.Collections.IEnumerable;
            var users = new List<object>();
            if (usersProp != null)
            {
                foreach (var u in usersProp)
                {
                    var ut = u.GetType();
                    users.Add(new
                    {
                        name = ut.GetProperty("Name")?.GetValue(u)?.ToString(),
                        comment = ut.GetProperty("Comment")?.GetValue(u)?.ToString()
                    });
                }
            }
            return JsonSerializer.Serialize(new { umacEnabled = true, count = users.Count, users });
        }
    }
}
