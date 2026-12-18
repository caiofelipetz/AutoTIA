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
using Siemens.Engineering.HW;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        private object? FindNetworkInterfaceOnDevice(Device device, string? itemName = null)
        {
            foreach (var item in WalkDeviceItems(device.DeviceItems))
            {
                if (!string.IsNullOrWhiteSpace(itemName)
                    && !string.Equals(item.Name, itemName, StringComparison.OrdinalIgnoreCase))
                    continue;
                var ni = TryGetServiceByTypeName(item, "Siemens.Engineering.HW.Features.NetworkInterface, Siemens.Engineering");
                if (ni != null) return ni;
            }
            return null;
        }

        private DeviceItem? FindDeviceItemByName(Device device, string itemName)
        {
            foreach (var item in WalkDeviceItems(device.DeviceItems))
            {
                if (string.Equals(item.Name, itemName, StringComparison.OrdinalIgnoreCase))
                    return item;
            }
            return null;
        }

        public string ManageIoSystem(string devicePath, string action = "read", string ioSystemName = "", string? subnetName = null, string? itemName = null)
        {
            return RunOnSta(() =>
            {
                if (CurrentProject == null)
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is currently open.");
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");

                var ni = FindNetworkInterfaceOnDevice(device, itemName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"NetworkInterface not found on '{devicePath}'.");

                var ioControllers = TryGetPropertyValue(ni, "IoControllers") as IEnumerable;
                var ioConnectors = TryGetPropertyValue(ni, "IoConnectors") as IEnumerable;

                string act = (action ?? "read").Trim().ToLowerInvariant();
                if (act == "read")
                {
                    var controllers = new List<object>();
                    if (ioControllers != null)
                    {
                        foreach (var c in ioControllers)
                        {
                            var ioSys = TryGetPropertyValue(c, "IoSystem");
                            controllers.Add(new
                            {
                                name = TryGetPropertyValue(c, "Name")?.ToString(),
                                ioSystemName = TryGetPropertyValue(ioSys, "Name")?.ToString(),
                            });
                        }
                    }
                    var connectors = new List<object>();
                    if (ioConnectors != null)
                    {
                        foreach (var c in ioConnectors)
                        {
                            var ioSys = TryGetPropertyValue(c, "ConnectedToIoSystem");
                            connectors.Add(new
                            {
                                name = TryGetPropertyValue(c, "Name")?.ToString(),
                                connectedToIoSystem = TryGetPropertyValue(ioSys, "Name")?.ToString(),
                            });
                        }
                    }
                    return JsonSerializer.Serialize(new { devicePath, controllers, connectors });
                }

                if (act == "create")
                {
                    object? ctrl = ioControllers?.Cast<object>().FirstOrDefault()
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"No IoController found on '{devicePath}'.");
                    var createM = ctrl.GetType().GetMethod("CreateIoSystem", new[] { typeof(string) })
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "IoController.CreateIoSystem(string) not found.");
                    var created = createM.Invoke(ctrl, new object[] { string.IsNullOrWhiteSpace(ioSystemName) ? "PROFINET IO-System" : ioSystemName });
                    return JsonSerializer.Serialize(new { action = "create", ioSystemName = TryGetPropertyValue(created, "Name")?.ToString(), status = "ok" });
                }

                if (act == "connect")
                {
                    object? conn = ioConnectors?.Cast<object>().FirstOrDefault()
                        ?? throw new PortalException(PortalErrorCode.NotFound, $"No IoConnector found on '{devicePath}'.");
                    object? targetIoSys = null;
                    foreach (var d in CurrentProject.Devices)
                    {
                        var dni = FindNetworkInterfaceOnDevice(d);
                        if (dni == null) continue;
                        if (TryGetPropertyValue(dni, "IoControllers") is IEnumerable ctrls)
                        {
                            foreach (var c in ctrls)
                            {
                                var sys = TryGetPropertyValue(c, "IoSystem");
                                if (sys != null && (string.IsNullOrWhiteSpace(ioSystemName) || string.Equals(TryGetPropertyValue(sys, "Name")?.ToString(), ioSystemName, StringComparison.OrdinalIgnoreCase)))
                                {
                                    targetIoSys = sys;
                                    break;
                                }
                            }
                        }
                        if (targetIoSys != null) break;
                    }
                    if (targetIoSys == null)
                        throw new PortalException(PortalErrorCode.NotFound, $"IoSystem '{ioSystemName}' not found in project.");

                    var connectM = conn.GetType().GetMethod("ConnectToIoSystem", new[] { targetIoSys.GetType() })
                        ?? conn.GetType().GetMethods().FirstOrDefault(m => m.Name == "ConnectToIoSystem" && m.GetParameters().Length == 1)
                        ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "IoConnector.ConnectToIoSystem not found.");
                    connectM.Invoke(conn, new[] { targetIoSys });
                    return JsonSerializer.Serialize(new { action = "connect", devicePath, ioSystemName = TryGetPropertyValue(targetIoSys, "Name")?.ToString(), status = "ok" });
                }

                _ = subnetName;
                throw new ArgumentException($"Unsupported action '{action}'. Use read, create, or connect.");
            });
        }

        public string ConnectPortInterconnection(string sourceDevicePath, string sourceItemName, string targetDevicePath, string targetItemName, bool disconnect = false)
        {
            return RunOnSta(() =>
            {
                var srcDev = GetDevice(sourceDevicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Source device '{sourceDevicePath}' not found.");
                var dstDev = GetDevice(targetDevicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Target device '{targetDevicePath}' not found.");

                var srcItem = FindDeviceItemByName(srcDev, sourceItemName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Source item '{sourceItemName}' not found.");
                var dstItem = FindDeviceItemByName(dstDev, targetItemName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Target item '{targetItemName}' not found.");

                var srcPort = TryGetServiceByTypeName(srcItem, "Siemens.Engineering.HW.Features.NetworkPort, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"NetworkPort service not found on '{sourceItemName}'.");
                var dstPort = TryGetServiceByTypeName(dstItem, "Siemens.Engineering.HW.Features.NetworkPort, Siemens.Engineering")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"NetworkPort service not found on '{targetItemName}'.");

                var connectedPorts = TryGetPropertyValue(srcPort, "ConnectedPorts")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "NetworkPort.ConnectedPorts not found.");

                string methodName = disconnect ? "Disconnect" : "Connect";
                var m = connectedPorts.GetType().GetMethod(methodName, new[] { dstPort.GetType() })
                    ?? connectedPorts.GetType().GetMethods().FirstOrDefault(x => x.Name == methodName && x.GetParameters().Length == 1)
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"ConnectedPorts.{methodName} not found.");
                m.Invoke(connectedPorts, new[] { dstPort });

                return JsonSerializer.Serialize(new
                {
                    action = disconnect ? "disconnect" : "connect",
                    source = $"{sourceDevicePath}/{sourceItemName}",
                    target = $"{targetDevicePath}/{targetItemName}",
                    status = "ok",
                });
            });
        }

        public string ListTransferAreas(string devicePath, string? itemName = null)
        {
            return RunOnSta(() =>
            {
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");
                var ni = FindNetworkInterfaceOnDevice(device, itemName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"NetworkInterface not found on '{devicePath}'.");

                var areas = TryGetPropertyValue(ni, "TransferAreas") as IEnumerable;
                var list = new List<object>();
                if (areas != null)
                {
                    foreach (var a in areas)
                    {
                        if (a == null) continue;
                        list.Add(new
                        {
                            name = TryGetPropertyValue(a, "Name")?.ToString(),
                            type = TryGetPropertyValue(a, "Type")?.ToString(),
                            direction = TryGetPropertyValue(a, "Direction")?.ToString(),
                            localToPartnerLength = TryGetPropertyValue(a, "LocalToPartnerLength"),
                            partnerToLocalLength = TryGetPropertyValue(a, "PartnerToLocalLength"),
                        });
                    }
                }
                return JsonSerializer.Serialize(new { devicePath, count = list.Count, transferAreas = list });
            });
        }

        public string ConfigureDeviceChannel(string devicePath, string itemName, int channelIndex, string attributeName, string valueText)
        {
            return RunOnSta(() =>
            {
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");
                var item = FindDeviceItemByName(device, itemName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"DeviceItem '{itemName}' not found on '{devicePath}'.");

                var channels = TryGetPropertyValue(item, "Channels") as IList
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"DeviceItem '{itemName}' does not expose Channels.");
                if (channelIndex < 0 || channelIndex >= channels.Count)
                    throw new ArgumentOutOfRangeException(nameof(channelIndex), $"Channel index {channelIndex} out of range (0..{channels.Count - 1}).");

                var ch = channels[channelIndex] as IEngineeringObject
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, "Channel is not an IEngineeringObject.");

                object? oldVal = null;
                try { oldVal = ch.GetAttribute(attributeName); } catch { }
                object coerced = CoerceToSample(oldVal, valueText);
                ch.SetAttribute(attributeName, coerced);
                var readBack = ch.GetAttribute(attributeName);

                return JsonSerializer.Serialize(new
                {
                    devicePath,
                    itemName,
                    channelIndex,
                    attributeName,
                    previousValue = oldVal?.ToString(),
                    value = readBack?.ToString(),
                });
            });
        }

        public string MoveCopyDeviceItem(string devicePath, string itemName, string targetParentItemName, int targetPositionNumber, bool copyInsteadOfMove = false)
        {
            return RunOnSta(() =>
            {
                var device = GetDevice(devicePath)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Device '{devicePath}' not found.");
                var item = FindDeviceItemByName(device, itemName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"DeviceItem '{itemName}' not found.");
                var targetParent = FindDeviceItemByName(device, targetParentItemName)
                    ?? throw new PortalException(PortalErrorCode.NotFound, $"Target parent '{targetParentItemName}' not found.");

                string typeId = TryGetAttributeString(item, "TypeIdentifier")
                    ?? throw new PortalException(PortalErrorCode.NotSupportedOnVersion, $"Could not read TypeIdentifier of '{itemName}'.");

                if (!targetParent.CanPlugNew(typeId, item.Name, targetPositionNumber))
                    throw new PortalException(PortalErrorCode.InvalidArgument, $"Cannot plug '{typeId}' into '{targetParentItemName}' at slot {targetPositionNumber}.");

                string origName = item.Name;
                if (!copyInsteadOfMove)
                    item.Delete();

                var plugged = targetParent.PlugNew(typeId, copyInsteadOfMove ? $"{origName}_Copy" : origName, targetPositionNumber);
                return JsonSerializer.Serialize(new
                {
                    devicePath,
                    action = copyInsteadOfMove ? "copy" : "move",
                    name = plugged.Name,
                    targetParentItemName,
                    targetPositionNumber,
                });
            });
        }
    }
}
