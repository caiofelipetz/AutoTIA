/*
 * MIT License
 *
 * Copyright (c) 2026 TiaMcpServer contributors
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

using ModelContextProtocol;
using ModelContextProtocol.Server;
using System;
using System.ComponentModel;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        [McpServerTool(Name = "ManageDeviceUsers"), Description("[L2][Security][Write] Read or manage CPU Webserver, SimpleWebserver (V18+), or OPC UA users. Defaults to dryRun=true for mutations.")]
        public static ResponseJsonReport ManageDeviceUsers(
            [Description("Device name or path")] string devicePath,
            [Description("Family: webserver | simpleWebserver | opcUa")] string family,
            [Description("Action: read | create | delete | setPassword | setPermissions | setActive | rename (default 'read')")] string action = "read",
            [Description("User name (required for write actions)")] string userName = "",
            [Description("Password (required for create / setPassword)")] string password = "",
            [Description("Optional permission flag names for webserver users")] string[]? permissions = null,
            [Description("Optional active flag for setActive")] bool? active = null,
            [Description("Optional new user name for rename")] string? newName = null,
            [Description("Optional specific DeviceItem name")] string? itemName = null,
            [Description("Preview without modifying project (default true)")] bool dryRun = true)
        {
            try { return ResponseJsonReport.Success(Portal.ManageDeviceUsers(devicePath, family, action, userName, password, permissions, active, newName, itemName, dryRun)); }
            catch (Exception ex) { throw new McpException($"ManageDeviceUsers failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "GetPgPcDiagnostic"), Description("[L1][System] Inspect Windows PG/PC Interface (S7ONLINE) registry keys and Simatic OAM LogDevices XML configuration.")]
        public static ResponseJsonReport GetPgPcDiagnostic()
        {
            try { return ResponseJsonReport.Success(Portal.GetPgPcDiagnostic()); }
            catch (Exception ex) { throw new McpException($"GetPgPcDiagnostic failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
