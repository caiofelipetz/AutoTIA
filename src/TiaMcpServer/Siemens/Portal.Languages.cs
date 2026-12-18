/*
 * MIT License
 *
 * Copyright (c) 2026 Łukasz Czarnacki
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
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        public string GetProjectLanguages()
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var settings = CurrentProject.LanguageSettings
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.LanguageSettings is unavailable.");

                var available = settings.Languages.Select(l => l.Culture.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
                var active = settings.ActiveLanguages.Select(l => l.Culture.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
                var editing = settings.EditingLanguage?.Culture?.Name;
                var reference = settings.ReferenceLanguage?.Culture?.Name;

                return JsonSerializer.Serialize(new
                {
                    project = CurrentProject.Name,
                    editingLanguage = editing,
                    referenceLanguage = reference,
                    activeLanguages = active,
                    availableCount = available.Length,
                    availableLanguages = available,
                });
            });
        }

        public string SetProjectLanguages(
            string[]? activeLanguages = null,
            string? editingLanguage = null,
            string? referenceLanguage = null)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                var settings = CurrentProject.LanguageSettings
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.LanguageSettings is unavailable.");

                Language ResolveLanguage(string culture)
                {
                    var ci = CultureInfo.GetCultureInfo(culture.Trim());
                    return settings.Languages.Find(ci)
                        ?? throw new ArgumentException($"Language '{culture}' is not supported by TIA Portal.");
                }

                if (activeLanguages != null && activeLanguages.Length > 0)
                {
                    var desired = new HashSet<string>(
                        activeLanguages.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => ResolveLanguage(s).Culture.Name),
                        StringComparer.OrdinalIgnoreCase);

                    foreach (var cultureName in desired)
                    {
                        var lang = ResolveLanguage(cultureName);
                        if (settings.ActiveLanguages.Find(lang.Culture) == null)
                            settings.ActiveLanguages.Add(lang);
                    }

                    // Deactivate active languages not in desired (except current editing/reference which TIA protects)
                    var toRemove = settings.ActiveLanguages
                        .Where(l => !desired.Contains(l.Culture.Name))
                        .ToList();
                    foreach (var lang in toRemove)
                    {
                        if (!string.Equals(lang.Culture.Name, settings.EditingLanguage?.Culture?.Name, StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(lang.Culture.Name, settings.ReferenceLanguage?.Culture?.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            settings.ActiveLanguages.Remove(lang);
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(editingLanguage))
                {
                    var lang = ResolveLanguage(editingLanguage);
                    if (settings.ActiveLanguages.Find(lang.Culture) == null)
                        settings.ActiveLanguages.Add(lang);
                    settings.EditingLanguage = lang;
                }

                if (!string.IsNullOrWhiteSpace(referenceLanguage))
                {
                    var lang = ResolveLanguage(referenceLanguage);
                    if (settings.ActiveLanguages.Find(lang.Culture) == null)
                        settings.ActiveLanguages.Add(lang);
                    settings.ReferenceLanguage = lang;
                }

                return GetProjectLanguages();
            });
        }

        public string GetProjectHistory(int maxEntries = 200)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");

                int cap = Math.Max(1, Math.Min(maxEntries, 1000));
                var items = new List<object>();
                bool truncated = false;
                foreach (var entry in CurrentProject.HistoryEntries)
                {
                    if (items.Count >= cap)
                    {
                        truncated = true;
                        break;
                    }
                    items.Add(new { text = entry.Text, dateTime = entry.DateTime });
                }

                return JsonSerializer.Serialize(new
                {
                    project = CurrentProject.Name,
                    count = items.Count,
                    truncated,
                    entries = items,
                });
            });
        }

        public string ExportProjectTexts(string filePath, string sourceCulture, string targetCulture)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                if (string.IsNullOrWhiteSpace(filePath))
                    throw new ArgumentException("filePath is required.");

                var file = new FileInfo(Path.GetFullPath(filePath));
                file.Directory?.Create();
                var source = CultureInfo.GetCultureInfo(sourceCulture.Trim());
                var target = CultureInfo.GetCultureInfo(targetCulture.Trim());

                var sig = new[] { typeof(FileInfo), typeof(CultureInfo), typeof(CultureInfo) };
                var method = CurrentProject.GetType().GetMethod("ExportProjectTexts", sig)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.ExportProjectTexts is not available in this TIA version.");

                method.Invoke(CurrentProject, new object[] { file, source, target });
                file.Refresh();

                return JsonSerializer.Serialize(new
                {
                    project = CurrentProject.Name,
                    filePath = file.FullName,
                    exists = file.Exists,
                    sizeBytes = file.Exists ? file.Length : 0,
                    sourceCulture = source.Name,
                    targetCulture = target.Name,
                });
            });
        }

        public string ImportProjectTexts(string filePath, bool updateSourceLanguage = false)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                if (string.IsNullOrWhiteSpace(filePath))
                    throw new ArgumentException("filePath is required.");

                var file = new FileInfo(Path.GetFullPath(filePath));
                if (!file.Exists)
                    throw new FileNotFoundException($"Project text import file not found: {file.FullName}");

                var sig = new[] { typeof(FileInfo), typeof(bool) };
                var method = CurrentProject.GetType().GetMethod("ImportProjectTexts", sig)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Project.ImportProjectTexts is not available in this TIA version.");

                var result = method.Invoke(CurrentProject, new object[] { file, updateSourceLanguage });
                var state = result?.GetType().GetProperty("State")?.GetValue(result)?.ToString();
                var logPath = (result?.GetType().GetProperty("Path")?.GetValue(result) as FileInfo)?.FullName;

                return JsonSerializer.Serialize(new
                {
                    project = CurrentProject.Name,
                    filePath = file.FullName,
                    updateSourceLanguage,
                    state = state ?? "Completed",
                    logPath,
                });
            });
        }
    }
}
