/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using Siemens.Engineering;
using Siemens.Engineering.Cax;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Tags;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        // =====================================================================
        // T08: CAx AML Import, .zapXX Retrieve, Project Library Operations
        // =====================================================================

        public string ImportDeviceConfigurationAml(string amlPath, string logPath = "")
        {
            if (_project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");
            if (string.IsNullOrWhiteSpace(amlPath) || !File.Exists(amlPath))
                throw new PortalException(PortalErrorCode.NotFound, $"AML file not found: '{amlPath}'.");

            var cax = _project.GetService<CaxProvider>()
                ?? throw new PortalException(PortalErrorCode.InvalidState, "CAx/AML service is not available for this project.");

            var effectiveLog = string.IsNullOrWhiteSpace(logPath)
                ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(amlPath)) ?? Path.GetTempPath(), Path.GetFileNameWithoutExtension(amlPath) + ".cax-import.log")
                : logPath;
            var logDir = Path.GetDirectoryName(effectiveLog);
            if (!string.IsNullOrEmpty(logDir)) Directory.CreateDirectory(logDir);

            // CaxProvider.Import(FileInfo importFile, FileInfo logFile) or Import(FileInfo, FileInfo, ImportOptions)
            var importMethod = typeof(CaxProvider).GetMethods()
                .FirstOrDefault(m => m.Name == "Import" && m.GetParameters().Length >= 2 && m.GetParameters()[0].ParameterType == typeof(FileInfo))
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "CaxProvider.Import(FileInfo, ...) is not available in this TIA version.");

            var ps = importMethod.GetParameters();
            object? result = ps.Length == 2
                ? importMethod.Invoke(cax, new object?[] { new FileInfo(amlPath), new FileInfo(effectiveLog) })
                : importMethod.Invoke(cax, new object?[] { new FileInfo(amlPath), new FileInfo(effectiveLog), Enum.ToObject(ps[2].ParameterType, 0) });

            var state = result?.GetType().GetProperty("State")?.GetValue(result)?.ToString() ?? "Unknown";
            var errCount = Convert.ToInt32(result?.GetType().GetProperty("ErrorCount")?.GetValue(result) ?? 0);
            var warnCount = Convert.ToInt32(result?.GetType().GetProperty("WarningCount")?.GetValue(result) ?? 0);
            var msgs = result?.GetType().GetProperty("Messages")?.GetValue(result) is IEnumerable mEnum
                ? FlattenTransferMessages(mEnum.OfType<TransferResultMessage>())
                : new List<string>();

            return JsonSerializer.Serialize(new
            {
                amlPath,
                logPath = effectiveLog,
                state,
                errorCount = errCount,
                warningCount = warnCount,
                messages = msgs
            });
        }

        public string RetrieveProjectArchive(string archivePath, string targetDirectory, bool openRetrieved = true)
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
            if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
                throw new PortalException(PortalErrorCode.NotFound, $"Archive not found: '{archivePath}'.");
            if (string.IsNullOrWhiteSpace(targetDirectory))
                throw new PortalException(PortalErrorCode.InvalidParams, "targetDirectory is required.");

            Directory.CreateDirectory(targetDirectory);
            var projectsProp = _portal.GetType().GetProperty("Projects")?.GetValue(_portal)
                ?? throw new PortalException(PortalErrorCode.InvalidState, "Portal.Projects is not available.");

            var retrieveMethod = projectsProp.GetType().GetMethods()
                .FirstOrDefault(m => m.Name == "Retrieve" && m.GetParameters().Length >= 2)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Projects.Retrieve is not available in this TIA version.");

            var ps = retrieveMethod.GetParameters();
            object? retrievedProject = ps.Length switch
            {
                2 => retrieveMethod.Invoke(projectsProp, new object?[] { new FileInfo(archivePath), new DirectoryInfo(targetDirectory) }),
                3 => retrieveMethod.Invoke(projectsProp, new object?[] { new FileInfo(archivePath), new DirectoryInfo(targetDirectory), null }),
                _ => throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Unsupported Projects.Retrieve signature.")
            };

            if (openRetrieved && retrievedProject is Project proj)
                _project = proj;

            var projName = retrievedProject?.GetType().GetProperty("Name")?.GetValue(retrievedProject)?.ToString();
            var projPath = retrievedProject?.GetType().GetProperty("Path")?.GetValue(retrievedProject)?.ToString();
            return JsonSerializer.Serialize(new { archivePath, targetDirectory, projectName = projName, projectPath = projPath, status = "retrieved" });
        }

        public string ListProjectLibraryTypes()
        {
            if (_project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");

            var lib = _project.GetType().GetProperty("ProjectLibrary")?.GetValue(_project)
                ?? throw new PortalException(PortalErrorCode.InvalidState, "ProjectLibrary is not available.");

            var items = new List<object>();
            var typeFolder = lib.GetType().GetProperty("TypeFolder")?.GetValue(lib);
            CollectLibraryTypes(typeFolder, "", items);
            return JsonSerializer.Serialize(new { count = items.Count, types = items });
        }

        private static void CollectLibraryTypes(object? folder, string prefix, List<object> acc)
        {
            if (folder == null) return;
            var types = folder.GetType().GetProperty("Types")?.GetValue(folder) as IEnumerable;
            if (types != null)
            {
                foreach (var t in types)
                {
                    var name = t.GetType().GetProperty("Name")?.GetValue(t)?.ToString() ?? "";
                    var guid = t.GetType().GetProperty("Guid")?.GetValue(t)?.ToString() ?? "";
                    var versions = t.GetType().GetProperty("Versions")?.GetValue(t) as IEnumerable;
                    int verCount = versions?.Cast<object>().Count() ?? 0;
                    acc.Add(new { path = string.IsNullOrEmpty(prefix) ? name : $"{prefix}/{name}", name, guid, versionCount = verCount });
                }
            }

            var subFolders = folder.GetType().GetProperty("Folders")?.GetValue(folder) as IEnumerable;
            if (subFolders != null)
            {
                foreach (var sf in subFolders)
                {
                    var sfName = sf.GetType().GetProperty("Name")?.GetValue(sf)?.ToString() ?? "";
                    CollectLibraryTypes(sf, string.IsNullOrEmpty(prefix) ? sfName : $"{prefix}/{sfName}", acc);
                }
            }
        }

        public string UpdateProjectLibraryInstances()
        {
            if (_project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");
            var lib = _project.GetType().GetProperty("ProjectLibrary")?.GetValue(_project)
                ?? throw new PortalException(PortalErrorCode.InvalidState, "ProjectLibrary is not available.");

            var updateMethod = lib.GetType().GetMethods().FirstOrDefault(m => m.Name == "UpdateLibrary");
            if (updateMethod == null)
                throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProjectLibrary.UpdateLibrary is not available in this TIA version.");

            var ps = updateMethod.GetParameters();
            var args = ps.Select(p => p.HasDefaultValue ? p.DefaultValue : (p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)).ToArray();
            updateMethod.Invoke(lib, args);
            return JsonSerializer.Serialize(new { action = "UpdateLibrary", status = "ok" });
        }

        // =====================================================================
        // T09: PLC Certificates, Master Secret, Safety Edit, UMAC CRUD
        // =====================================================================

        public string ListPlcCertificates(string devicePath)
        {
            var device = GetDevice(devicePath)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");
            var items = new List<object>();
            var sec = TryGetPropertyValue(device, "Security") ?? TryGetServiceByTypeName(device, "Siemens.Engineering.HW.Features.Security");
            _ = sec;
            foreach (var devItem in WalkDeviceItems(device.DeviceItems))
            {
                var cm = TryGetServiceByTypeName(devItem, "Siemens.Engineering.Security.CertificateManager")
                      ?? TryGetServiceByTypeName(devItem, "Siemens.Engineering.HW.Features.CertificateManager");
                if (cm == null) continue;
                var certs = TryGetPropertyValue(cm, "Certificates") as IEnumerable;
                if (certs == null) continue;
                foreach (var c in certs)
                {
                    items.Add(new
                    {
                        subject = TryGetPropertyValue(c, "Subject")?.ToString(),
                        issuer = TryGetPropertyValue(c, "Issuer")?.ToString(),
                        thumbprint = TryGetPropertyValue(c, "Thumbprint")?.ToString(),
                        validFrom = TryGetPropertyValue(c, "ValidFrom")?.ToString(),
                        validTo = TryGetPropertyValue(c, "ValidTo")?.ToString()
                    });
                }
            }
            return JsonSerializer.Serialize(new { devicePath, count = items.Count, certificates = items });
        }

        public string CreateProjectUser(string userName, string password, string roleName = "")
        {
            if (_project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");
            var um = _project.GetType().GetProperty("UserManagement")?.GetValue(_project)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.UserManagement (UMAC) is not available in this TIA version.");

            var users = um.GetType().GetProperty("Users")?.GetValue(um)
                ?? throw new PortalException(PortalErrorCode.InvalidState, "UserManagement.Users not found.");

            var createM = users.GetType().GetMethods().FirstOrDefault(m => m.Name == "Create" && m.GetParameters().Length >= 1)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Users.Create is not supported.");

            var ps = createM.GetParameters();
            object? user = ps.Length switch
            {
                1 => createM.Invoke(users, new object?[] { userName }),
                2 => createM.Invoke(users, new object?[] { userName, password }),
                _ => throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Unsupported Users.Create signature.")
            };

            if (ps.Length == 1 && user != null && !string.IsNullOrEmpty(password))
            {
                var setPwd = user.GetType().GetMethods().FirstOrDefault(m => m.Name == "SetPassword");
                setPwd?.Invoke(user, new object?[] { password });
            }

            bool roleAssigned = false;
            if (!string.IsNullOrWhiteSpace(roleName) && user != null)
            {
                var roles = um.GetType().GetProperty("Roles")?.GetValue(um) as IEnumerable;
                var targetRole = roles?.Cast<object>().FirstOrDefault(r => string.Equals(r.GetType().GetProperty("Name")?.GetValue(r)?.ToString(), roleName, StringComparison.OrdinalIgnoreCase));
                if (targetRole != null)
                {
                    var assignedRoles = user.GetType().GetProperty("AssignedRoles")?.GetValue(user);
                    var addM = assignedRoles?.GetType().GetMethods().FirstOrDefault(m => m.Name == "Add" || m.Name == "Assign");
                    if (addM != null)
                    {
                        addM.Invoke(assignedRoles, new[] { targetRole });
                        roleAssigned = true;
                    }
                }
            }

            return JsonSerializer.Serialize(new { userName, roleName, roleAssigned, status = "created" });
        }

        public string RemoveProjectUser(string userName)
        {
            if (_project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");
            var um = _project.GetType().GetProperty("UserManagement")?.GetValue(_project)
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.UserManagement (UMAC) is not available.");
            var users = um.GetType().GetProperty("Users")?.GetValue(um) as IEnumerable;
            var target = users?.Cast<object>().FirstOrDefault(u => string.Equals(u.GetType().GetProperty("Name")?.GetValue(u)?.ToString(), userName, StringComparison.OrdinalIgnoreCase))
                ?? throw new PortalException(PortalErrorCode.NotFound, $"User '{userName}' not found.");
            var delM = target.GetType().GetMethod("Delete")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "User.Delete is not supported.");
            delM.Invoke(target, null);
            return JsonSerializer.Serialize(new { userName, status = "deleted" });
        }

        // =====================================================================
        // T10: Tag Tables / Tags / User Constants CRUD & Multiuser (.als)
        // CreatePlcTagTable is defined in Portal.EverydayEdit.cs
        // =====================================================================

        public string DeletePlcTagTable(string softwarePath, string tableName, string groupPath = "")
        {
            var plc = GetPlcSoftware(softwarePath);
            var group = ResolveTagTableGroup(plc.TagTableGroup, groupPath);
            var table = group.TagTables.Find(tableName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tableName}' not found.");
            table.Delete();
            return JsonSerializer.Serialize(new { softwarePath, tableName, status = "deleted" });
        }

        public string UpsertPlcTag(string softwarePath, string tableName, string tagName, string dataTypeName, string logicalAddress, string comment = "", string groupPath = "")
        {
            var plc = GetPlcSoftware(softwarePath);
            var group = ResolveTagTableGroup(plc.TagTableGroup, groupPath);
            var table = group.TagTables.Find(tableName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tableName}' not found.");

            var existing = table.Tags.Find(tagName);
            if (existing == null)
            {
                var created = table.Tags.Create(tagName, dataTypeName, logicalAddress);
                if (!string.IsNullOrEmpty(comment))
                    TrySetMultilingualComment(created, comment);
                return JsonSerializer.Serialize(new { tableName, tagName = created.Name, dataTypeName, logicalAddress, action = "created" });
            }

            existing.DataTypeName = dataTypeName;
            existing.LogicalAddress = logicalAddress;
            if (!string.IsNullOrEmpty(comment))
                TrySetMultilingualComment(existing, comment);
            return JsonSerializer.Serialize(new { tableName, tagName = existing.Name, dataTypeName, logicalAddress, action = "updated" });
        }

        public string DeletePlcTag(string softwarePath, string tableName, string tagName, string groupPath = "")
        {
            var plc = GetPlcSoftware(softwarePath);
            var group = ResolveTagTableGroup(plc.TagTableGroup, groupPath);
            var table = group.TagTables.Find(tableName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tableName}' not found.");
            var tag = table.Tags.Find(tagName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag '{tagName}' not found in '{tableName}'.");
            tag.Delete();
            return JsonSerializer.Serialize(new { tableName, tagName, status = "deleted" });
        }

        public string UpsertPlcUserConstant(string softwarePath, string tableName, string constantName, string dataTypeName, string value, string groupPath = "")
        {
            var plc = GetPlcSoftware(softwarePath);
            var group = ResolveTagTableGroup(plc.TagTableGroup, groupPath);
            var table = group.TagTables.Find(tableName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tableName}' not found.");

            var existing = table.UserConstants.Find(constantName);
            if (existing == null)
            {
                var created = table.UserConstants.Create(constantName, dataTypeName, value);
                return JsonSerializer.Serialize(new { tableName, constantName = created.Name, dataTypeName, value, action = "created" });
            }

            existing.DataTypeName = dataTypeName;
            existing.Value = value;
            return JsonSerializer.Serialize(new { tableName, constantName = existing.Name, dataTypeName, value, action = "updated" });
        }

        public string DeletePlcUserConstant(string softwarePath, string tableName, string constantName, string groupPath = "")
        {
            var plc = GetPlcSoftware(softwarePath);
            var group = ResolveTagTableGroup(plc.TagTableGroup, groupPath);
            var table = group.TagTables.Find(tableName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tableName}' not found.");
            var c = table.UserConstants.Find(constantName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"User constant '{constantName}' not found in '{tableName}'.");
            c.Delete();
            return JsonSerializer.Serialize(new { tableName, constantName, status = "deleted" });
        }

        public string ListWatchAndForceTables(string softwarePath)
        {
            var plc = GetPlcSoftware(softwarePath);
            var wfg = TryGetPropertyValue(plc, "WatchAndForceTableGroup");
            var watchTables = new List<string>();
            var forceTables = new List<string>();
            if (wfg != null)
                CollectWatchForceTables(wfg, "", watchTables, forceTables);

            return JsonSerializer.Serialize(new { softwarePath, watchTables, forceTables });
        }

        private static void CollectWatchForceTables(object group, string prefix, List<string> watchTables, List<string> forceTables)
        {
            if (TryGetPropertyValue(group, "WatchTables") is IEnumerable wt)
                foreach (var item in wt)
                {
                    var name = TryGetPropertyValue(item, "Name")?.ToString() ?? "";
                    watchTables.Add(string.IsNullOrEmpty(prefix) ? name : $"{prefix}/{name}");
                }
            if (TryGetPropertyValue(group, "ForceTables") is IEnumerable ft)
                foreach (var item in ft)
                {
                    var name = TryGetPropertyValue(item, "Name")?.ToString() ?? "";
                    forceTables.Add(string.IsNullOrEmpty(prefix) ? name : $"{prefix}/{name}");
                }
            if (TryGetPropertyValue(group, "Groups") is IEnumerable gs)
                foreach (var g in gs)
                {
                    var gName = TryGetPropertyValue(g, "Name")?.ToString() ?? "";
                    CollectWatchForceTables(g, string.IsNullOrEmpty(prefix) ? gName : $"{prefix}/{gName}", watchTables, forceTables);
                }
        }

        public string GetMultiuserSessionInfo(bool commitChanges = false, string commitComment = "")
        {
            if (_project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");

            // Multiuser LocalSession lives on Portal.LocalSessions or Project.GetService<MultiuserLocalSession>()
            var localSessions = _portal == null ? null : TryGetPropertyValue(_portal, "LocalSessions") as IEnumerable;
            object? activeSession = null;
            if (localSessions != null)
            {
                foreach (var s in localSessions)
                {
                    var sp = TryGetPropertyValue(s, "Project");
                    if (ReferenceEquals(sp, _project)) { activeSession = s; break; }
                }
            }

            if (activeSession == null)
                return JsonSerializer.Serialize(new { isMultiuserLocalSession = false, message = "Current project is not a Multiuser LocalSession (.als)." });

            var isUpToDate = activeSession.GetType().GetMethod("IsUptoDate")?.Invoke(activeSession, null);
            var marked = new List<string>();
            if (TryGetPropertyValue(activeSession, "MarkedObjects") is IEnumerable mo)
                foreach (var item in mo) marked.Add(TryGetPropertyValue(item, "Name")?.ToString() ?? item.ToString() ?? "");

            bool committed = false;
            if (commitChanges)
            {
                var commitM = activeSession.GetType().GetMethods().FirstOrDefault(m => m.Name == "CommitToServer");
                if (commitM != null)
                {
                    var ps = commitM.GetParameters();
                    if (ps.Length == 0) commitM.Invoke(activeSession, null);
                    else if (ps.Length == 1) commitM.Invoke(activeSession, new object?[] { commitComment });
                    committed = true;
                }
            }

            return JsonSerializer.Serialize(new
            {
                isMultiuserLocalSession = true,
                isUpToDate,
                markedObjects = marked,
                committed
            });
        }

        private static PlcTagTableGroup ResolveTagTableGroup(PlcTagTableGroup root, string groupPath)
        {
            if (string.IsNullOrWhiteSpace(groupPath)) return root;
            var current = root;
            foreach (var seg in groupPath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                current = current.Groups.Find(seg)
                    ?? current.Groups.Create(seg);
            }
            return current;
        }

        private static void TrySetMultilingualComment(object target, string comment)
        {
            try
            {
                var c = TryGetPropertyValue(target, "Comment");
                var items = TryGetPropertyValue(c, "Items") as IEnumerable;
                if (items == null) return;
                foreach (var item in items)
                {
                    item.GetType().GetProperty("Text")?.SetValue(item, comment);
                    return;
                }
            }
            catch { }
        }
    }
}
