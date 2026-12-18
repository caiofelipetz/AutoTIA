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

using ModelContextProtocol;
using ModelContextProtocol.Server;
using System;
using System.ComponentModel;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        [McpServerTool(Name = "ManageIoSystem"), Description("[L2][Network][Write] Read, create, or connect a PROFINET IO-System on a device NetworkInterface.")]
        public static ResponseJsonReport ManageIoSystem(
            [Description("Device name or path")] string devicePath,
            [Description("Action: read | create | connect (default 'read')")] string action = "read",
            [Description("IO-System name (for create/connect)")] string ioSystemName = "",
            [Description("Optional subnet name")] string? subnetName = null,
            [Description("Optional NetworkInterface DeviceItem name")] string? itemName = null)
        {
            try { return ResponseJsonReport.Success(Portal.ManageIoSystem(devicePath, action, ioSystemName, subnetName, itemName)); }
            catch (Exception ex) { throw new McpException($"ManageIoSystem failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ConnectPortInterconnection"), Description("[L2][Network][Write] Connect or disconnect two hardware NetworkPort DeviceItems for PROFINET topology.")]
        public static ResponseJsonReport ConnectPortInterconnection(
            [Description("Source device name or path")] string sourceDevicePath,
            [Description("Source port DeviceItem name")] string sourceItemName,
            [Description("Target device name or path")] string targetDevicePath,
            [Description("Target port DeviceItem name")] string targetItemName,
            [Description("Disconnect instead of connect (default false)")] bool disconnect = false)
        {
            try { return ResponseJsonReport.Success(Portal.ConnectPortInterconnection(sourceDevicePath, sourceItemName, targetDevicePath, targetItemName, disconnect)); }
            catch (Exception ex) { throw new McpException($"ConnectPortInterconnection failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ListTransferAreas"), Description("[L1][Network] List PN/PN Coupler or I-Device TransferAreas on a device NetworkInterface.")]
        public static ResponseJsonReport ListTransferAreas(
            [Description("Device name or path")] string devicePath,
            [Description("Optional DeviceItem name")] string? itemName = null)
        {
            try { return ResponseJsonReport.Success(Portal.ListTransferAreas(devicePath, itemName)); }
            catch (Exception ex) { throw new McpException($"ListTransferAreas failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "ConfigureDeviceChannel"), Description("[L2][Hardware][Write] Configure a channel attribute on an analog or digital I/O module DeviceItem.")]
        public static ResponseJsonReport ConfigureDeviceChannel(
            [Description("Device name or path")] string devicePath,
            [Description("Module DeviceItem name")] string itemName,
            [Description("Zero-based channel index")] int channelIndex,
            [Description("Channel attribute name")] string attributeName,
            [Description("New attribute value text")] string valueText)
        {
            try { return ResponseJsonReport.Success(Portal.ConfigureDeviceChannel(devicePath, itemName, channelIndex, attributeName, valueText)); }
            catch (Exception ex) { throw new McpException($"ConfigureDeviceChannel failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }

        [McpServerTool(Name = "MoveCopyDeviceItem"), Description("[L2][Hardware][Write] Move or copy a pluggable DeviceItem to another slot on a rack/rail.")]
        public static ResponseJsonReport MoveCopyDeviceItem(
            [Description("Device name or path")] string devicePath,
            [Description("Source DeviceItem name")] string itemName,
            [Description("Target parent rack/rail DeviceItem name")] string targetParentItemName,
            [Description("Target slot/position number")] int targetPositionNumber,
            [Description("Copy instead of move (default false)")] bool copyInsteadOfMove = false)
        {
            try { return ResponseJsonReport.Success(Portal.MoveCopyDeviceItem(devicePath, itemName, targetParentItemName, targetPositionNumber, copyInsteadOfMove)); }
            catch (Exception ex) { throw new McpException($"MoveCopyDeviceItem failed: {ex.Message}", ex, McpErrorCode.InternalError); }
        }
    }
}
