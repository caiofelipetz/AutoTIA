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
using Siemens.Engineering.Safety;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.WatchAndForceTables;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        // ── 1. Watch & Force Tables CRUD ─────────────────────────────────────────

        public JsonObject GetPlcWatchTableEntries(string softwarePath, string watchTableName)
        {
            var plc = RequirePlc("GetPlcWatchTableEntries", softwarePath);
            return RunOnSta(() =>
            {
                var wt = FindWatchTableRecursive(plc.WatchAndForceTableGroup, watchTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Watch table '{watchTableName}' not found.");

                var entries = new JsonArray();
                foreach (PlcWatchTableEntry e in wt.Entries)
                {
                    entries.Add(new JsonObject
                    {
                        ["name"] = e.Name ?? "",
                        ["address"] = e.Address ?? "",
                        ["displayFormat"] = e.DisplayFormat.ToString(),
                        ["modifyValue"] = e.ModifyValue ?? "",
                        ["modifyIntention"] = e.ModifyIntention,
                        ["modifyTrigger"] = e.ModifyTrigger.ToString(),
                        ["monitorTrigger"] = e.MonitorTrigger.ToString()
                    });
                }

                return new JsonObject
                {
                    ["watchTable"] = wt.Name,
                    ["isConsistent"] = wt.IsConsistent,
                    ["entryCount"] = entries.Count,
                    ["entries"] = entries
                };
            });
        }

        public JsonObject GetPlcForceTableEntries(string softwarePath, string forceTableName)
        {
            var plc = RequirePlc("GetPlcForceTableEntries", softwarePath);
            return RunOnSta(() =>
            {
                var ft = FindForceTableRecursive(plc.WatchAndForceTableGroup, forceTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Force table '{forceTableName}' not found.");

                var entries = new JsonArray();
                foreach (PlcForceTableEntry e in ft.Entries)
                {
                    entries.Add(new JsonObject
                    {
                        ["name"] = e.Name ?? "",
                        ["address"] = e.Address ?? "",
                        ["displayFormat"] = e.DisplayFormat.ToString(),
                        ["forceValue"] = e.ForceValue ?? "",
                        ["forceIntention"] = e.ForceIntention,
                        ["monitorTrigger"] = e.MonitorTrigger.ToString()
                    });
                }

                return new JsonObject
                {
                    ["forceTable"] = ft.Name,
                    ["isConsistent"] = ft.IsConsistent,
                    ["entryCount"] = entries.Count,
                    ["entries"] = entries
                };
            });
        }

        public JsonObject AddPlcWatchTableEntries(string softwarePath, string watchTableName, string entriesJson)
        {
            var parsed = JsonNode.Parse(string.IsNullOrWhiteSpace(entriesJson) ? "[]" : entriesJson)?.AsArray()
                ?? throw new PortalException(PortalErrorCode.InvalidArgument, "entriesJson must be a JSON array of {name?, address?, displayFormat?, modifyValue?}.");
            if (parsed.Count == 0)
                throw new PortalException(PortalErrorCode.InvalidArgument, "entriesJson cannot be empty.");

            var plc = RequirePlc("AddPlcWatchTableEntries", softwarePath);
            string tempXml = Path.Combine(Path.GetTempPath(), $"autotia_wt_{Guid.NewGuid():N}.xml");

            try
            {
                return RunOnSta(() =>
                {
                    var wt = FindWatchTableRecursive(plc.WatchAndForceTableGroup, watchTableName)
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"Watch table '{watchTableName}' not found.");

                    var parentGroup = (wt.Parent as PlcWatchAndForceTableGroup) ?? plc.WatchAndForceTableGroup;
                    wt.Export(new FileInfo(tempXml), ExportOptions.WithDefaults);

                    var doc = new XmlDocument { XmlResolver = null };
                    doc.Load(tempXml);

                    var wtNode = doc.SelectSingleNode("//*[local-name()='SW.WatchAndForceTables.PlcWatchTable']")
                        ?? throw new PortalException(PortalErrorCode.ExportFailed, "Exported WatchTable XML missing root node.");
                    var objList = wtNode["ObjectList"];
                    if (objList == null)
                    {
                        objList = doc.CreateElement("ObjectList");
                        wtNode.AppendChild(objList);
                    }

                    int nextId = 100;
                    foreach (XmlElement existing in doc.GetElementsByTagName("SW.WatchAndForceTables.PlcWatchTableEntry").OfType<XmlElement>())
                    {
                        if (int.TryParse(existing.GetAttribute("ID"), NumberStylesHexOrDec(), null, out int id) && id >= nextId)
                            nextId = id + 1;
                    }

                    int added = 0;
                    foreach (var node in parsed)
                    {
                        var o = node?.AsObject();
                        if (o == null) continue;
                        string name = o["name"]?.GetValue<string>() ?? "";
                        string addr = o["address"]?.GetValue<string>() ?? "";
                        string fmt = o["displayFormat"]?.GetValue<string>() ?? "Automatic";
                        string modVal = o["modifyValue"]?.GetValue<string>() ?? "";
                        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(addr)) continue;

                        var entryEl = doc.CreateElement("SW.WatchAndForceTables.PlcWatchTableEntry");
                        entryEl.SetAttribute("ID", nextId++.ToString("X"));
                        entryEl.SetAttribute("CompositionName", "Entries");

                        var attrList = doc.CreateElement("AttributeList");
                        AppendTextChild(doc, attrList, "Address", addr);
                        AppendTextChild(doc, attrList, "DisplayFormat", fmt);
                        if (!string.IsNullOrEmpty(modVal))
                            AppendTextChild(doc, attrList, "ModifyValue", modVal);
                        AppendTextChild(doc, attrList, "Name", name);
                        entryEl.AppendChild(attrList);
                        objList.AppendChild(entryEl);
                        added++;
                    }

                    doc.Save(tempXml);
                    parentGroup.WatchTables.Import(new FileInfo(tempXml), ImportOptions.Override);

                    return new JsonObject
                    {
                        ["watchTable"] = wt.Name,
                        ["added"] = added
                    };
                });
            }
            finally
            {
                try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
            }
        }

        public JsonObject RemovePlcWatchTableEntries(string softwarePath, string watchTableName, string[] namesOrAddresses)
        {
            if (namesOrAddresses == null || namesOrAddresses.Length == 0)
                throw new PortalException(PortalErrorCode.InvalidArgument, "namesOrAddresses cannot be empty.");

            var targets = new HashSet<string>(namesOrAddresses.Where(x => !string.IsNullOrWhiteSpace(x)), StringComparer.OrdinalIgnoreCase);
            var plc = RequirePlc("RemovePlcWatchTableEntries", softwarePath);

            return RunOnSta(() =>
            {
                var wt = FindWatchTableRecursive(plc.WatchAndForceTableGroup, watchTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Watch table '{watchTableName}' not found.");

                var toDelete = new List<PlcWatchTableEntry>();
                foreach (PlcWatchTableEntry e in wt.Entries)
                {
                    if (targets.Contains(e.Name ?? "") || targets.Contains(e.Address ?? ""))
                        toDelete.Add(e);
                }
                foreach (var e in toDelete) e.Delete();

                return new JsonObject
                {
                    ["watchTable"] = wt.Name,
                    ["removed"] = toDelete.Count,
                    ["remaining"] = wt.Entries.Count
                };
            });
        }

        public JsonObject ClearPlcWatchTableEntries(string softwarePath, string watchTableName)
        {
            var plc = RequirePlc("ClearPlcWatchTableEntries", softwarePath);
            return RunOnSta(() =>
            {
                var wt = FindWatchTableRecursive(plc.WatchAndForceTableGroup, watchTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Watch table '{watchTableName}' not found.");

                var all = wt.Entries.Cast<PlcWatchTableEntry>().ToList();
                foreach (var e in all) e.Delete();
                return new JsonObject { ["watchTable"] = wt.Name, ["cleared"] = all.Count };
            });
        }

        private static System.Globalization.NumberStyles NumberStylesHexOrDec() => System.Globalization.NumberStyles.HexNumber;

        private static void AppendTextChild(XmlDocument doc, XmlElement parent, string name, string value)
        {
            var el = doc.CreateElement(name);
            el.InnerText = value ?? "";
            parent.AppendChild(el);
        }

        private static PlcWatchTable? FindWatchTableRecursive(PlcWatchAndForceTableGroup group, string nameOrPath)
        {
            var segs = (nameOrPath ?? "").Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length == 0) return null;
            if (segs.Length > 1)
            {
                PlcWatchAndForceTableGroup cur = group;
                for (int i = 0; i < segs.Length - 1; i++)
                {
                    var next = cur.Groups.Find(segs[i]);
                    if (next == null) return null;
                    cur = next;
                }
                return cur.WatchTables.Find(segs[segs.Length - 1]);
            }

            var direct = group.WatchTables.Find(segs[0]);
            if (direct != null) return direct;
            foreach (PlcWatchAndForceTableUserGroup sub in group.Groups)
            {
                var found = FindWatchTableRecursive(sub, segs[0]);
                if (found != null) return found;
            }
            return null;
        }

        private static PlcForceTable? FindForceTableRecursive(PlcWatchAndForceTableGroup group, string nameOrPath)
        {
            var segs = (nameOrPath ?? "").Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length == 0) return null;
            if (segs.Length > 1)
            {
                PlcWatchAndForceTableGroup cur = group;
                for (int i = 0; i < segs.Length - 1; i++)
                {
                    var next = cur.Groups.Find(segs[i]);
                    if (next == null) return null;
                    cur = next;
                }
                return cur.ForceTables.Find(segs[segs.Length - 1]);
            }

            var direct = group.ForceTables.Find(segs[0]);
            if (direct != null) return direct;
            foreach (PlcWatchAndForceTableUserGroup sub in group.Groups)
            {
                var found = FindForceTableRecursive(sub, segs[0]);
                if (found != null) return found;
            }
            return null;
        }

        // ── 2. Tag Table & Tag Granular Rename / Update ──────────────────────────

        public JsonObject RenamePlcTagTable(string softwarePath, string tagTableName, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "newName is required.");

            var plc = RequirePlc("RenamePlcTagTable", softwarePath);
            return RunOnSta(() =>
            {
                var table = FindPlcTagTable(plc.TagTableGroup, tagTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tagTableName}' not found.");
                string oldName = table.Name;
                table.SetAttribute("Name", newName);
                return new JsonObject { ["oldName"] = oldName, ["newName"] = table.Name };
            });
        }

        public JsonObject UpdatePlcTag(
            string softwarePath, string tagTableName, string tagName,
            string? dataType = null, string? logicalAddress = null,
            bool? externalAccessible = null, bool? externalVisible = null, bool? externalWritable = null)
        {
            var plc = RequirePlc("UpdatePlcTag", softwarePath);
            return RunOnSta(() =>
            {
                var table = FindPlcTagTable(plc.TagTableGroup, tagTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tagTableName}' not found.");
                var tag = table.Tags.Find(tagName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag '{tagName}' not found in '{table.Name}'.");

                if (!string.IsNullOrWhiteSpace(dataType)) tag.DataTypeName = dataType!;
                if (logicalAddress != null) tag.LogicalAddress = logicalAddress;
                if (externalAccessible.HasValue) tag.ExternalAccessible = externalAccessible.Value;
                if (externalVisible.HasValue) tag.ExternalVisible = externalVisible.Value;
                if (externalWritable.HasValue) tag.ExternalWritable = externalWritable.Value;

                return new JsonObject
                {
                    ["tagTable"] = table.Name,
                    ["name"] = tag.Name,
                    ["dataType"] = tag.DataTypeName,
                    ["logicalAddress"] = tag.LogicalAddress,
                    ["externalAccessible"] = tag.ExternalAccessible,
                    ["externalVisible"] = tag.ExternalVisible,
                    ["externalWritable"] = tag.ExternalWritable
                };
            });
        }

        public JsonObject RenamePlcTag(string softwarePath, string tagTableName, string oldName, string newName)
        {
            if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "oldName and newName are required.");

            var plc = RequirePlc("RenamePlcTag", softwarePath);
            return RunOnSta(() =>
            {
                var table = FindPlcTagTable(plc.TagTableGroup, tagTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tagTableName}' not found.");
                var oldTag = table.Tags.Find(oldName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag '{oldName}' not found in '{table.Name}'.");

                if (table.Tags.Find(newName) != null)
                    throw new PortalException(PortalErrorCode.InvalidState, $"Tag '{newName}' already exists in '{table.Name}'.");

                string dt = oldTag.DataTypeName;
                string addr = oldTag.LogicalAddress;
                bool acc = oldTag.ExternalAccessible;
                bool vis = oldTag.ExternalVisible;
                bool wrt = oldTag.ExternalWritable;

                oldTag.Delete();
                var created = !string.IsNullOrWhiteSpace(addr)
                    ? table.Tags.Create(newName, dt, addr)
                    : table.Tags.Create(newName);
                if (string.IsNullOrWhiteSpace(addr)) created.DataTypeName = dt;
                created.ExternalAccessible = acc;
                created.ExternalVisible = vis;
                created.ExternalWritable = wrt;

                return new JsonObject
                {
                    ["tagTable"] = table.Name,
                    ["oldName"] = oldName,
                    ["newName"] = created.Name,
                    ["dataType"] = created.DataTypeName,
                    ["logicalAddress"] = created.LogicalAddress
                };
            });
        }

        // ── 3. Global Libraries ──────────────────────────────────────────────────

        public JsonObject ListGlobalLibraries()
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");

            return RunOnSta(() =>
            {
                var openArr = new JsonArray();
                foreach (GlobalLibrary lib in _portal.GlobalLibraries)
                {
                    openArr.Add(new JsonObject
                    {
                        ["name"] = lib.Name ?? "",
                        ["path"] = lib.Path?.FullName ?? "",
                        ["isReadOnly"] = lib.IsReadOnly,
                        ["isModified"] = lib is UserGlobalLibrary ug && ug.IsModified
                    });
                }

                var regArr = new JsonArray();
                foreach (GlobalLibraryInfo info in _portal.GlobalLibraries.GetGlobalLibraryInfos())
                {
                    regArr.Add(new JsonObject
                    {
                        ["name"] = info.Name ?? "",
                        ["path"] = info.Path?.FullName ?? ""
                    });
                }

                return new JsonObject
                {
                    ["openLibraries"] = openArr,
                    ["registeredLibraries"] = regArr
                };
            });
        }

        public JsonObject OpenGlobalLibrary(string path, bool upgradeIfNeeded = false)
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
            if (!File.Exists(path))
                throw new PortalException(PortalErrorCode.NotFound, $"Global library '{path}' not found.");

            return RunOnSta(() =>
            {
                var fi = new FileInfo(path);
                GlobalLibrary lib = upgradeIfNeeded
                    ? _portal.GlobalLibraries.OpenWithUpgrade(fi)
                    : _portal.GlobalLibraries.Open(fi, OpenMode.ReadWrite);
                return new JsonObject { ["name"] = lib.Name, ["path"] = lib.Path?.FullName ?? path, ["isReadOnly"] = lib.IsReadOnly };
            });
        }

        public JsonObject CreateGlobalLibrary(string directoryPath, string name)
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
            if (string.IsNullOrWhiteSpace(directoryPath) || string.IsNullOrWhiteSpace(name))
                throw new PortalException(PortalErrorCode.InvalidArgument, "directoryPath and name are required.");

            return RunOnSta(() =>
            {
                Directory.CreateDirectory(directoryPath);
                var lib = _portal.GlobalLibraries.Create<UserGlobalLibrary>(new DirectoryInfo(directoryPath), name);
                return new JsonObject { ["name"] = lib.Name, ["path"] = lib.Path?.FullName ?? "" };
            });
        }

        public JsonObject SaveGlobalLibrary(string name)
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");

            return RunOnSta(() =>
            {
                var lib = _portal.GlobalLibraries.OfType<UserGlobalLibrary>()
                    .FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Writable global library '{name}' not found among open libraries.");
                lib.Save();
                return new JsonObject { ["name"] = lib.Name, ["saved"] = true };
            });
        }

        public JsonObject CloseGlobalLibrary(string name)
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");

            return RunOnSta(() =>
            {
                var lib = _portal.GlobalLibraries.OfType<UserGlobalLibrary>()
                    .FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Closable global library '{name}' not found among open libraries.");
                lib.Close();
                return new JsonObject { ["name"] = name, ["closed"] = true };
            });
        }

        // ── 4. Safety Runtime Groups ─────────────────────────────────────────────

        public JsonObject CreateSafetyRuntimeGroup(string softwarePath, string groupName)
        {
            if (string.IsNullOrWhiteSpace(groupName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "groupName is required.");

            var plc = RequirePlc("CreateSafetyRuntimeGroup", softwarePath);
            return RunOnSta(() =>
            {
                var safetyAdmin = plc.GetService<SafetyAdministration>()
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"SafetyAdministration is not available on '{softwarePath}' (not an F-CPU or Safety not installed).");

                var existing = safetyAdmin.RuntimeGroups.Find(groupName);
                var grp = existing ?? safetyAdmin.RuntimeGroups.Create(groupName);
                return new JsonObject { ["groupName"] = grp.GetAttribute("Name")?.ToString() ?? groupName, ["alreadyExisted"] = existing != null };
            });
        }

        public JsonObject DeleteSafetyRuntimeGroup(string softwarePath, string groupName)
        {
            if (string.IsNullOrWhiteSpace(groupName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "groupName is required.");

            var plc = RequirePlc("DeleteSafetyRuntimeGroup", softwarePath);
            return RunOnSta(() =>
            {
                var safetyAdmin = plc.GetService<SafetyAdministration>()
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"SafetyAdministration is not available on '{softwarePath}'.");

                var grp = safetyAdmin.RuntimeGroups.Find(groupName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Safety runtime group '{groupName}' not found.");
                grp.Delete();
                return new JsonObject { ["groupName"] = groupName, ["deleted"] = true };
            });
        }
    }
}
