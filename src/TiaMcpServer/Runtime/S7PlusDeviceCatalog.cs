/*
 * MIT License
 *
 * Device catalog & MLFB order-number lookup ported from gijzelaerr/s7commplus (devices.py).
 * Copyright (c) s7commplus contributors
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

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TiaMcpServer.Runtime
{
    public sealed class S7PlusDeviceInfo
    {
        public string DeviceString { get; set; } = "";
        public string OrderNumber { get; set; } = "";
        public string Firmware { get; set; } = "";
        public string? Name { get; set; }
        public string? Family { get; set; }
    }

    /// <summary>
    /// Maps Siemens MLFB order numbers to human-readable S7-1200/1500 module names and controller families.
    /// </summary>
    public static class S7PlusDeviceCatalog
    {
        private static readonly Regex SpOrSoftwareCpuRegex = new(@"\b1\d{3}SP|\b15\d\dS\b", RegexOptions.Compiled);

        private static readonly Dictionary<string, string> DeviceNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["6AG1 212-1AE40-2XB0"] = "CPU 1212C DC/DC/DC SIPLUS",
            ["6AG1 212-1AE40-4XB0"] = "CPU 1212C DC/DC/DC SIPLUS",
            ["6AG1 212-1BE40-2XB0"] = "CPU 1212C AC/DC/Rly SIPLUS",
            ["6AG1 212-1BE40-4XB0"] = "CPU 1212C AC/DC/Rly SIPLUS",
            ["6AG1 212-1HE40-2XB0"] = "CPU 1212C DC/DC/Rly SIPLUS",
            ["6AG1 212-1HE40-4XB0"] = "CPU 1212C DC/DC/Rly SIPLUS",
            ["6AG1 214-1AG40-2XB0"] = "CPU 1214C DC/DC/DC SIPLUS",
            ["6AG1 214-1AG40-4XB0"] = "CPU 1214C DC/DC/DC SIPLUS",
            ["6AG1 214-1AG40-5XB0"] = "CPU 1214C DC/DC/DC SIPLUS",
            ["6AG1 214-1BG40-2XB0"] = "CPU 1214C AC/DC/Rly SIPLUS",
            ["6AG1 214-1BG40-4XB0"] = "CPU 1214C AC/DC/Rly SIPLUS",
            ["6AG1 214-1BG40-5XB0"] = "CPU 1214C AC/DC/Rly SIPLUS",
            ["6AG1 214-1HG40-2XB0"] = "CPU 1214C DC/DC/Rly SIPLUS",
            ["6AG1 214-1HG40-4XB0"] = "CPU 1214C DC/DC/Rly SIPLUS",
            ["6AG1 214-1HG40-5XB0"] = "CPU 1214C DC/DC/Rly SIPLUS",
            ["6AG1 215-1AG40-2XB0"] = "CPU 1215C DC/DC/DC SIPLUS",
            ["6AG1 215-1AG40-4XB0"] = "CPU 1215C DC/DC/DC SIPLUS",
            ["6AG1 215-1AG40-5XB0"] = "CPU 1215C DC/DC/DC SIPLUS",
            ["6AG1 215-1BG40-2XB0"] = "CPU 1215C AC/DC/Rly SIPLUS",
            ["6AG1 215-1BG40-4XB0"] = "CPU 1215C AC/DC/Rly SIPLUS",
            ["6AG1 215-1BG40-5XB0"] = "CPU 1215C AC/DC/Rly SIPLUS",
            ["6AG1 215-1HG40-2XB0"] = "CPU 1215C DC/DC/Rly SIPLUS",
            ["6AG1 215-1HG40-4XB0"] = "CPU 1215C DC/DC/Rly SIPLUS",
            ["6AG1 215-1HG40-5XB0"] = "CPU 1215C DC/DC/Rly SIPLUS",
            ["6AG1 511-1AK00-2AB0"] = "CPU 1511-1 PN SIPLUS",
            ["6AG1 511-1AK00-7AB0"] = "CPU 1511-1 PN SIPLUS",
            ["6AG1 513-1AL00-2AB0"] = "CPU 1513-1 PN SIPLUS",
            ["6AG1 513-1AL00-7AB0"] = "CPU 1513-1 PN SIPLUS",
            ["6AG1 516-3AN00-2AB0"] = "CPU 1516-3 PN/DP SIPLUS",
            ["6AG1 516-3AN00-7AB0"] = "CPU 1516-3 PN/DP SIPLUS",
            ["6ES7 211-1AD30-0XB0"] = "CPU 1211C DC/DC/DC",
            ["6ES7 211-1AE31-0XB0"] = "CPU 1211C DC/DC/DC",
            ["6ES7 211-1AE40-0XB0"] = "CPU 1211C DC/DC/DC",
            ["6ES7 211-1BD30-0XB0"] = "CPU 1211C AC/DC/Rly",
            ["6ES7 211-1BE31-0XB0"] = "CPU 1211C AC/DC/Rly",
            ["6ES7 211-1BE40-0XB0"] = "CPU 1211C AC/DC/Rly",
            ["6ES7 211-1HD30-0XB0"] = "CPU 1211C DC/DC/Rly",
            ["6ES7 211-1HE31-0XB0"] = "CPU 1211C DC/DC/Rly",
            ["6ES7 211-1HE40-0XB0"] = "CPU 1211C DC/DC/Rly",
            ["6ES7 212-1AD30-0XB0"] = "CPU 1212C DC/DC/DC",
            ["6ES7 212-1AE31-0XB0"] = "CPU 1212C DC/DC/DC",
            ["6ES7 212-1AE40-0XB0"] = "CPU 1212C DC/DC/DC",
            ["6ES7 212-1BD30-0XB0"] = "CPU 1212C AC/DC/Rly",
            ["6ES7 212-1BE31-0XB0"] = "CPU 1212C AC/DC/Rly",
            ["6ES7 212-1BE40-0XB0"] = "CPU 1212C AC/DC/Rly",
            ["6ES7 212-1HD30-0XB0"] = "CPU 1212C DC/DC/Rly",
            ["6ES7 212-1HE31-0XB0"] = "CPU 1212C DC/DC/Rly",
            ["6ES7 212-1HE40-0XB0"] = "CPU 1212C DC/DC/Rly",
            ["6ES7 214-1AE30-0XB0"] = "CPU 1214C DC/DC/DC",
            ["6ES7 214-1AF40-0XB0"] = "CPU 1214FC DC/DC/DC",
            ["6ES7 214-1AG31-0XB0"] = "CPU 1214C DC/DC/DC",
            ["6ES7 214-1AG40-0XB0"] = "CPU 1214C DC/DC/DC",
            ["6ES7 214-1BE30-0XB0"] = "CPU 1214C AC/DC/Rly",
            ["6ES7 214-1BG31-0XB0"] = "CPU 1214C AC/DC/Rly",
            ["6ES7 214-1BG40-0XB0"] = "CPU 1214C AC/DC/Rly",
            ["6ES7 214-1HE30-0XB0"] = "CPU 1214C DC/DC/Rly",
            ["6ES7 214-1HF40-0XB0"] = "CPU 1214FC DC/DC/RLY",
            ["6ES7 214-1HG31-0XB0"] = "CPU 1214C DC/DC/Rly",
            ["6ES7 214-1HG40-0XB0"] = "CPU 1214C DC/DC/Rly",
            ["6ES7 215-1AF40-0XB0"] = "CPU 1215FC DC/DC/DC",
            ["6ES7 215-1AG31-0XB0"] = "CPU 1215C DC/DC/DC",
            ["6ES7 215-1AG40-0XB0"] = "CPU 1215C DC/DC/DC",
            ["6ES7 215-1BG31-0XB0"] = "CPU 1215C AC/DC/Rly",
            ["6ES7 215-1BG40-0XB0"] = "CPU 1215C AC/DC/Rly",
            ["6ES7 215-1HF40-0XB0"] = "CPU 1215FC DC/DC/RLY",
            ["6ES7 215-1HG31-0XB0"] = "CPU 1215C DC/DC/Rly",
            ["6ES7 215-1HG40-0XB0"] = "CPU 1215C DC/DC/Rly",
            ["6ES7 217-1AG40-0XB0"] = "CPU 1217C DC/DC/DC",
            ["6ES7 510-1DJ00-0AB0"] = "CPU 1510SP-1 PN",
            ["6ES7 510-1DJ01-0AB0"] = "CPU 1510SP-1 PN",
            ["6ES7 510-1SJ00-0AB0"] = "CPU 1510SP F-1 PN",
            ["6ES7 510-1SJ01-0AB0"] = "CPU 1510SP F-1 PN",
            ["6ES7 511-1AK00-0AB0"] = "CPU 1511-1 PN",
            ["6ES7 511-1AK01-0AB0"] = "CPU 1511-1 PN",
            ["6ES7 511-1CK00-0AB0"] = "CPU 1511C-1 PN",
            ["6ES7 511-1FK00-0AB0"] = "CPU 1511F-1 PN",
            ["6ES7 511-1FK01-0AB0"] = "CPU 1511F-1 PN",
            ["6ES7 512-1CK00-0AB0"] = "CPU 1512C-1 PN",
            ["6ES7 512-1DK00-0AB0"] = "CPU 1512SP-1 PN",
            ["6ES7 512-1DK01-0AB0"] = "CPU 1512SP-1 PN",
            ["6ES7 512-1SK00-0AB0"] = "CPU 1512SP F-1 PN",
            ["6ES7 512-1SK01-0AB0"] = "CPU 1512SP F-1 PN",
            ["6ES7 512-1SM03-0AB0"] = "CPU 1512SP F-1 PN",
            ["6ES7 513-1AL00-0AB0"] = "CPU 1513-1 PN",
            ["6ES7 513-1AL01-0AB0"] = "CPU 1513-1 PN",
            ["6ES7 513-1FL00-0AB0"] = "CPU 1513F-1 PN",
            ["6ES7 513-1FL01-0AB0"] = "CPU 1513F-1 PN",
            ["6ES7 515-2AM00-0AB0"] = "CPU 1515-2 PN",
            ["6ES7 515-2AM01-0AB0"] = "CPU 1515-2 PN",
            ["6ES7 515-2FM00-0AB0"] = "CPU 1515F-2 PN",
            ["6ES7 515-2FM01-0AB0"] = "CPU 1515F-2 PN",
            ["6ES7 516-3AN00-0AB0"] = "CPU 1516-3 PN/DP",
            ["6ES7 516-3AN01-0AB0"] = "CPU 1516-3 PN/DP",
            ["6ES7 516-3FN00-0AB0"] = "CPU 1516F-3 PN/DP",
            ["6ES7 516-3FN01-0AB0"] = "CPU 1516F-3 PN/DP",
            ["6ES7 517-3AP00-0AB0"] = "CPU 1517-3 PN/DP",
            ["6ES7 517-3FP00-0AB0"] = "CPU 1517F-3 PN/DP",
            ["6ES7 518-4AP00-0AB0"] = "CPU 1518-4 PN/DP",
            ["6ES7 518-4FP00-0AB0"] = "CPU 1518F-4 PN/DP",
            ["6ES7 672-5AC00-0YA0"] = "CPU 1505S",
            ["6ES7 672-7AC00-0YA0"] = "CPU 1507S",
            ["6ES7 677-2AA30-0AA0"] = "CPU 1515SP PC",
            ["6ES7 841-0CC05-0YA5"] = "CPU 841 (PLCSIM)",
            ["6ES7 SIM-01200-VPLC"] = "CPU-1200 Simulation",
            ["6ES7 SIM-01500-VPLC"] = "CPU-1500 Simulation",
            ["6ES7 SIM-ET200-VPLC"] = "CPU-ET200SP Simulation",
        };

        public static string? DeviceName(string? orderNumberOrPaom)
        {
            if (string.IsNullOrWhiteSpace(orderNumberOrPaom)) return null;
            string key = orderNumberOrPaom!.Trim();
            if (key.Contains(';'))
            {
                var fields = key.Split(';');
                if (fields.Length >= 2) key = fields[1].Trim();
            }
            return DeviceNames.TryGetValue(key, out var name) ? name : null;
        }

        public static string? DeviceFamily(string? orderNumberOrPaom)
        {
            string? name = DeviceName(orderNumberOrPaom);
            if (name == null) return null;
            string upper = name.ToUpperInvariant();
            if (upper.Contains("ET200")) return "et200";
            if (upper.Contains("SIM") || upper.Contains("PLCSIM") || upper.Contains("SIMULATION")) return "plcsim";
            if (SpOrSoftwareCpuRegex.IsMatch(upper)) return "s7-1500-sp";
            if (upper.Contains("CPU 15")) return "s7-1500";
            if (upper.Contains("CPU 12")) return "s7-1200";
            return null;
        }

        public static S7PlusDeviceInfo? ParseDeviceString(string? deviceString)
        {
            if (string.IsNullOrWhiteSpace(deviceString)) return null;
            var fields = deviceString!.Split(';');
            if (fields.Length < 3) return null;
            string order = fields[1].Trim();
            if (string.IsNullOrEmpty(order)) return null;
            string fw = fields[fields.Length - 1].Trim();
            return new S7PlusDeviceInfo
            {
                DeviceString = deviceString,
                OrderNumber = order,
                Firmware = fw,
                Name = DeviceName(order),
                Family = DeviceFamily(order)
            };
        }

        /// <summary>True when a TIA type identifier / order number clearly indicates classic S7-300/400 (not S7CommPlus).</summary>
        public static bool IsClassicS7OrderOrType(string? typeIdentifierOrOrder)
        {
            if (string.IsNullOrWhiteSpace(typeIdentifierOrOrder)) return false;
            string s = typeIdentifierOrOrder!.Trim().ToUpperInvariant();
            return s.Contains("6ES7 3") || s.Contains("6ES73") || s.Contains("6ES7 4") || s.Contains("6ES74")
                || s.Contains("CPU 3") || s.Contains("CPU 4") || s.Contains("S7-300") || s.Contains("S7-400");
        }
    }
}
