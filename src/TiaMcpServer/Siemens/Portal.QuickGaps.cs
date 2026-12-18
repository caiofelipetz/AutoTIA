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
using Siemens.Engineering.Connection;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.Online;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.WatchAndForceTables;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        // ── 1. Siemens Diagnostics ErrorReports.xml ──────────────────────────────

        public JsonObject ListTiaErrorReports(int maxReports = 30)
        {
            if (maxReports < 1 || maxReports > 500) maxReports = 30;

            string baseDiag = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Siemens", "Automation");

            var reports = new List<(DateTime SortTime, JsonObject Obj)>();
            if (Directory.Exists(baseDiag))
            {
                foreach (var portalDir in Directory.GetDirectories(baseDiag, "Portal V*"))
                {
                    string diagDir = Path.Combine(portalDir, "Diagnostics");
                    if (!Directory.Exists(diagDir)) continue;

                    string tiaVer = Path.GetFileName(portalDir);
                    foreach (var logbookFile in Directory.EnumerateFiles(diagDir, "ErrorReports.xml", SearchOption.AllDirectories))
                    {
                        try
                        {
                            var doc = XDocument.Load(logbookFile);
                            foreach (var entry in doc.Descendants().Where(e => e.Name.LocalName == "Entry"))
                            {
                                var rep = entry.Elements().FirstOrDefault(e => e.Name.LocalName == "Report");
                                var prod = entry.Elements().FirstOrDefault(e => e.Name.LocalName == "Product");
                                if (rep == null) continue;

                                string utc = (string?)rep.Attribute("DateTimeUTC") ?? (string?)rep.Attribute("DateTimeLocal") ?? "";
                                DateTime.TryParse(utc, out var parsed);
                                string fileName = (string?)rep.Attribute("FileName") ?? "";
                                string folder = (string?)rep.Attribute("FolderPath") ?? "";

                                reports.Add((parsed, new JsonObject
                                {
                                    ["tiaVersion"] = tiaVer,
                                    ["reportId"] = (string?)rep.Attribute("ReportID") ?? "",
                                    ["reason"] = (string?)rep.Attribute("Reason") ?? "",
                                    ["version"] = (string?)rep.Attribute("Version") ?? "",
                                    ["build"] = (string?)prod?.Attribute("Version") ?? "",
                                    ["dateTimeUtc"] = utc,
                                    ["fileName"] = fileName,
                                    ["folderPath"] = folder
                                }));
                            }
                        }
                        catch
                        {
                            // Ignore malformed or locked logbook files
                        }
                    }
                }
            }

            var ordered = reports
                .OrderByDescending(r => r.SortTime)
                .Take(maxReports)
                .Select(r => r.Obj)
                .ToList();

            var arr = new JsonArray();
            foreach (var item in ordered) arr.Add(item);

            return new JsonObject
            {
                ["count"] = arr.Count,
                ["reports"] = arr
            };
        }

        public JsonObject GetTiaErrorReport(string reportPathOrId)
        {
            if (string.IsNullOrWhiteSpace(reportPathOrId))
                throw new PortalException(PortalErrorCode.InvalidArgument, "reportPathOrId is required.");

            string? targetFile = File.Exists(reportPathOrId) ? reportPathOrId : null;
            if (targetFile == null)
            {
                var list = ListTiaErrorReports(200)["reports"] as JsonArray;
                if (list != null)
                {
                    foreach (JsonObject? item in list)
                    {
                        if (item == null) continue;
                        string id = item["reportId"]?.GetValue<string>() ?? "";
                        string fn = item["fileName"]?.GetValue<string>() ?? "";
                        if (string.Equals(id, reportPathOrId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(fn))
                        {
                            targetFile = fn;
                            break;
                        }
                    }
                }
            }

            if (targetFile == null || !File.Exists(targetFile))
            {
                // Fallback: look for ErrorReport.xml inside sibling folder if ErrorReportCollected.xml wasn't saved
                if (targetFile != null)
                {
                    string? dir = Path.GetDirectoryName(targetFile);
                    string fallback = dir != null ? Path.Combine(dir, "ErrorReport.xml") : "";
                    if (File.Exists(fallback)) targetFile = fallback;
                }
            }

            if (targetFile == null || !File.Exists(targetFile))
                throw new PortalException(PortalErrorCode.NotFound, $"TIA error report '{reportPathOrId}' was not found on disk.");

            var plugins = new JsonArray();
            var exceptions = new JsonArray();
            string reason = "", version = "", dateUtc = "", product = "";

            using (var reader = XmlReader.Create(targetFile, new XmlReaderSettings { IgnoreWhitespace = true }))
            {
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element) continue;

                    if (reader.LocalName == "Report")
                    {
                        reason = reader.GetAttribute("Reason") ?? "";
                        dateUtc = reader.GetAttribute("DateTimeUTC") ?? "";
                    }
                    else if (reader.LocalName == "Product")
                    {
                        product = reader.GetAttribute("Name") ?? "";
                        version = reader.GetAttribute("Version") ?? "";
                    }
                    else if (reader.LocalName == "PlugIn" && plugins.Count < 30)
                    {
                        string cls = reader.GetAttribute("ClassName") ?? "";
                        if (!string.IsNullOrEmpty(cls)) plugins.Add(cls);
                    }
                    else if (reader.LocalName == "Exception" && exceptions.Count < 15)
                    {
                        string exXml = reader.ReadOuterXml();
                        try
                        {
                            var exDoc = XElement.Parse(exXml);
                            string exType = exDoc.Attribute("Type")?.Value
                                ?? exDoc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Type")?.Value ?? "";
                            string exMsg = exDoc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Message")?.Value ?? "";
                            string stack = exDoc.Descendants().FirstOrDefault(e => e.Name.LocalName == "StackTrace")?.Value ?? "";
                            var stackLines = stack.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Take(6);
                            exceptions.Add(new JsonObject
                            {
                                ["type"] = exType,
                                ["message"] = exMsg,
                                ["topFrames"] = string.Join("\n", stackLines)
                            });
                        }
                        catch
                        {
                            exceptions.Add(new JsonObject { ["raw"] = exXml.Length > 400 ? exXml.Substring(0, 400) : exXml });
                        }
                    }
                }
            }

            return new JsonObject
            {
                ["file"] = targetFile,
                ["product"] = product,
                ["version"] = version,
                ["reason"] = reason,
                ["dateTimeUtc"] = dateUtc,
                ["exceptions"] = exceptions,
                ["plugins"] = plugins
            };
        }

        // ── 2. Hardware: ChangeCpuType & ScanOnlineAccess ────────────────────────

        public JsonObject ChangeCpuType(string deviceName, string newTypeIdentifier, string? deviceItemName = null)
        {
            if (IsProjectNull() || _project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");
            if (string.IsNullOrWhiteSpace(deviceName) || string.IsNullOrWhiteSpace(newTypeIdentifier))
                throw new PortalException(PortalErrorCode.InvalidArgument, "deviceName and newTypeIdentifier are required.");

            return RunOnSta(() =>
            {
                var device = FindDeviceByNameOrPath(deviceName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{deviceName}' not found.");

                DeviceItem? target = null;
                foreach (var item in EnumerateDeviceItemsRecursive(device))
                {
                    if (!string.IsNullOrWhiteSpace(deviceItemName))
                    {
                        if (string.Equals(item.Name, deviceItemName, StringComparison.OrdinalIgnoreCase))
                        {
                            target = item;
                            break;
                        }
                    }
                    else if (item.Classification == DeviceItemClassifications.CPU || item.GetService<SoftwareContainer>() != null)
                    {
                        target = item;
                        break;
                    }
                }

                if (target == null)
                    throw new PortalException(PortalErrorCode.NotFound, $"No CPU DeviceItem found on device '{deviceName}'.");

                string oldType = target.TypeIdentifier ?? "";
                string itemName = target.Name ?? "";
                target.ChangeType(newTypeIdentifier);

                return new JsonObject
                {
                    ["deviceName"] = device.Name ?? deviceName,
                    ["deviceItemName"] = itemName,
                    ["oldTypeIdentifier"] = oldType,
                    ["newTypeIdentifier"] = target.TypeIdentifier ?? newTypeIdentifier
                };
            });
        }

        public JsonObject ScanOnlineAccess(string? modeFilter = null, string? pcInterfaceFilter = null)
        {
            if (IsProjectNull() || _project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Open a project with at least one device first so Openness can access OnlineProvider.Configuration.");

            return RunOnSta(() =>
            {
                OnlineProvider? onlineProvider = null;
                foreach (Device dev in _project.Devices)
                {
                    foreach (var item in EnumerateDeviceItemsRecursive(dev))
                    {
                        onlineProvider = item.GetService<OnlineProvider>();
                        if (onlineProvider != null) break;
                    }
                    if (onlineProvider != null) break;
                }

                var connCfg = onlineProvider?.Configuration
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "No OnlineProvider.Configuration found on project devices.");

                var found = new JsonArray();
                var scannedInterfaces = new JsonArray();

                foreach (ConfigurationMode mode in connCfg.Modes)
                {
                    if (!string.IsNullOrWhiteSpace(modeFilter) &&
                        mode.Name.IndexOf(modeFilter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    foreach (ConfigurationPcInterface pcIf in mode.PcInterfaces)
                    {
                        if (!string.IsNullOrWhiteSpace(pcInterfaceFilter) &&
                            pcIf.Name.IndexOf(pcInterfaceFilter, StringComparison.OrdinalIgnoreCase) < 0)
                            continue;

                        scannedInterfaces.Add($"{mode.Name} :: {pcIf.Name}");
                        try
                        {
                            var accessible = pcIf.GetAccessibleDevices();
                            foreach (var dev in accessible)
                            {
                                found.Add(new JsonObject
                                {
                                    ["mode"] = mode.Name,
                                    ["pcInterface"] = pcIf.Name,
                                    ["name"] = dev.Name ?? "",
                                    ["address"] = dev.Address ?? "",
                                    ["macAddress"] = dev.MACAddress ?? "",
                                    ["deviceSeries"] = dev.DeviceSeries ?? ""
                                });
                            }
                        }
                        catch
                        {
                            // Some virtual/unplugged interfaces throw when scanned; continue scanning remaining ones
                        }
                    }
                }

                return new JsonObject
                {
                    ["scannedInterfaces"] = scannedInterfaces,
                    ["deviceCount"] = found.Count,
                    ["devices"] = found
                };
            });
        }

        private Device? FindDeviceByNameOrPath(string name)
        {
            if (_project == null) return null;
            foreach (Device d in _project.Devices)
            {
                if (string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)) return d;
            }
            return null;
        }

        private static IEnumerable<DeviceItem> EnumerateDeviceItemsRecursive(Device device)
        {
            var stack = new Stack<DeviceItem>();
            foreach (DeviceItem item in device.DeviceItems) stack.Push(item);
            while (stack.Count > 0)
            {
                var cur = stack.Pop();
                yield return cur;
                foreach (DeviceItem child in cur.DeviceItems) stack.Push(child);
            }
        }

        // ── 3. Folders (TagTable, UDT, Watch/Force) & UDT Rename ─────────────────

        public JsonObject CreatePlcTagTableFolder(string softwarePath, string folderPath)
        {
            var plc = RequirePlc("CreatePlcTagTableFolder", softwarePath);
            return RunOnSta(() =>
            {
                var cur = plc.TagTableGroup.Groups;
                PlcTagTableUserGroup? leaf = null;
                foreach (var seg in SplitFolderPath(folderPath))
                {
                    leaf = cur.Find(seg) ?? cur.Create(seg);
                    cur = leaf.Groups;
                }
                return new JsonObject { ["folderPath"] = folderPath, ["created"] = leaf != null };
            });
        }

        public JsonObject DeletePlcTagTableFolder(string softwarePath, string folderPath)
        {
            var plc = RequirePlc("DeletePlcTagTableFolder", softwarePath);
            return RunOnSta(() =>
            {
                var cur = plc.TagTableGroup.Groups;
                PlcTagTableUserGroup? leaf = null;
                foreach (var seg in SplitFolderPath(folderPath))
                {
                    leaf = cur.Find(seg) ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table folder '{folderPath}' not found.");
                    cur = leaf.Groups;
                }
                leaf!.Delete();
                return new JsonObject { ["folderPath"] = folderPath, ["deleted"] = true };
            });
        }

        public JsonObject CreatePlcUdtFolder(string softwarePath, string folderPath)
        {
            var plc = RequirePlc("CreatePlcUdtFolder", softwarePath);
            return RunOnSta(() =>
            {
                var cur = plc.TypeGroup.Groups;
                PlcTypeUserGroup? leaf = null;
                foreach (var seg in SplitFolderPath(folderPath))
                {
                    leaf = cur.Find(seg) ?? cur.Create(seg);
                    cur = leaf.Groups;
                }
                return new JsonObject { ["folderPath"] = folderPath, ["created"] = leaf != null };
            });
        }

        public JsonObject DeletePlcUdtFolder(string softwarePath, string folderPath)
        {
            var plc = RequirePlc("DeletePlcUdtFolder", softwarePath);
            return RunOnSta(() =>
            {
                var cur = plc.TypeGroup.Groups;
                PlcTypeUserGroup? leaf = null;
                foreach (var seg in SplitFolderPath(folderPath))
                {
                    leaf = cur.Find(seg) ?? throw new PortalException(PortalErrorCode.NotFound, $"UDT folder '{folderPath}' not found.");
                    cur = leaf.Groups;
                }
                leaf!.Delete();
                return new JsonObject { ["folderPath"] = folderPath, ["deleted"] = true };
            });
        }

        public JsonObject RenamePlcUdt(string softwarePath, string udtPath, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
                throw new PortalException(PortalErrorCode.InvalidArgument, "newName is required.");

            var plc = RequirePlc("RenamePlcUdt", softwarePath);
            return RunOnSta(() =>
            {
                var udt = FindPlcType(plc.TypeGroup, udtPath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"UDT '{udtPath}' not found.");
                string oldName = udt.Name;
                udt.Name = newName;
                return new JsonObject { ["oldName"] = oldName, ["newName"] = udt.Name };
            });
        }

        public JsonObject CreateWatchForceTableFolder(string softwarePath, string folderPath)
        {
            var plc = RequirePlc("CreateWatchForceTableFolder", softwarePath);
            return RunOnSta(() =>
            {
                var cur = plc.WatchAndForceTableGroup.Groups;
                PlcWatchAndForceTableUserGroup? leaf = null;
                foreach (var seg in SplitFolderPath(folderPath))
                {
                    leaf = cur.Find(seg) ?? cur.Create(seg);
                    cur = leaf.Groups;
                }
                return new JsonObject { ["folderPath"] = folderPath, ["created"] = leaf != null };
            });
        }

        public JsonObject DeleteWatchForceTableFolder(string softwarePath, string folderPath)
        {
            var plc = RequirePlc("DeleteWatchForceTableFolder", softwarePath);
            return RunOnSta(() =>
            {
                var cur = plc.WatchAndForceTableGroup.Groups;
                PlcWatchAndForceTableUserGroup? leaf = null;
                foreach (var seg in SplitFolderPath(folderPath))
                {
                    leaf = cur.Find(seg) ?? throw new PortalException(PortalErrorCode.NotFound, $"Watch/Force table folder '{folderPath}' not found.");
                    cur = leaf.Groups;
                }
                leaf!.Delete();
                return new JsonObject { ["folderPath"] = folderPath, ["deleted"] = true };
            });
        }

        private static string[] SplitFolderPath(string folderPath)
        {
            var parts = (folderPath ?? "").Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                throw new PortalException(PortalErrorCode.InvalidArgument, "folderPath cannot be empty.");
            return parts;
        }

        private static PlcType? FindPlcType(PlcTypeGroup root, string udtPath)
        {
            var segs = udtPath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length == 0) return null;

            if (segs.Length == 1)
            {
                var direct = root.Types.Find(segs[0]);
                if (direct != null) return direct;
                return FindPlcTypeRecursive(root, segs[0]);
            }

            PlcTypeGroup cur = root;
            for (int i = 0; i < segs.Length - 1; i++)
            {
                var next = cur.Groups.Find(segs[i]);
                if (next == null) return null;
                cur = next;
            }
            return cur.Types.Find(segs[segs.Length - 1]);
        }

        private static PlcType? FindPlcTypeRecursive(PlcTypeGroup group, string name)
        {
            var found = group.Types.Find(name);
            if (found != null) return found;
            foreach (PlcTypeUserGroup sub in group.Groups)
            {
                found = FindPlcTypeRecursive(sub, name);
                if (found != null) return found;
            }
            return null;
        }

        // ── 4. Tag Table CSV Export / Import ─────────────────────────────────────

        public JsonObject ExportPlcTagTableCsv(string softwarePath, string tagTableName, string csvPath)
        {
            if (string.IsNullOrWhiteSpace(csvPath))
                throw new PortalException(PortalErrorCode.InvalidArgument, "csvPath is required.");

            var plc = RequirePlc("ExportPlcTagTableCsv", softwarePath);
            return RunOnSta(() =>
            {
                var table = FindPlcTagTable(plc.TagTableGroup, tagTableName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tagTableName}' not found.");

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(csvPath))!);
                var sb = new StringBuilder();
                sb.AppendLine("Name,DataType,Address,Comment");
                int count = 0;
                foreach (PlcTag tag in table.Tags)
                {
                    string comment = tag.Comment?.Items.FirstOrDefault()?.Text ?? "";
                    sb.AppendLine(string.Join(",",
                        CsvEscape(tag.Name),
                        CsvEscape(tag.DataTypeName),
                        CsvEscape(tag.LogicalAddress),
                        CsvEscape(comment)));
                    count++;
                }

                File.WriteAllText(csvPath, sb.ToString(), Encoding.UTF8);
                return new JsonObject { ["tagTable"] = table.Name, ["csvPath"] = csvPath, ["tagCount"] = count };
            });
        }

        public JsonObject ImportPlcTagTableCsv(string softwarePath, string tagTableName, string csvPath, bool createTableIfMissing = true)
        {
            if (!File.Exists(csvPath))
                throw new PortalException(PortalErrorCode.NotFound, $"CSV file '{csvPath}' not found.");

            var plc = RequirePlc("ImportPlcTagTableCsv", softwarePath);
            var lines = File.ReadAllLines(csvPath, Encoding.UTF8);

            return RunOnSta(() =>
            {
                var table = FindPlcTagTable(plc.TagTableGroup, tagTableName);
                if (table == null)
                {
                    if (!createTableIfMissing)
                        throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tagTableName}' not found.");
                    table = plc.TagTableGroup.TagTables.Create(Path.GetFileName(tagTableName));
                }

                int created = 0, updated = 0, skipped = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var cols = ParseCsvLine(line);
                    if (cols.Count < 2) { skipped++; continue; }
                    if (i == 0 && string.Equals(cols[0].Trim(), "Name", StringComparison.OrdinalIgnoreCase)) continue;

                    string name = cols[0].Trim();
                    string dataType = cols[1].Trim();
                    string address = cols.Count > 2 ? cols[2].Trim() : "";
                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(dataType)) { skipped++; continue; }

                    var existing = table.Tags.Find(name);
                    if (existing != null)
                    {
                        if (!string.IsNullOrEmpty(dataType)) existing.DataTypeName = dataType;
                        if (!string.IsNullOrEmpty(address)) existing.LogicalAddress = address;
                        updated++;
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(address))
                            table.Tags.Create(name, dataType, address);
                        else
                        {
                            var t = table.Tags.Create(name);
                            t.DataTypeName = dataType;
                        }
                        created++;
                    }
                }

                return new JsonObject
                {
                    ["tagTable"] = table.Name,
                    ["created"] = created,
                    ["updated"] = updated,
                    ["skipped"] = skipped
                };
            });
        }

        private static PlcTagTable? FindPlcTagTable(PlcTagTableGroup root, string nameOrPath)
        {
            var segs = nameOrPath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length == 0) return null;
            if (segs.Length == 1)
                return FindPlcTagTableRecursive(root, segs[0]);

            PlcTagTableGroup cur = root;
            for (int i = 0; i < segs.Length - 1; i++)
            {
                var next = cur.Groups.Find(segs[i]);
                if (next == null) return null;
                cur = next;
            }
            return cur.TagTables.Find(segs[segs.Length - 1]);
        }

        private static PlcTagTable? FindPlcTagTableRecursive(PlcTagTableGroup group, string name)
        {
            var found = group.TagTables.Find(name);
            if (found != null) return found;
            foreach (PlcTagTableUserGroup sub in group.Groups)
            {
                found = FindPlcTagTableRecursive(sub, name);
                if (found != null) return found;
            }
            return null;
        }

        private static string CsvEscape(string? val)
        {
            string s = val ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private static List<string> ParseCsvLine(string line)
        {
            var res = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else sb.Append(c);
                }
                else
                {
                    if (c == '"') inQuotes = true;
                    else if (c == ',') { res.Add(sb.ToString()); sb.Clear(); }
                    else sb.Append(c);
                }
            }
            res.Add(sb.ToString());
            return res;
        }

        // ── 5. Local XML Snapshots (Block / UDT / TagTable) ──────────────────────

        public JsonObject CreateObjectSnapshot(string softwarePath, string kind, string objectPath, string? label = null)
        {
            if (IsProjectNull() || _project == null)
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");

            var plc = RequirePlc("CreateObjectSnapshot", softwarePath);
            string normKind = (kind ?? "").Trim().ToLowerInvariant();
            string snapDir = GetSnapshotDirectory(normKind, objectPath);
            Directory.CreateDirectory(snapDir);

            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string safeLabel = string.IsNullOrWhiteSpace(label) ? "" : "_" + SanitizeFilePart(label);
            string snapId = stamp + safeLabel;
            string xmlFile = Path.Combine(snapDir, snapId + ".xml");

            RunOnSta(() =>
            {
                switch (normKind)
                {
                    case "block":
                        var blk = FindBlockByPathOrName(plc.BlockGroup, objectPath)
                            ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{objectPath}' not found.");
                        blk.Export(new FileInfo(xmlFile), ExportOptions.WithDefaults);
                        break;
                    case "udt":
                        var udt = FindPlcType(plc.TypeGroup, objectPath)
                            ?? throw new PortalException(PortalErrorCode.NotFound, $"UDT '{objectPath}' not found.");
                        udt.Export(new FileInfo(xmlFile), ExportOptions.WithDefaults);
                        break;
                    case "tagtable":
                        var tbl = FindPlcTagTable(plc.TagTableGroup, objectPath)
                            ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{objectPath}' not found.");
                        tbl.Export(new FileInfo(xmlFile), ExportOptions.WithDefaults);
                        break;
                    default:
                        throw new PortalException(PortalErrorCode.InvalidArgument, "kind must be 'block', 'udt', or 'tagtable'.");
                }
            });

            return new JsonObject
            {
                ["snapshotId"] = snapId,
                ["kind"] = normKind,
                ["objectPath"] = objectPath,
                ["file"] = xmlFile
            };
        }

        public JsonObject ListObjectSnapshots(string kind, string objectPath)
        {
            if (IsProjectNull())
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");

            string normKind = (kind ?? "").Trim().ToLowerInvariant();
            string snapDir = GetSnapshotDirectory(normKind, objectPath);
            var arr = new JsonArray();
            if (Directory.Exists(snapDir))
            {
                foreach (var file in Directory.GetFiles(snapDir, "*.xml").OrderByDescending(f => f))
                {
                    var fi = new FileInfo(file);
                    arr.Add(new JsonObject
                    {
                        ["snapshotId"] = Path.GetFileNameWithoutExtension(file),
                        ["createdUtc"] = fi.CreationTimeUtc.ToString("o"),
                        ["sizeBytes"] = fi.Length,
                        ["file"] = file
                    });
                }
            }
            return new JsonObject { ["kind"] = normKind, ["objectPath"] = objectPath, ["snapshots"] = arr };
        }

        public JsonObject RestoreObjectSnapshot(string softwarePath, string kind, string objectPath, string snapshotId, string groupPath = "")
        {
            if (IsProjectNull())
                throw new PortalException(PortalErrorCode.InvalidState, "No project is open.");

            var plc = RequirePlc("RestoreObjectSnapshot", softwarePath);
            string normKind = (kind ?? "").Trim().ToLowerInvariant();
            string xmlFile = Path.Combine(GetSnapshotDirectory(normKind, objectPath), snapshotId + ".xml");
            if (!File.Exists(xmlFile))
                throw new PortalException(PortalErrorCode.NotFound, $"Snapshot '{snapshotId}' not found at '{xmlFile}'.");

            RunOnSta(() =>
            {
                switch (normKind)
                {
                    case "block":
                        PlcBlockGroup bGrp = plc.BlockGroup;
                        foreach (var seg in (groupPath ?? "").Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries))
                            bGrp = bGrp.Groups.Find(seg) ?? bGrp.Groups.Create(seg);
                        bGrp.Blocks.Import(new FileInfo(xmlFile), ImportOptions.Override);
                        break;
                    case "udt":
                        PlcTypeGroup tGrp = plc.TypeGroup;
                        foreach (var seg in (groupPath ?? "").Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries))
                            tGrp = tGrp.Groups.Find(seg) ?? tGrp.Groups.Create(seg);
                        tGrp.Types.Import(new FileInfo(xmlFile), ImportOptions.Override);
                        break;
                    case "tagtable":
                        PlcTagTableGroup ttGrp = plc.TagTableGroup;
                        foreach (var seg in (groupPath ?? "").Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries))
                            ttGrp = ttGrp.Groups.Find(seg) ?? ttGrp.Groups.Create(seg);
                        ttGrp.TagTables.Import(new FileInfo(xmlFile), ImportOptions.Override);
                        break;
                    default:
                        throw new PortalException(PortalErrorCode.InvalidArgument, "kind must be 'block', 'udt', or 'tagtable'.");
                }
            });

            return new JsonObject
            {
                ["restored"] = true,
                ["snapshotId"] = snapshotId,
                ["kind"] = normKind,
                ["objectPath"] = objectPath
            };
        }

        private string GetSnapshotDirectory(string kind, string objectPath)
        {
            string projKey = _project?.Path?.FullName ?? _project?.Name ?? "default";
            using var sha = SHA256.Create();
            string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(projKey))).Replace("-", "").Substring(0, 12);
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AutoTIA", "Snapshots", hash, SanitizeFilePart(kind), SanitizeFilePart(objectPath));
        }

        private static string SanitizeFilePart(string s)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(invalid.Contains(c) || c == '/' || c == '\\' ? '_' : c);
            return sb.ToString();
        }

        private PlcBlock? FindBlockByPathOrName(PlcBlockGroup root, string blockPath)
        {
            var segs = blockPath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length == 0) return null;
            if (segs.Length == 1) return FindBlockRecursive(root, segs[0]);

            PlcBlockGroup cur = root;
            for (int i = 0; i < segs.Length - 1; i++)
            {
                var next = cur.Groups.Find(segs[i]);
                if (next == null) return null;
                cur = next;
            }
            return cur.Blocks.Find(segs[segs.Length - 1]);
        }
    }
}
