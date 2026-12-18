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
using Siemens.Engineering.SW.ExternalSources;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        private object? FindTiaGeneralSetting(string settingName)
        {
            if (_portal == null)
                throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
            var folders = TryGetPropertyValue(_portal, "SettingsFolders");
            var findFolder = folders?.GetType().GetMethod("Find", new[] { typeof(string) });
            var general = findFolder?.Invoke(folders, new object[] { "General" });
            if (general == null) return null;
            var settings = TryGetPropertyValue(general, "Settings");
            var findSetting = settings?.GetType().GetMethod("Find", new[] { typeof(string) });
            return findSetting?.Invoke(settings, new object[] { settingName });
        }

        private (object? target, System.Reflection.PropertyInfo? prop) ResolveSimulationSettingTarget()
        {
            if (CurrentProject == null) return (null, null);
            var directProp = CurrentProject.GetType().GetProperty("IsSimulationDuringBlockCompilationEnabled");
            if (directProp != null) return (CurrentProject, directProp);

            var svc = TryGetServiceByTypeName(CurrentProject, "Siemens.Engineering.PlcSimulationSettingsProvider, Siemens.Engineering.Base");
            if (svc != null)
            {
                var p = svc.GetType().GetProperty("IsSimulationDuringBlockCompilationEnabled");
                if (p != null) return (svc, p);
            }
            return (null, null);
        }

        public string GetTiaPortalSettings()
        {
            return RunOnSta(() =>
            {
                if (_portal == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");

                var searchSetting = FindTiaGeneralSetting("SearchInProject");
                var uiLangSetting = FindTiaGeneralSetting("UserInterfaceLanguage");
                object? searchInProject = searchSetting != null ? TryGetPropertyValue(searchSetting, "Value") : null;
                object? uiLanguage = uiLangSetting != null ? TryGetPropertyValue(uiLangSetting, "Value") : null;

                bool? simSupport = null;
                if (CurrentProject != null)
                {
                    var (simTarget, simProp) = ResolveSimulationSettingTarget();
                    if (simTarget != null && simProp != null)
                        simSupport = simProp.GetValue(simTarget) as bool?;
                }

                return JsonSerializer.Serialize(new
                {
                    connected = true,
                    projectOpen = CurrentProject != null,
                    project = CurrentProject?.Name,
                    searchInProject,
                    userInterfaceLanguage = uiLanguage?.ToString(),
                    isSimulationDuringBlockCompilationEnabled = simSupport,
                });
            });
        }

        public string SetTiaPortalSettings(
            bool? searchInProject = null,
            string? userInterfaceLanguage = null,
            bool? simulationDuringBlockCompilation = null)
        {
            return RunOnSta(() =>
            {
                if (_portal == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");

                if (searchInProject.HasValue)
                {
                    var s = FindTiaGeneralSetting("SearchInProject")
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "General.SearchInProject setting not found.");
                    var valProp = s.GetType().GetProperty("Value")
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Setting.Value property not found.");
                    valProp.SetValue(s, searchInProject.Value);
                }

                if (!string.IsNullOrWhiteSpace(userInterfaceLanguage))
                {
                    var s = FindTiaGeneralSetting("UserInterfaceLanguage")
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "General.UserInterfaceLanguage setting not found.");
                    var valProp = s.GetType().GetProperty("Value")
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Setting.Value property not found.");
                    valProp.SetValue(s, CultureInfo.GetCultureInfo(userInterfaceLanguage.Trim()));
                }

                if (simulationDuringBlockCompilation.HasValue)
                {
                    if (CurrentProject == null)
                        throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                    var (simTarget, simProp) = ResolveSimulationSettingTarget();
                    if (simTarget == null || simProp == null || !simProp.CanWrite)
                        throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "IsSimulationDuringBlockCompilationEnabled is unavailable on this TIA version.");
                    simProp.SetValue(simTarget, simulationDuringBlockCompilation.Value);
                }

                return GetTiaPortalSettings();
            });
        }

        public string OpenProjectAsReadOnly(string projectPath)
        {
            return RunOnSta(() =>
            {
                if (_portal == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "Not connected to TIA Portal.");
                if (string.IsNullOrWhiteSpace(projectPath))
                    throw new ArgumentException("projectPath is required.");

                var fi = new FileInfo(Path.GetFullPath(projectPath));
                if (!fi.Exists)
                    throw new FileNotFoundException($"Project file not found: {fi.FullName}");

                if (_project != null)
                    CloseProject();

                var projects = _portal.Projects;
                var m = projects.GetType().GetMethod("OpenAsReadOnly", new[] { typeof(FileInfo) })
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Projects.OpenAsReadOnly(FileInfo) not available in this TIA version.");

                _project = m.Invoke(projects, new object[] { fi }) as Project
                    ?? throw new PortalException(PortalErrorCode.OpennessError, $"Failed to open '{fi.FullName}' as read-only.");
                _projectOpenedByUs = true;

                return JsonSerializer.Serialize(new
                {
                    project = _project.Name,
                    path = _project.Path?.FullName ?? fi.FullName,
                    readOnly = true,
                });
            });
        }

        public string ListProjectGraphics()
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var graphics = TryGetPropertyValue(CurrentProject, "Graphics") as IEnumerable
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.Graphics is unavailable.");

                var names = new List<string>();
                foreach (var g in graphics)
                {
                    var name = TryGetPropertyValue(g, "Name")?.ToString();
                    if (!string.IsNullOrEmpty(name)) names.Add(name);
                }

                return JsonSerializer.Serialize(new
                {
                    project = CurrentProject.Name,
                    count = names.Count,
                    graphics = names,
                });
            });
        }

        public string ManageProjectGraphic(string action, string graphicName, string? filePath = null)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var graphics = TryGetPropertyValue(CurrentProject, "Graphics")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.Graphics is unavailable.");

                string act = (action ?? string.Empty).Trim().ToLowerInvariant();
                if (act == "import")
                {
                    if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("filePath is required for import.");
                    var fi = new FileInfo(Path.GetFullPath(filePath));
                    if (!fi.Exists) throw new FileNotFoundException($"Graphic file not found: {fi.FullName}");
                    var importM = graphics.GetType().GetMethod("Import", new[] { typeof(FileInfo), typeof(ImportOptions) })
                        ?? graphics.GetType().GetMethod("Import", new[] { typeof(FileInfo) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Graphics.Import not available.");
                    var ps = importM.GetParameters();
                    importM.Invoke(graphics, ps.Length == 2 ? new object[] { fi, ImportOptions.Override } : new object[] { fi });
                    return JsonSerializer.Serialize(new { action = "import", filePath = fi.FullName, status = "ok" });
                }

                var findM = graphics.GetType().GetMethod("Find", new[] { typeof(string) });
                var item = findM?.Invoke(graphics, new object[] { graphicName })
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Graphic '{graphicName}' not found.");

                if (act == "export")
                {
                    if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("filePath is required for export.");
                    var fi = new FileInfo(Path.GetFullPath(filePath));
                    fi.Directory?.Create();
                    if (fi.Exists) fi.Delete();
                    var exportM = item.GetType().GetMethod("Export", new[] { typeof(FileInfo), typeof(ExportOptions) })
                        ?? item.GetType().GetMethod("Export", new[] { typeof(FileInfo) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Graphic.Export not available.");
                    var ps = exportM.GetParameters();
                    exportM.Invoke(item, ps.Length == 2 ? new object[] { fi, ExportOptions.WithDefaults } : new object[] { fi });
                    fi.Refresh();
                    return JsonSerializer.Serialize(new { action = "export", graphicName, filePath = fi.FullName, exists = fi.Exists });
                }

                if (act == "delete")
                {
                    var delM = item.GetType().GetMethod("Delete", Type.EmptyTypes)
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Graphic.Delete not available.");
                    delM.Invoke(item, null);
                    return JsonSerializer.Serialize(new { action = "delete", graphicName, status = "ok" });
                }

                throw new ArgumentException($"Unsupported action '{action}'. Use export, import, or delete.");
            });
        }

        public string GenerateSourceFromBlock(string softwarePath, string blockName, string outputPath, bool withDependencies = false, bool overwrite = false)
        {
            return RunOnSta(() =>
            {
                if (string.IsNullOrWhiteSpace(outputPath))
                    throw new ArgumentException("outputPath is required.");

                var plc = RequirePlc(nameof(GenerateSourceFromBlock), softwarePath);
                var block = FindBlockRecursive(plc.BlockGroup, blockName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in '{softwarePath}'.");

                if (block is not IGenerateSource srcTarget)
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"Block '{blockName}' ({block.GetType().Name}) does not implement IGenerateSource (only SCL/STL/DB blocks support source generation).");

                var fi = new FileInfo(Path.GetFullPath(outputPath));
                fi.Directory?.Create();
                if (fi.Exists)
                {
                    if (!overwrite)
                        throw new PortalException(PortalErrorCode.InvalidArgument, $"Destination file already exists: '{fi.FullName}'. Pass overwrite=true to replace.");
                    fi.Delete();
                }

                var extGroup = plc.ExternalSourceGroup;
                var opts = withDependencies ? GenerateOptions.WithDependencies : GenerateOptions.None;
                extGroup.GenerateSource(new IGenerateSource[] { srcTarget }, fi, opts);
                fi.Refresh();

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    blockName = block.Name,
                    outputPath = fi.FullName,
                    withDependencies,
                    exists = fi.Exists,
                    sizeBytes = fi.Exists ? fi.Length : 0,
                });
            });
        }

        public string SetObPriorityNumber(string softwarePath, string blockName, int priorityNumber)
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(SetObPriorityNumber), softwarePath);
                var block = FindBlockRecursive(plc.BlockGroup, blockName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Block '{blockName}' not found in '{softwarePath}'.");
                if (block is not OB ob)
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"Block '{blockName}' is {block.GetType().Name}, not an OB.");

                object? oldPriority = null;
                try { oldPriority = ob.GetAttribute("PriorityNumber"); } catch { }
                ob.SetAttribute("PriorityNumber", priorityNumber);
                var readBack = ob.GetAttribute("PriorityNumber");

                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    blockName = ob.Name,
                    previousPriority = oldPriority,
                    priorityNumber = readBack,
                });
            });
        }

        public string OpenInTiaEditor(string softwarePath, string objectName, string objectKind = "block")
        {
            return RunOnSta(() =>
            {
                var plc = RequirePlc(nameof(OpenInTiaEditor), softwarePath);
                object? target = (objectKind ?? "block").Trim().ToLowerInvariant() switch
                {
                    "block" => FindBlockRecursive(plc.BlockGroup, objectName),
                    "tagtable" => AllTagTables(plc).FirstOrDefault(t => string.Equals(t.Table.Name, objectName, StringComparison.OrdinalIgnoreCase)).Table,
                    "watchtable" => AllWatchTables(plc).FirstOrDefault(t => string.Equals(t.Table.Name, objectName, StringComparison.OrdinalIgnoreCase)).Table,
                    "type" => plc.TypeGroup.Types.Find(objectName),
                    _ => throw new ArgumentException($"Unsupported objectKind '{objectKind}'. Use block, tagtable, watchtable, or type."),
                };

                if (target == null)
                    throw new PortalException(PortalErrorCode.NotFound, $"{objectKind} '{objectName}' not found in '{softwarePath}'.");

                var show = target.GetType().GetMethod("ShowInEditor", Type.EmptyTypes)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"{objectKind} '{objectName}' does not support ShowInEditor() (requires TIA Portal UI mode).");

                show.Invoke(target, null);
                return JsonSerializer.Serialize(new
                {
                    softwarePath,
                    objectKind,
                    objectName,
                    openedInEditor = true,
                });
            });
        }
    }
}
