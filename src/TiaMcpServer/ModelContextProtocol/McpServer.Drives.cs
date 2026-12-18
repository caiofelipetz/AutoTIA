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
using System.ComponentModel;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        [McpServerTool(Name = "ListDriveDevices"), Description("[L2][Drives] List SINAMICS drive objects in the open project (requires Startdrive Openness).")]
        public static ResponseJsonReport ListDriveDevices()
        {
            try
            {
                return ResponseJsonReport.Success(Portal.ListDriveDevices());
            }
            catch (Exception ex)
            {
                throw new McpException($"ListDriveDevices failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "GetDriveParameters"), Description("[L2][Drives] Read SINAMICS drive parameters (optionally filtered by name/number).")]
        public static ResponseJsonReport GetDriveParameters(
            [Description("Drive device or item name")] string deviceName,
            [Description("Optional DriveObject name")] string? driveObjectName = null,
            [Description("Optional parameter name/number substring filter (e.g. 'p1082')")] string? parameterFilter = null,
            [Description("Max parameters to return")] int maxParams = 200)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.GetDriveParameters(deviceName, driveObjectName, parameterFilter, maxParams));
            }
            catch (Exception ex)
            {
                throw new McpException($"GetDriveParameters failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "SetDriveParameter"), Description("[L2][Drives][Write] Set a SINAMICS drive parameter value (e.g. 'p1082').")]
        public static ResponseJsonReport SetDriveParameter(
            [Description("Drive device or item name")] string deviceName,
            [Description("Parameter name (e.g. 'p1082')")] string parameterName,
            [Description("New value")] string value,
            [Description("Optional DriveObject name")] string? driveObjectName = null)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.SetDriveParameter(deviceName, parameterName, value, driveObjectName));
            }
            catch (Exception ex)
            {
                throw new McpException($"SetDriveParameter failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "GetDriveTelegrams"), Description("[L2][Drives] List PROFIdrive telegrams configured on a SINAMICS drive.")]
        public static ResponseJsonReport GetDriveTelegrams(
            [Description("Drive device or item name")] string deviceName,
            [Description("Optional DriveObject name")] string? driveObjectName = null)
        {
            try
            {
                return ResponseJsonReport.Success(Portal.GetDriveTelegrams(deviceName, driveObjectName));
            }
            catch (Exception ex)
            {
                throw new McpException($"GetDriveTelegrams failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
