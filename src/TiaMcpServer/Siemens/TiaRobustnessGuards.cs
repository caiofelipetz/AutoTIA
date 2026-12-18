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

using Microsoft.Extensions.Logging;
using Siemens.Engineering;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace TiaMcpServer.Siemens
{
    /// <summary>
    /// Version-safe robustness guards for TIA Portal V17-V21:
    /// 1) Reject opening .apXX/.zapXX/.alXX/.zalXX files newer than the connected TIA Portal major version.
    /// 2) Validate Classic HMI XML against known process-crashing elements (Hmi.Screen.Circle Width != Height).
    /// 3) Attach TiaPortal.Confirmation and TiaPortal.Notification handlers to avoid headless hangs.
    /// </summary>
    internal static class TiaRobustnessGuards
    {
        private static readonly Regex VersionedArchiveRegex = new Regex(
            @"\.(?:z?ap|z?al|als)(?<major>\d{2})$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly ConditionalWeakTable<TiaPortal, object> AttachedPortals =
            new ConditionalWeakTable<TiaPortal, object>();

        internal static void CheckFileNotNewerThanPortal(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            int portalMajor = Engineering.TiaMajorVersion;
            if (portalMajor <= 0) return;

            var ext = Path.GetExtension(path.Trim());
            var m = VersionedArchiveRegex.Match(ext);
            if (m.Success && int.TryParse(m.Groups["major"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int fileMajor))
            {
                if (fileMajor > portalMajor)
                {
                    throw new PortalException(
                        PortalErrorCode.NotSupportedOnVersion,
                        $"Project/library '{Path.GetFileName(path)}' targets TIA Portal V{fileMajor}, which is newer than the connected TIA Portal V{portalMajor}. Open it in TIA Portal V{fileMajor} or newer.");
                }
            }
        }

        internal static IReadOnlyList<string> FindClassicHmiCircleCrashProblems(string xml)
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(xml)) return problems;

            XDocument document;
            try
            {
                document = XDocument.Parse(xml);
            }
            catch (XmlException ex)
            {
                return new[] { "Malformed Classic HMI XML: " + ex.Message };
            }

            foreach (var circle in document.Descendants().Where(e => e.Name.LocalName == "Hmi.Screen.Circle"))
            {
                var attrs = circle.Element("AttributeList");
                var width = attrs?.Element("Width")?.Value?.Trim();
                var height = attrs?.Element("Height")?.Value?.Trim();
                if (!string.IsNullOrEmpty(width) && !string.IsNullOrEmpty(height) &&
                    !string.Equals(width, height, StringComparison.Ordinal))
                {
                    var name = attrs?.Element("ObjectName")?.Value ?? "(unnamed)";
                    problems.Add($"Classic HMI Circle '{name}' has Width={width} and Height={height}; Height must equal Width to prevent TIA Portal from crashing on import.");
                }
            }

            return problems;
        }

        internal static void AttachPortalDialogHandlers(TiaPortal? portal, ILogger? logger)
        {
            if (portal == null) return;
            if (AttachedPortals.TryGetValue(portal, out _)) return;
            AttachedPortals.Add(portal, new object());

            try
            {
                portal.Confirmation += (_, args) =>
                {
                    try
                    {
                        var text = args?.ToString() ?? "Confirmation";
                        logger?.LogInformation("TIA Openness Confirmation dialog: {Text}", text);
                        if (args != null)
                        {
                            var prop = args.GetType().GetProperty("Result");
                            if (prop != null && prop.CanWrite && prop.PropertyType.IsEnum)
                            {
                                foreach (var preferred in new[] { "Yes", "Continue", "Ok" })
                                {
                                    if (Enum.GetNames(prop.PropertyType).Contains(preferred))
                                    {
                                        prop.SetValue(args, Enum.Parse(prop.PropertyType, preferred));
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        logger?.LogDebug(ex, "Confirmation handler error");
                    }
                };

                portal.Notification += (_, args) =>
                {
                    try
                    {
                        logger?.LogDebug("TIA Openness Notification: {Notification}", args?.ToString() ?? "");
                    }
                    catch { }
                };
            }
            catch (Exception ex)
            {
                logger?.LogDebug(ex, "Could not attach TiaPortal dialog handlers");
            }
        }
    }
}
