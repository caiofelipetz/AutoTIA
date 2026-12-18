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
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        public string CreateProDiagFb(string softwarePath, string fbName, int blockNumber = 1, bool autoNumber = true, string? instanceDbName = null)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(CreateProDiagFb), softwarePath);
                var blocks = plc.BlockGroup.Blocks;
                if (!Enum.TryParse<ProgrammingLanguage>("ProDiag", ignoreCase: true, out var lang))
                    throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ProgrammingLanguage.ProDiag is not supported in this TIA version.");

                var createFb = blocks.GetType().GetMethod("CreateFB", new[] { typeof(string), typeof(bool), typeof(int), typeof(ProgrammingLanguage) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "PlcBlockComposition.CreateFB not available.");
                var fb = createFb.Invoke(blocks, new object[] { fbName, autoNumber, blockNumber, lang }) as PlcBlock
                    ?? throw new PortalException(PortalErrorCode.OpennessError, $"Failed to create ProDiag FB '{fbName}'.");

                string? createdIdb = null;
                if (!string.IsNullOrWhiteSpace(instanceDbName))
                {
                    var createIdb = blocks.GetType().GetMethod("CreateInstanceDB", new[] { typeof(string), typeof(bool), typeof(int), typeof(string) });
                    if (createIdb != null)
                    {
                        var idb = createIdb.Invoke(blocks, new object[] { instanceDbName, true, 1, fb.Name }) as PlcBlock;
                        createdIdb = idb?.Name;
                    }
                }

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    fbName = fb.Name,
                    number = fb.Number,
                    instanceDbName = createdIdb,
                });
            });
        }

        public string AssignProDiagFb(string softwarePath, string targetKind, string targetName, string proDiagFbName, string? memberPath = null, string? tagTableName = null)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(AssignProDiagFb), softwarePath);
                IEngineeringObject target;
                switch ((targetKind ?? string.Empty).Trim().ToLowerInvariant())
                {
                    case "instancedb":
                        target = FindBlockRecursive(plc.BlockGroup, targetName)
                            ?? throw new PortalException(PortalErrorCode.NotFound, $"InstanceDB '{targetName}' not found.");
                        break;
                    case "member":
                    {
                        var db = RequireDataBlock(nameof(AssignProDiagFb), softwarePath, targetName);
                        target = ResolveDbMember(db, memberPath ?? string.Empty);
                        break;
                    }
                    case "tag":
                    {
                        var tt = AllTagTables(plc).FirstOrDefault(t => string.IsNullOrWhiteSpace(tagTableName) || string.Equals(t.Table.Name, tagTableName, StringComparison.OrdinalIgnoreCase)).Table
                            ?? throw new PortalException(PortalErrorCode.NotFound, $"Tag table '{tagTableName}' not found.");
                        target = tt.Tags.Find(targetName)
                            ?? throw new PortalException(PortalErrorCode.NotFound, $"PLC tag '{targetName}' not found.");
                        break;
                    }
                    default:
                        throw new ArgumentException($"Unsupported targetKind '{targetKind}'. Use instanceDb, member, or tag.");
                }

                target.SetAttribute("AssignedProDiagFB", proDiagFbName ?? string.Empty);
                var readBack = target.GetAttribute("AssignedProDiagFB")?.ToString();

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    targetKind,
                    targetName,
                    memberPath,
                    assignedProDiagFb = readBack,
                });
            });
        }

        public string ExportProDiagInfo(string softwarePath, string proDiagFbName, string exportDirectory)
        {
            return RunOnSta(() =>
            {
                if (string.IsNullOrWhiteSpace(exportDirectory))
                    throw new ArgumentException("exportDirectory is required.");
                var plc = RequirePlc(nameof(ExportProDiagInfo), softwarePath);
                var block = FindBlockRecursive(plc.BlockGroup, proDiagFbName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{proDiagFbName}' not found.");
                if (block is not CodeBlock cb)
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"Block '{proDiagFbName}' is not a CodeBlock.");

                var dir = new DirectoryInfo(Path.GetFullPath(exportDirectory));
                dir.Create();
                var m = cb.GetType().GetMethod("ExportProDIAGInfo", new[] { typeof(DirectoryInfo) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "CodeBlock.ExportProDIAGInfo(DirectoryInfo) not available.");
                m.Invoke(cb, new object[] { dir });

                var files = dir.GetFiles().Select(f => f.FullName).ToArray();
                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    proDiagFbName = cb.Name,
                    exportDirectory = dir.FullName,
                    exportedFileCount = files.Length,
                    files,
                });
            });
        }

        public string ExportProDiagSupervisions(string softwarePath, string filePath, string? proDiagFbName = null)
        {
            return RunOnSta(() =>
            {
                if (string.IsNullOrWhiteSpace(filePath))
                    throw new ArgumentException("filePath is required.");
                var plc = RequirePlc(nameof(ExportProDiagSupervisions), softwarePath);
                object host = plc;
                if (!string.IsNullOrWhiteSpace(proDiagFbName))
                {
                    host = FindBlockRecursive(plc.BlockGroup, proDiagFbName)
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{proDiagFbName}' not found.");
                }

                var provider = TryGetServiceByTypeName(host, "Siemens.Engineering.SW.Supervision.SupervisionProvider, Siemens.Engineering.Step7")
                    ?? TryGetServiceByTypeName(host, "Siemens.Engineering.SW.Supervision.SupervisionProvider, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SupervisionProvider is unavailable.");

                var fi = new FileInfo(Path.GetFullPath(filePath));
                fi.Directory?.Create();
                if (fi.Exists) fi.Delete();

                var m = provider.GetType().GetMethod("ExportSupervisionsToXlsx", new[] { typeof(FileInfo) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "ExportSupervisionsToXlsx(FileInfo) not found.");
                var res = m.Invoke(provider, new object[] { fi });
                fi.Refresh();

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    proDiagFbName,
                    filePath = fi.FullName,
                    exists = fi.Exists,
                    state = TryGetPropertyValue(res, "State")?.ToString(),
                    logFilePath = (TryGetPropertyValue(res, "LogFilePath") as FileInfo)?.FullName,
                });
            });
        }

        public string ImportProDiagSupervisions(string softwarePath, string filePath, bool settingsOnly = false, string? proDiagFbName = null)
        {
            return RunOnSta(() =>
            {
                if (string.IsNullOrWhiteSpace(filePath))
                    throw new ArgumentException("filePath is required.");
                var fi = new FileInfo(Path.GetFullPath(filePath));
                if (!fi.Exists)
                    throw new FileNotFoundException($"Supervisions XLSX file not found: {fi.FullName}");

                var plc = RequirePlc(nameof(ImportProDiagSupervisions), softwarePath);
                object host = plc;
                if (!string.IsNullOrWhiteSpace(proDiagFbName))
                {
                    host = FindBlockRecursive(plc.BlockGroup, proDiagFbName)
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{proDiagFbName}' not found.");
                }

                var provider = TryGetServiceByTypeName(host, "Siemens.Engineering.SW.Supervision.SupervisionProvider, Siemens.Engineering.Step7")
                    ?? TryGetServiceByTypeName(host, "Siemens.Engineering.SW.Supervision.SupervisionProvider, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "SupervisionProvider is unavailable.");

                string methodName = settingsOnly ? "ImportSupervisionSettingsFromXlsx" : "ImportSupervisionsFromXlsx";
                var m = provider.GetType().GetMethod(methodName, new[] { typeof(FileInfo), typeof(ImportOptions) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"{methodName}(FileInfo, ImportOptions) not found.");
                var res = m.Invoke(provider, new object[] { fi, ImportOptions.Override });

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    proDiagFbName,
                    filePath = fi.FullName,
                    settingsOnly,
                    state = TryGetPropertyValue(res, "State")?.ToString(),
                    logFilePath = (TryGetPropertyValue(res, "LogFilePath") as FileInfo)?.FullName,
                });
            });
        }
    }
}
