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
using System.Text.Json;
using System.Xml.Linq;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        [McpServerTool(Name = "GenerateIndustrialPattern"), Description("[L2][PLC-Builders][Offline] Generate a complete industrial pattern bundle (SCL FB + Instance DB + HMI alarm tags) for 'MotorDOL', 'Valve2Pos', or 'AnalogInput', ready to import into TIA V19/V20.")]
        public static ResponseJsonReport GenerateIndustrialPattern(
            [Description("Pattern name: MotorDOL | Valve2Pos | AnalogInput")] string pattern,
            [Description("Instance prefix / tag name (e.g. 'M101')")] string instanceName,
            [Description("Optional DB number")] int dbNumber = 100)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(instanceName))
                    throw new ArgumentException("instanceName is required.");

                string fbName;
                string sclSource;
                string[] alarms;

                switch (pattern.Trim())
                {
                    case "MotorDOL":
                        fbName = "FB_MotorDOL";
                        alarms = new[] { $"{instanceName}_FaultFeedback", $"{instanceName}_ThermalTrip" };
                        sclSource = $@"FUNCTION_BLOCK ""{fbName}""
VAR_INPUT
    StartCmd : Bool;
    StopCmd : Bool;
    FeedbackRun : Bool;
    ThermalOk : Bool := TRUE;
    Reset : Bool;
    FeedbackTimeout : Time := T#3S;
END_VAR
VAR_OUTPUT
    RunOut : Bool;
    Fault : Bool;
END_VAR
VAR
    tonFb : TON_TIME;
END_VAR
BEGIN
    IF NOT #ThermalOk THEN
        #Fault := TRUE;
    END_IF;
    #tonFb(IN := #RunOut AND NOT #FeedbackRun, PT := #FeedbackTimeout);
    IF #tonFb.Q THEN
        #Fault := TRUE;
    END_IF;
    IF #Reset AND #ThermalOk THEN
        #Fault := FALSE;
    END_IF;
    IF #Fault OR #StopCmd THEN
        #RunOut := FALSE;
    ELSIF #StartCmd THEN
        #RunOut := TRUE;
    END_IF;
END_FUNCTION_BLOCK";
                        break;

                    case "Valve2Pos":
                        fbName = "FB_Valve2Pos";
                        alarms = new[] { $"{instanceName}_OpenTimeout", $"{instanceName}_CloseTimeout" };
                        sclSource = $@"FUNCTION_BLOCK ""{fbName}""
VAR_INPUT
    CmdOpen : Bool;
    FbOpened : Bool;
    FbClosed : Bool;
    Reset : Bool;
    Timeout : Time := T#5S;
END_VAR
VAR_OUTPUT
    OutOpen : Bool;
    FaultOpen : Bool;
    FaultClose : Bool;
END_VAR
VAR
    tonOpen : TON_TIME;
    tonClose : TON_TIME;
END_VAR
BEGIN
    #OutOpen := #CmdOpen AND NOT #FaultOpen AND NOT #FaultClose;
    #tonOpen(IN := #OutOpen AND NOT #FbOpened, PT := #Timeout);
    #tonClose(IN := NOT #OutOpen AND NOT #FbClosed, PT := #Timeout);
    IF #tonOpen.Q THEN #FaultOpen := TRUE; END_IF;
    IF #tonClose.Q THEN #FaultClose := TRUE; END_IF;
    IF Reset THEN
        FaultOpen := FALSE;
        FaultClose := FALSE;
    END_IF;
END_FUNCTION_BLOCK";
                        break;

                    case "AnalogInput":
                        fbName = "FB_AnalogInput";
                        alarms = new[] { $"{instanceName}_WireBreak", $"{instanceName}_HighHigh", $"{instanceName}_LowLow" };
                        sclSource = $@"FUNCTION_BLOCK ""{fbName}""
VAR_INPUT
    RawWord : Int;
    ScaleMin : Real := 0.0;
    ScaleMax : Real := 100.0;
    HighHighLimit : Real := 95.0;
    LowLowLimit : Real := 5.0;
END_VAR
VAR_OUTPUT
    Value : Real;
    WireBreak : Bool;
    HighHigh : Bool;
    LowLow : Bool;
END_VAR
VAR
    norm : Real;
END_VAR
BEGIN
    WireBreak := (RawWord < -32512) OR (RawWord > 32511);
    norm := INT_TO_REAL(RawWord) / 27648.0;
    Value := ScaleMin + norm * (ScaleMax - ScaleMin);
    HighHigh := (Value >= HighHighLimit) AND NOT WireBreak;
    LowLow := (Value <= LowLowLimit) AND NOT WireBreak;
END_FUNCTION_BLOCK";
                        break;

                    default:
                        throw new ArgumentException($"Unknown pattern '{pattern}'. Supported: MotorDOL, Valve2Pos, AnalogInput.");
                }

                string instanceDbScl = $@"DATA_BLOCK ""DB_{instanceName}""
""{fbName}""
BEGIN
END_DATA_BLOCK";

                return ResponseJsonReport.Success(JsonSerializer.Serialize(new
                {
                    pattern,
                    fbName,
                    instanceDbName = $"DB_{instanceName}",
                    suggestedDbNumber = dbNumber,
                    sclSource,
                    instanceDbScl,
                    recommendedAlarms = alarms
                }));
            }
            catch (Exception ex)
            {
                throw new McpException($"GenerateIndustrialPattern failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "ReconcileEplanAml"), Description("[L2][Hardware][Offline] Compare an EPLAN AutomationML (.aml) export against a JSON list of TIA hardware device names/addresses and report missing, extra, or mismatched items.")]
        public static ResponseJsonReport ReconcileEplanAml(
            [Description("Path to EPLAN .aml file")] string amlPath,
            [Description("JSON array of TIA hardware items [{name, address?}]")] string tiaDevicesJson)
        {
            try
            {
                if (!File.Exists(amlPath))
                    throw new FileNotFoundException($"AML file not found: {amlPath}", amlPath);

                var doc = XDocument.Load(amlPath);
                var eplanElements = doc.Descendants()
                    .Where(e => e.Name.LocalName == "InternalElement")
                    .Select(e => new
                    {
                        Name = (string?)e.Attribute("Name") ?? "",
                        OrderNumber = e.Elements()
                            .Where(a => a.Name.LocalName == "Attribute" && ((string?)a.Attribute("Name") == "TypeIdentifier" || (string?)a.Attribute("Name") == "OrderNumber"))
                            .Select(a => (string?)a.Element(a.Name.Namespace + "Value"))
                            .FirstOrDefault() ?? ""
                    })
                    .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                    .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().OrderNumber, StringComparer.OrdinalIgnoreCase);

                var tiaList = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(
                    tiaDevicesJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<Dictionary<string, string>>();

                var tiaNames = new HashSet<string>(
                    tiaList.Select(d => d.TryGetValue("name", out var n) ? n : "").Where(n => !string.IsNullOrWhiteSpace(n)),
                    StringComparer.OrdinalIgnoreCase);

                var missingInTia = eplanElements.Keys.Where(k => !tiaNames.Contains(k)).OrderBy(k => k).ToList();
                var extraInTia = tiaNames.Where(k => !eplanElements.ContainsKey(k)).OrderBy(k => k).ToList();
                var matched = eplanElements.Keys.Where(k => tiaNames.Contains(k)).OrderBy(k => k).ToList();

                return ResponseJsonReport.Success(JsonSerializer.Serialize(new
                {
                    amlPath,
                    eplanCount = eplanElements.Count,
                    tiaCount = tiaNames.Count,
                    matchedCount = matched.Count,
                    missingInTia,
                    extraInTia
                }));
            }
            catch (Exception ex)
            {
                throw new McpException($"ReconcileEplanAml failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
