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
using Siemens.Engineering.SW.Blocks;
using System;
using System.IO;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        private DataBlock RequireDataBlock(string tool, string softwarePath, string blockName)
        {
            var plc = RequirePlc(tool, softwarePath);
            var block = FindBlockRecursive(plc.BlockGroup, blockName)
                ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in '{softwarePath}'.");
            if (block is not DataBlock db)
                throw new PortalException(PortalErrorCode.InvalidArgument, $"Block '{blockName}' is {block.GetType().Name}, not a DataBlock.");
            return db;
        }

        private static IEngineeringObject ResolveDbMember(DataBlock db, string memberPath)
        {
            if (string.IsNullOrWhiteSpace(memberPath))
                throw new ArgumentException("memberPath is required.");
            var iface = TryGetPropertyValue(db, "Interface")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"DataBlock '{db.Name}' does not expose Interface.");
            var members = TryGetPropertyValue(iface, "Members")
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"DataBlock '{db.Name}' Interface does not expose Members.");
            var find = members.GetType().GetMethod("Find", new[] { typeof(string) })
                ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Members.Find(string) not available.");
            var member = find.Invoke(members, new object[] { memberPath.Trim() }) as IEngineeringObject;
            if (member == null)
                throw new PortalException(PortalErrorCode.NotFound, $"Member '{memberPath}' not found in DataBlock '{db.Name}'.");
            return member;
        }

        public string GetDbMemberStartValue(string softwarePath, string blockName, string memberPath)
        {
            return RunOnSta(() =>
            {
                var db = RequireDataBlock(nameof(GetDbMemberStartValue), softwarePath, blockName);
                var member = ResolveDbMember(db, memberPath);
                var startVal = member.GetAttribute("StartValue");
                var dataType = TryGetPropertyValue(member, "DataTypeName")?.ToString()
                    ?? TryGetAttributeString(member, "DataTypeName");

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    blockName = db.Name,
                    memberPath,
                    dataType,
                    startValue = startVal?.ToString(),
                });
            });
        }

        public string SetDbMemberStartValue(string softwarePath, string blockName, string memberPath, string valueText)
        {
            return RunOnSta(() =>
            {
                var db = RequireDataBlock(nameof(SetDbMemberStartValue), softwarePath, blockName);
                var member = ResolveDbMember(db, memberPath);

                object? oldValue = null;
                try { oldValue = member.GetAttribute("StartValue"); } catch { }
                object coerced = CoerceDbStartValue(member, oldValue, valueText);
                member.SetAttribute("StartValue", coerced);

                var readBack = member.GetAttribute("StartValue");
                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    blockName = db.Name,
                    memberPath,
                    previousStartValue = oldValue?.ToString(),
                    startValue = readBack?.ToString(),
                });
            });
        }

        private static object CoerceDbStartValue(IEngineeringObject member, object? oldValue, string valueText)
        {
            if (oldValue is bool)
            {
                if (bool.TryParse(valueText, out var b)) return b;
                if (valueText == "1") return true;
                if (valueText == "0") return false;
            }
            if (oldValue is int && int.TryParse(valueText, out var i32)) return i32;
            if (oldValue is long && long.TryParse(valueText, out var i64)) return i64;
            if (oldValue is uint && uint.TryParse(valueText, out var u32)) return u32;
            if (oldValue is short && short.TryParse(valueText, out var i16)) return i16;
            if (oldValue is ushort && ushort.TryParse(valueText, out var u16)) return u16;
            if (oldValue is float && float.TryParse(valueText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f32)) return f32;
            if (oldValue is double && double.TryParse(valueText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f64)) return f64;
            _ = member;
            return valueText;
        }

        private static string? TryGetAttributeString(IEngineeringObject obj, string attrName)
        {
            try { return obj.GetAttribute(attrName)?.ToString(); } catch { return null; }
        }

        public string ExportDbSnapshot(string softwarePath, string blockName, string exportPath)
        {
            return RunOnSta(() =>
            {
                if (string.IsNullOrWhiteSpace(exportPath))
                    throw new ArgumentException("exportPath is required.");
                var db = RequireDataBlock(nameof(ExportDbSnapshot), softwarePath, blockName);

                var snapshotSvc = TryGetServiceByTypeName(db, "Siemens.Engineering.SW.Blocks.InterfaceSnapshot, Siemens.Engineering")
                    ?? TryGetServiceByTypeName(TryGetPropertyValue(db, "Interface") ?? (object)db, "Siemens.Engineering.SW.Blocks.InterfaceSnapshot, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "InterfaceSnapshot service is unavailable for this DataBlock.");

                var file = new FileInfo(Path.GetFullPath(exportPath));
                file.Directory?.Create();
                if (file.Exists) file.Delete();

                var exportMethod = snapshotSvc.GetType().GetMethod("Export", new[] { typeof(FileInfo), typeof(ExportOptions) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "InterfaceSnapshot.Export(FileInfo, ExportOptions) not found.");

                exportMethod.Invoke(snapshotSvc, new object[] { file, ExportOptions.WithReadOnly });
                file.Refresh();

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    blockName = db.Name,
                    exportPath = file.FullName,
                    exists = file.Exists,
                    sizeBytes = file.Exists ? file.Length : 0,
                });
            });
        }

        public string ManagePlcDataBlockSnapshot(string softwarePath, string blockName, string action, bool dryRun = true)
        {
            return RunOnSta(() =>
            {
                var db = RequireDataBlock(nameof(ManagePlcDataBlockSnapshot), softwarePath, blockName);
                var iface = TryGetPropertyValue(db, "Interface")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"DataBlock '{db.Name}' does not expose Interface.");

                var valueSvc = TryGetServiceByTypeName(iface, "Siemens.Engineering.SW.Blocks.Interface.ValueService, Siemens.Engineering.Step7")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ValueService is only available in TIA Portal V21+ (with online CPU).");

                string methodName = (action ?? string.Empty).Trim().ToLowerInvariant() switch
                {
                    "createsnapshot" => "CreateSnapshot",
                    "loadsnapshotasactualvalues" => "LoadSnapshotAsActualValues",
                    "loadstartvaluesasactualvalues" => "LoadStartValuesAsActualValues",
                    _ => throw new ArgumentException($"Unsupported action '{action}'. Use createSnapshot, loadSnapshotAsActualValues, or loadStartValuesAsActualValues."),
                };

                var method = valueSvc.GetType().GetMethod(methodName, Type.EmptyTypes)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"ValueService.{methodName}() not available.");

                if (dryRun)
                {
                    return JsonSerializer.Serialize(new
                    {
                        dryRun = true,
                        softwarePath,
                        blockName = db.Name,
                        action = methodName,
                        note = "Pass dryRun=false while CPU is online to execute.",
                    });
                }

                method.Invoke(valueSvc, null);
                return JsonSerializer.Serialize(new
                {
                    dryRun = false,
                    softwarePath,
                    blockName = db.Name,
                    action = methodName,
                    status = "ok",
                });
            });
        }
    }
}
