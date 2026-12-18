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
using Siemens.Engineering.Library;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        // --- O17: Software Units (Create, Delete, Publish, Relations) ---

        private object ResolveUnitGroup(PlcSoftware plc)
        {
            var provider = TryGetServiceByTypeName(plc, "Siemens.Engineering.SW.Units.PlcUnitProvider, Siemens.Engineering.Step7")
                ?? TryGetServiceByTypeName(plc, "Siemens.Engineering.SW.Units.PlcUnitProvider, Siemens.Engineering")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "PlcUnitProvider is unavailable.");
            return TryGetPropertyValue(provider, "UnitGroup")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "PlcUnitProvider.UnitGroup not found.");
        }

        private object ResolveUnitByName(PlcSoftware plc, string unitName)
        {
            var ug = ResolveUnitGroup(plc);
            var units = TryGetPropertyValue(ug, "Units")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "UnitGroup.Units not found.");
            var find = units.GetType().GetMethod("Find", new[] { typeof(string) });
            return find?.Invoke(units, new object[] { unitName })
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Software Unit '{unitName}' not found.");
        }

        public string CreateSoftwareUnit(string softwarePath, string unitName)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(CreateSoftwareUnit), softwarePath);
                var ug = ResolveUnitGroup(plc);
                var units = TryGetPropertyValue(ug, "Units")!;
                var create = units.GetType().GetMethod("Create", new[] { typeof(string) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Units.Create(string) not found.");
                var unit = create.Invoke(units, new object[] { unitName });
                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    unitName = TryGetPropertyValue(unit, "Name")?.ToString() ?? unitName,
                    created = true,
                });
            });
        }

        public string DeleteSoftwareUnit(string softwarePath, string unitName, bool dryRun = true)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(DeleteSoftwareUnit), softwarePath);
                var unit = ResolveUnitByName(plc, unitName);
                if (dryRun)
                    return JsonSerializer.Serialize(new { dryRun = true, softwarePath, unitName, note = "Pass dryRun=false to delete." });

                var del = unit.GetType().GetMethod("Delete", Type.EmptyTypes)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "PlcUnit.Delete() not found.");
                del.Invoke(unit, null);
                return JsonSerializer.Serialize(new { dryRun = false, softwarePath, unitName, deleted = true });
            });
        }

        public string PublishSoftwareUnitObject(string softwarePath, string unitName, string blockName, bool publish = true)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(PublishSoftwareUnitObject), softwarePath);
                var unit = ResolveUnitByName(plc, unitName);
                var bg = TryGetPropertyValue(unit, "BlockGroup") as PlcBlockGroup
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Unit BlockGroup unavailable.");
                var block = FindBlockRecursive(bg, blockName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in unit '{unitName}'.");

                var accessType = ResolveEngineeringType("Siemens.Engineering.SW.Units.UnitAccessType, Siemens.Engineering.Step7")
                    ?? ResolveEngineeringType("Siemens.Engineering.SW.Units.UnitAccessType, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "UnitAccessType enum not found.");
                object val = Enum.Parse(accessType, publish ? "Published" : "Unpublished", ignoreCase: true);
                block.SetAttribute("Access", val);

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    unitName,
                    blockName = block.Name,
                    access = block.GetAttribute("Access")?.ToString(),
                });
            });
        }

        public string GetUnitRelations(string softwarePath, string unitName)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(GetUnitRelations), softwarePath);
                var unit = ResolveUnitByName(plc, unitName);
                var rels = TryGetPropertyValue(unit, "Relations") as IEnumerable;
                var list = new List<object>();
                if (rels != null)
                {
                    foreach (var r in rels)
                    {
                        if (r == null) continue;
                        list.Add(new
                        {
                            relatedObject = TryGetPropertyValue(r, "RelatedObject")?.ToString(),
                            relationType = TryGetPropertyValue(r, "RelationType")?.ToString(),
                        });
                    }
                }
                return JsonSerializer.Serialize(new { softwarePath, unitName, count = list.Count, relations = list });
            });
        }

        public string ManageUnitRelation(string softwarePath, string unitName, string action, string relatedObject, string relationType = "SoftwareUnit")
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(ManageUnitRelation), softwarePath);
                var unit = ResolveUnitByName(plc, unitName);
                var rels = TryGetPropertyValue(unit, "Relations")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "PlcUnit.Relations unavailable.");

                string act = (action ?? string.Empty).Trim().ToLowerInvariant();
                if (act == "create")
                {
                    var relEnum = ResolveEngineeringType("Siemens.Engineering.SW.Units.UnitRelationType, Siemens.Engineering.Step7")
                        ?? ResolveEngineeringType("Siemens.Engineering.SW.Units.UnitRelationType, Siemens.Engineering")
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "UnitRelationType enum not found.");
                    object rt = Enum.Parse(relEnum, relationType.Trim(), ignoreCase: true);
                    var createM = rels.GetType().GetMethod("Create", new[] { typeof(string), relEnum })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Relations.Create(string, UnitRelationType) not found.");
                    createM.Invoke(rels, new[] { relatedObject, rt });
                }
                else if (act == "delete")
                {
                    var findM = rels.GetType().GetMethod("Find", new[] { typeof(string) });
                    var rel = findM?.Invoke(rels, new object[] { relatedObject })
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"Relation '{relatedObject}' not found on unit '{unitName}'.");
                    rel.GetType().GetMethod("Delete", Type.EmptyTypes)?.Invoke(rel, null);
                }
                else
                {
                    throw new ArgumentException($"Unsupported action '{action}'. Use create or delete.");
                }

                // Re-fetch unit from UnitGroup to avoid V21 EngineeringObjectDisposedException on cached proxies
                return GetUnitRelations(softwarePath, unitName);
            });
        }

        // --- O18: Libraries Advanced ---

        public string CheckLibraryUpdates()
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var projLib = CurrentProject.ProjectLibrary;
                var checkM = projLib.GetType().GetMethods().FirstOrDefault(m => m.Name == "UpdateCheck");
                if (checkM == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectLibrary.UpdateCheck not found.");

                var res = checkM.Invoke(projLib, new object?[] { projLib });
                return JsonSerializer.Serialize(new
                {
                    project = CurrentProject.Name,
                    result = res?.ToString() ?? "Checked",
                });
            });
        }

        public string HarmonizeProjectLibrary()
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var projLib = CurrentProject.ProjectLibrary;
                var m = projLib.GetType().GetMethods().FirstOrDefault(x => x.Name == "HarmonizeProject");
                if (m == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectLibrary.HarmonizeProject not found.");

                var ps = m.GetParameters();
                object?[] args = ps.Length == 0 ? Array.Empty<object?>() : new object?[ps.Length];
                for (int i = 0; i < ps.Length; i++)
                {
                    if (ps[i].ParameterType.IsEnum)
                        args[i] = Enum.GetValues(ps[i].ParameterType).GetValue(0);
                }
                m.Invoke(projLib, args);
                return JsonSerializer.Serialize(new { project = CurrentProject.Name, harmonized = true });
            });
        }

        public string CleanUpProjectLibrary(bool deleteUnusedTypes = false)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var projLib = CurrentProject.ProjectLibrary;
                var m = projLib.GetType().GetMethods().FirstOrDefault(x => x.Name == "CleanUpLibrary");
                if (m == null)
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectLibrary.CleanUpLibrary not found.");

                var ps = m.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType.IsEnum)
                {
                    var mode = Enum.Parse(ps[0].ParameterType, deleteUnusedTypes ? "DeleteUnusedTypes" : "DeleteUnusedTypeVersions", ignoreCase: true);
                    m.Invoke(projLib, new[] { mode });
                }
                else
                {
                    m.Invoke(projLib, Array.Empty<object?>());
                }

                return JsonSerializer.Serialize(new { project = CurrentProject.Name, cleanedUp = true, deleteUnusedTypes });
            });
        }

        // --- O19: Multiuser Complete ---

        public string ListMultiuserServers()
        {
            return RunOnSta(() =>
            {
                if (_portal == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
                var servers = TryGetPropertyValue(_portal, "ProjectServers") as IEnumerable;
                var list = new List<object>();
                if (servers != null)
                {
                    foreach (var s in servers)
                    {
                        if (s == null) continue;
                        list.Add(new
                        {
                            name = TryGetPropertyValue(s, "Name")?.ToString(),
                            hostName = TryGetPropertyValue(s, "HostName")?.ToString(),
                            port = TryGetPropertyValue(s, "Port"),
                            protocol = TryGetPropertyValue(s, "Protocol")?.ToString(),
                        });
                    }
                }
                return JsonSerializer.Serialize(new { count = list.Count, servers = list });
            });
        }

        public string OpenMultiuserLocalSession(string localSessionPath)
        {
            return RunOnSta(() =>
            {
                if (_portal == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
                var fi = new FileInfo(Path.GetFullPath(localSessionPath));
                if (!fi.Exists)
                    throw new FileNotFoundException($"LocalSession file not found: {fi.FullName}");

                var localSessions = TryGetPropertyValue(_portal, "LocalSessions")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TiaPortal.LocalSessions unavailable.");
                var openM = localSessions.GetType().GetMethod("Open", new[] { typeof(FileInfo) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "LocalSessions.Open(FileInfo) not found.");

                var session = openM.Invoke(localSessions, new object[] { fi });
                if (TryGetPropertyValue(session, "Project") is ProjectBase pb)
                {
                    _project = pb as Project;
                    _projectOpenedByUs = true;
                }

                return JsonSerializer.Serialize(new
                {
                    localSessionPath = fi.FullName,
                    isUptoDate = session?.GetType().GetMethod("IsUptoDate")?.Invoke(session, null),
                    status = "opened",
                });
            });
        }

        private object ResolveProjectServer(string serverName)
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
            var servers = TryGetPropertyValue(_portal, "ProjectServers") as IEnumerable
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "TiaPortal.ProjectServers unavailable.");
            foreach (var s in servers)
            {
                if (s != null && (string.IsNullOrWhiteSpace(serverName) || string.Equals(TryGetPropertyValue(s, "Name")?.ToString(), serverName, StringComparison.OrdinalIgnoreCase)))
                    return s;
            }
            throw new PortalException(PortalErrorCode.NotFound, $"ProjectServer '{serverName}' not found.");
        }

        private static object ResolveServerProject(object server, string projectName)
        {
            var projects = server.GetType().GetMethod("GetServerProjects", Type.EmptyTypes)?.Invoke(server, null) as IEnumerable
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectServer.GetServerProjects() unavailable.");
            foreach (var p in projects)
            {
                if (p != null && string.Equals(TryGetPropertyValue(p, "Name")?.ToString(), projectName, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            throw new PortalException(PortalErrorCode.NotFound, $"ServerProject '{projectName}' not found on server.");
        }

        public string GetMultiuserLockStatus(string serverName, string serverProjectName)
        {
            return RunOnSta(() =>
            {
                var srv = ResolveProjectServer(serverName);
                var sp = ResolveServerProject(srv, serverProjectName);
                var lockM = srv.GetType().GetMethods().FirstOrDefault(m => m.Name == "GetLockStateProvider" && m.GetParameters().Length == 1)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectServer.GetLockStateProvider not found.");
                var provider = lockM.Invoke(srv, new[] { sp });
                bool? isLocked = provider?.GetType().GetMethod("IsProjectLocked", Type.EmptyTypes)?.Invoke(provider, null) as bool?;
                string? owner = provider?.GetType().GetMethod("GetLockOwner", Type.EmptyTypes)?.Invoke(provider, null)?.ToString();

                return JsonSerializer.Serialize(new { serverName, serverProjectName, isLocked, lockOwner = owner });
            });
        }

        public string CreateMultiuserLocalSession(string serverName, string serverProjectName, string sessionName, string targetDirectory, bool exclusive = false)
        {
            return RunOnSta(() =>
            {
                var srv = ResolveProjectServer(serverName);
                var sp = ResolveServerProject(srv, serverProjectName);
                var dir = new DirectoryInfo(Path.GetFullPath(targetDirectory));
                dir.Create();

                var createM = srv.GetType().GetMethods().FirstOrDefault(m => m.Name == "CreateLocalSession" && m.GetParameters().Length == 4)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectServer.CreateLocalSession(4 args) not found.");
                var modeType = createM.GetParameters()[3].ParameterType;
                object mode = Enum.Parse(modeType, exclusive ? "Exclusive" : "Multiuser", ignoreCase: true);

                var lsInfo = createM.Invoke(srv, new object[] { sp, sessionName, dir, mode });
                return JsonSerializer.Serialize(new
                {
                    serverName,
                    serverProjectName,
                    sessionName,
                    exclusive,
                    projectFile = (TryGetPropertyValue(lsInfo, "ProjectFileInfo") as FileInfo)?.FullName,
                });
            });
        }

        public string DeleteMultiuserLocalSession(string serverName, string serverProjectName, string sessionName, bool dryRun = true)
        {
            return RunOnSta(() =>
            {
                var srv = ResolveProjectServer(serverName);
                var sp = ResolveServerProject(srv, serverProjectName);
                var getSessions = srv.GetType().GetMethods().FirstOrDefault(m => m.Name == "GetLocalSessions" && m.GetParameters().Length == 1)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectServer.GetLocalSessions not found.");
                var sessions = getSessions.Invoke(srv, new[] { sp }) as IEnumerable;
                object? target = null;
                if (sessions != null)
                {
                    foreach (var ls in sessions)
                    {
                        if (ls != null && string.Equals(TryGetPropertyValue(ls, "Name")?.ToString(), sessionName, StringComparison.OrdinalIgnoreCase))
                        {
                            target = ls;
                            break;
                        }
                    }
                }
                if (target == null)
                    throw new PortalException(PortalErrorCode.NotFound, $"LocalSession '{sessionName}' not found for '{serverProjectName}'.");

                if (dryRun)
                    return JsonSerializer.Serialize(new { dryRun = true, serverName, serverProjectName, sessionName, note = "Pass dryRun=false to delete." });

                var delM = srv.GetType().GetMethods().FirstOrDefault(m => m.Name == "DeleteLocalSessionFromServer" && m.GetParameters().Length == 2)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "DeleteLocalSessionFromServer not found.");
                delM.Invoke(srv, new[] { sp, target });
                return JsonSerializer.Serialize(new { dryRun = false, serverName, serverProjectName, sessionName, deleted = true });
            });
        }
    }
}
