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

using ModelContextProtocol;
using ModelContextProtocol.Server;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Schema;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        private static readonly Lazy<XmlSchemaSet?> CachedSchemaSet = new(LoadSimaticMlSchemaSet);

        private static string? FindSchemasDirectory()
        {
            var envDir = Environment.GetEnvironmentVariable("AUTOTIA_SCHEMAS_DIR")
                      ?? Environment.GetEnvironmentVariable("TIA_SCHEMAS_DIR");
            if (!string.IsNullOrWhiteSpace(envDir) && Directory.Exists(envDir) && Directory.GetFiles(envDir, "*.xsd").Length > 0)
                return envDir;

            var buildDir = typeof(McpServer).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => string.Equals(a.Key, "SimaticMlSchemasDir", StringComparison.OrdinalIgnoreCase))
                ?.Value;
            if (!string.IsNullOrWhiteSpace(buildDir) && Directory.Exists(buildDir) && Directory.GetFiles(buildDir, "*.xsd").Length > 0)
                return buildDir;

            var baseDir = AppContext.BaseDirectory;
            var candidates = new List<string>
            {
                Path.Combine(baseDir, "Schemas"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "Schemas")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "Schemas")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "Schemas")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "src", "TiaMcpServer", "Schemas")),
            };

            foreach (var pf in new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            })
            {
                if (string.IsNullOrWhiteSpace(pf)) continue;
                var automationDir = Path.Combine(pf, "Siemens", "Automation");
                if (!Directory.Exists(automationDir)) continue;

                foreach (var ver in new[] { "V21", "V20", "V19", "V18", "V17" })
                {
                    var portalDir = Path.Combine(automationDir, $"Portal {ver}");
                    if (!Directory.Exists(portalDir)) continue;
                    candidates.Add(Path.Combine(portalDir, "PublicAPI", ver, "Schemas"));
                    candidates.Add(Path.Combine(portalDir, "PublicAPI", "Schemas"));
                    candidates.Add(Path.Combine(portalDir, "Data", "Schemas"));
                    candidates.Add(Path.Combine(portalDir, "Bin", "Schemas"));
                }
            }

            foreach (var c in candidates)
            {
                if (Directory.Exists(c) && Directory.GetFiles(c, "*.xsd").Length > 0)
                    return c;
            }
            return null;
        }

        private static XmlSchemaSet? LoadSimaticMlSchemaSet()
        {
            var dir = FindSchemasDirectory();
            if (dir == null) return null;

            var set = new XmlSchemaSet();
            foreach (var xsd in Directory.GetFiles(dir, "*.xsd"))
            {
                try
                {
                    using var xr = XmlReader.Create(xsd, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
                    set.Add(null, xr);
                }
                catch
                {
                    // Skip any standalone XSD that fails to load individually
                }
            }
            set.Compile();
            return set;
        }

        [McpServerTool(Name = "ValidateSimaticMlXml"), Description(
            "[L1][PLC-Builders][Offline] Validate a SimaticML XML string or file against the official Siemens XSD schemas (v2â€“v5) before importing into TIA Portal.")]
        public static ResponseJsonReport ValidateSimaticMlXml(
            [Description("XML string or absolute path to a .xml file")] string xmlOrPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(xmlOrPath))
                    throw new ArgumentException("xmlOrPath is required.");

                string xmlContent = File.Exists(xmlOrPath)
                    ? File.ReadAllText(xmlOrPath)
                    : xmlOrPath;

                var schemas = CachedSchemaSet.Value
                    ?? throw new DirectoryNotFoundException(
                        "SimaticML Schemas directory not found. Set AUTOTIA_SCHEMAS_DIR or place Siemens .xsd schemas from your local TIA Portal installation into a 'Schemas' folder.");

                var errors = new List<JsonObject>();
                var warnings = new List<JsonObject>();

                var settings = new XmlReaderSettings
                {
                    ValidationType = ValidationType.Schema,
                    Schemas = schemas,
                    DtdProcessing = DtdProcessing.Prohibit
                };
                settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
                settings.ValidationEventHandler += (_, args) =>
                {
                    var entry = new JsonObject
                    {
                        ["severity"] = args.Severity.ToString(),
                        ["line"] = args.Exception?.LineNumber ?? 0,
                        ["position"] = args.Exception?.LinePosition ?? 0,
                        ["message"] = args.Message
                    };
                    if (args.Severity == XmlSeverityType.Error) errors.Add(entry);
                    else warnings.Add(entry);
                };

                using var sr = new StringReader(xmlContent);
                using var reader = XmlReader.Create(sr, settings);
                while (reader.Read()) { }

                var errArr = new JsonArray();
                foreach (var e in errors) errArr.Add(e);
                var warnArr = new JsonArray();
                foreach (var w in warnings) warnArr.Add(w);

                var result = new JsonObject
                {
                    ["valid"] = errors.Count == 0,
                    ["errorCount"] = errors.Count,
                    ["warningCount"] = warnings.Count,
                    ["errors"] = errArr,
                    ["warnings"] = warnArr
                };
                return ResponseJsonReport.Success(result.ToJsonString());
            }
            catch (Exception ex)
            {
                throw new McpException($"ValidateSimaticMlXml failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
