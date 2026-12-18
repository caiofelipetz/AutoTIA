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
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;

namespace TiaMcpServer.ModelContextProtocol
{
    /// <summary>
    /// Structured SimaticML FlgNet Ladder rung builder for TIA V17-V21.
    /// Supports series contacts (NO/NC), parallel OR branches, instruction boxes
    /// (TON, TOF, CTU, Move, Eq/Ne/Gt/Lt/Ge/Le), and output coils (=/S/R).
    /// </summary>
    public static class FlgNetRungXmlBuilder
    {
        private static XNamespace FlgNetNs => SimaticMlNamespaces.FlgNet;

        public sealed class RungContact
        {
            public string Operand { get; set; } = "";
            public string Scope { get; set; } = "LocalVariable"; // LocalVariable | GlobalVariable | LiteralConstant
            public bool Negated { get; set; }
        }

        public sealed class RungBox
        {
            /// <summary>TON | TOF | CTU | Move | Eq | Ne | Gt | Lt | Ge | Le</summary>
            public string Kind { get; set; } = "TON";
            /// <summary>Instance DB name for TON/TOF/CTU (optional for Move/Compare).</summary>
            public string? InstanceDb { get; set; }
            /// <summary>Pin name -> {operand, scope?} or raw operand string.</summary>
            public Dictionary<string, string> Inputs { get; set; } = new Dictionary<string, string>();
            /// <summary>Output pin name -> operand (e.g. "OUT": "TargetTag", "ET": "Elapsed").</summary>
            public Dictionary<string, string> Outputs { get; set; } = new Dictionary<string, string>();
        }

        public sealed class RungCoil
        {
            public string Operand { get; set; } = "";
            public string Scope { get; set; } = "LocalVariable";
            public string Kind { get; set; } = "Coil"; // Coil | SCoil | RCoil
        }

        public sealed class RungSpec
        {
            /// <summary>Each outer list is a parallel OR branch; each inner list is series AND contacts.</summary>
            public List<List<RungContact>> Branches { get; set; } = new List<List<RungContact>>();
            /// <summary>Optional instruction boxes chained after the contact branches (TON, TOF, CTU, Move, Compare).</summary>
            public List<RungBox> Boxes { get; set; } = new List<RungBox>();
            public List<RungCoil> Coils { get; set; } = new List<RungCoil>();
        }

        public static XElement BuildFlgNet(RungSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (spec.Branches.Count == 0 && spec.Boxes.Count == 0)
                throw new ArgumentException("At least one contact branch or instruction box is required.");

            var ns = FlgNetNs;
            int nextUid = 21;
            string Alloc() => (nextUid++).ToString();

            var parts = new XElement(ns + "Parts");
            var wires = new XElement(ns + "Wires");

            var branchOutPins = new List<(string Uid, string Pin)>();

            foreach (var branch in spec.Branches)
            {
                if (branch.Count == 0) continue;
                string? prevUid = null;
                string? prevPin = null;

                foreach (var c in branch)
                {
                    if (string.IsNullOrWhiteSpace(c.Operand))
                        throw new ArgumentException("Contact operand must not be empty.");

                    string accUid = Alloc();
                    parts.Add(BuildAccess(ns, accUid, c.Scope, c.Operand, Alloc));

                    string partUid = Alloc();
                    var partEl = new XElement(ns + "Part", new XAttribute("Name", "Contact"), new XAttribute("UId", partUid));
                    if (c.Negated)
                        partEl.Add(new XElement(ns + "Negated", new XAttribute("Name", "operand")));
                    parts.Add(partEl);

                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "IdentCon", new XAttribute("UId", accUid)),
                        new XElement(ns + "NameCon", new XAttribute("UId", partUid), new XAttribute("Name", "operand"))));

                    if (prevUid == null)
                    {
                        wires.Add(new XElement(ns + "Wire",
                            new XElement(ns + "Powerrail"),
                            new XElement(ns + "NameCon", new XAttribute("UId", partUid), new XAttribute("Name", "in"))));
                    }
                    else
                    {
                        wires.Add(new XElement(ns + "Wire",
                            new XElement(ns + "NameCon", new XAttribute("UId", prevUid), new XAttribute("Name", prevPin!)),
                            new XElement(ns + "NameCon", new XAttribute("UId", partUid), new XAttribute("Name", "in"))));
                    }

                    prevUid = partUid;
                    prevPin = "out";
                }

                if (prevUid != null)
                    branchOutPins.Add((prevUid, prevPin!));
            }

            string? driveUid = null;
            string? drivePin = null;
            if (branchOutPins.Count == 1)
            {
                driveUid = branchOutPins[0].Uid;
                drivePin = branchOutPins[0].Pin;
            }
            else if (branchOutPins.Count > 1)
            {
                string oUid = Alloc();
                parts.Add(new XElement(ns + "Part",
                    new XAttribute("Name", "O"),
                    new XAttribute("UId", oUid),
                    new XElement(ns + "TemplateValue",
                        new XAttribute("Name", "Card"),
                        new XAttribute("Type", "Cardinality"),
                        branchOutPins.Count.ToString())));

                for (int i = 0; i < branchOutPins.Count; i++)
                {
                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "NameCon", new XAttribute("UId", branchOutPins[i].Uid), new XAttribute("Name", branchOutPins[i].Pin)),
                        new XElement(ns + "NameCon", new XAttribute("UId", oUid), new XAttribute("Name", $"in{i + 1}"))));
                }
                driveUid = oUid;
                drivePin = "out";
            }

            foreach (var box in spec.Boxes)
            {
                string boxUid = Alloc();
                string partName = box.Kind;
                var partEl = new XElement(ns + "Part", new XAttribute("Name", partName), new XAttribute("UId", boxUid));
                if (!string.IsNullOrWhiteSpace(box.InstanceDb))
                {
                    partEl.Add(new XElement(ns + "Instance",
                        new XAttribute("Scope", "GlobalVariable"),
                        new XAttribute("UId", Alloc()),
                        new XElement(ns + "Component", new XAttribute("Name", box.InstanceDb!.Trim('"')))));
                }
                parts.Add(partEl);

                string inPin = partName is "TON" or "TOF" ? "IN" : partName == "CTU" ? "CU" : "en";
                string outPin = partName is "TON" or "TOF" or "CTU" ? "Q" : partName == "Move" ? "eno" : "out";

                if (driveUid != null)
                {
                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "NameCon", new XAttribute("UId", driveUid), new XAttribute("Name", drivePin!)),
                        new XElement(ns + "NameCon", new XAttribute("UId", boxUid), new XAttribute("Name", inPin))));
                }
                else
                {
                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "Powerrail"),
                        new XElement(ns + "NameCon", new XAttribute("UId", boxUid), new XAttribute("Name", inPin))));
                }

                foreach (var kv in box.Inputs)
                {
                    string accUid = Alloc();
                    parts.Add(BuildAccess(ns, accUid, GuessScope(kv.Value), kv.Value, Alloc));
                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "IdentCon", new XAttribute("UId", accUid)),
                        new XElement(ns + "NameCon", new XAttribute("UId", boxUid), new XAttribute("Name", kv.Key))));
                }

                foreach (var kv in box.Outputs)
                {
                    string accUid = Alloc();
                    parts.Add(BuildAccess(ns, accUid, "LocalVariable", kv.Value, Alloc));
                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "NameCon", new XAttribute("UId", boxUid), new XAttribute("Name", kv.Key)),
                        new XElement(ns + "IdentCon", new XAttribute("UId", accUid))));
                }

                driveUid = boxUid;
                drivePin = outPin;
            }

            foreach (var coil in spec.Coils)
            {
                if (string.IsNullOrWhiteSpace(coil.Operand))
                    throw new ArgumentException("Coil operand must not be empty.");
                string kind = coil.Kind is "SCoil" or "RCoil" ? coil.Kind : "Coil";
                string accUid = Alloc();
                parts.Add(BuildAccess(ns, accUid, coil.Scope, coil.Operand, Alloc));

                string coilUid = Alloc();
                parts.Add(new XElement(ns + "Part", new XAttribute("Name", kind), new XAttribute("UId", coilUid)));

                if (driveUid != null)
                {
                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "NameCon", new XAttribute("UId", driveUid), new XAttribute("Name", drivePin!)),
                        new XElement(ns + "NameCon", new XAttribute("UId", coilUid), new XAttribute("Name", "in"))));
                }
                else
                {
                    wires.Add(new XElement(ns + "Wire",
                        new XElement(ns + "Powerrail"),
                        new XElement(ns + "NameCon", new XAttribute("UId", coilUid), new XAttribute("Name", "in"))));
                }
                wires.Add(new XElement(ns + "Wire",
                    new XElement(ns + "IdentCon", new XAttribute("UId", accUid)),
                    new XElement(ns + "NameCon", new XAttribute("UId", coilUid), new XAttribute("Name", "operand"))));
            }

            return new XElement(ns + "FlgNet", parts, wires);
        }

        private static string GuessScope(string val)
        {
            string s = val.Trim();
            if (s.StartsWith("T#", StringComparison.OrdinalIgnoreCase) ||
                char.IsDigit(s[0]) ||
                s.Equals("TRUE", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
                return "LiteralConstant";
            if (s.Contains('.') && s.StartsWith("\""))
                return "GlobalVariable";
            return "LocalVariable";
        }

        private static XElement BuildAccess(XNamespace ns, string uid, string scope, string operand, Func<string> alloc)
        {
            string resolvedScope = string.IsNullOrWhiteSpace(scope) ? "LocalVariable" : scope;
            if (resolvedScope == "LiteralConstant")
            {
                return new XElement(ns + "Access",
                    new XAttribute("Scope", "LiteralConstant"),
                    new XAttribute("UId", uid),
                    new XElement(ns + "Constant",
                        new XElement(ns + "ConstantValue", operand.Trim())));
            }

            var sym = new XElement(ns + "Symbol", new XAttribute("UId", alloc()));
            foreach (var seg in operand.Split('.'))
            {
                sym.Add(new XElement(ns + "Component", new XAttribute("Name", seg.Trim('"')), new XAttribute("UId", alloc())));
            }
            return new XElement(ns + "Access",
                new XAttribute("Scope", resolvedScope),
                new XAttribute("UId", uid),
                sym);
        }
    }

    public static partial class McpServer
    {
        public sealed class LadRungNetworkSpec
        {
            public string TitleZhCn { get; set; } = "";
            public string CommentZhCn { get; set; } = "";
            public FlgNetRungXmlBuilder.RungSpec Rung { get; set; } = new FlgNetRungXmlBuilder.RungSpec();
        }

        public sealed class LadRungMemberSpec
        {
            public string Name { get; set; } = "";
            public string Datatype { get; set; } = "Bool";
            public string CommentZhCn { get; set; } = "";
        }

        public sealed class LadRungBlockSpec
        {
            public string BlockName { get; set; } = "";
            public int BlockNumber { get; set; } = 1;
            public string BlockTitleZhCn { get; set; } = "";
            public string BlockCommentZhCn { get; set; } = "";
            public List<LadRungMemberSpec> Inputs { get; set; } = new List<LadRungMemberSpec>();
            public List<LadRungMemberSpec> Outputs { get; set; } = new List<LadRungMemberSpec>();
            public List<LadRungNetworkSpec> Networks { get; set; } = new List<LadRungNetworkSpec>();
        }

        [McpServerTool(Name = "BuildFlgNetRungXml"), Description("[L2][PLC-Builders][Offline] Build a TIA V17-V21 LAD FlgNet rung XML from structured JSON: {branches:[[{operand,scope?,negated?}]], boxes:[{kind,instanceDb?,inputs?,outputs?}], coils:[{operand,scope?,kind?}]}. Supports NO/NC contacts, parallel OR branches, TON/TOF/CTU/Move/Compare boxes, and Coil/SCoil/RCoil outputs.")]
        public static ResponseJsonReport BuildFlgNetRungXml(
            [Description("JSON RungSpec")] string rungJson)
        {
            try
            {
                var spec = JsonSerializer.Deserialize<FlgNetRungXmlBuilder.RungSpec>(
                    rungJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? throw new ArgumentException("Invalid rungJson.");
                var flgNet = FlgNetRungXmlBuilder.BuildFlgNet(spec);
                var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), flgNet);
                return ResponseJsonReport.Success(JsonSerializer.Serialize(new { xml = doc.ToString() }));
            }
            catch (Exception ex)
            {
                throw new McpException($"BuildFlgNetRungXml failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "ComposePlcLadRungBlockXml"), Description("[L2][PLC-Builders][Offline] Compose a complete TIA V17-V21 LAD FC block XML from structured rung networks (contacts, OR branches, TON/TOF/CTU/Move/Compare, coils). Ideal for V17-V19 where SIMATIC SD (.s7dcl) is unavailable. Pair with ImportBlock.")]
        public static ResponseJsonReport ComposePlcLadRungBlockXml(
            [Description("JSON LadRungBlockSpec: {blockName, blockNumber, inputs?, outputs?, blockTitleZhCn?, blockCommentZhCn?, networks:[{titleZhCn?, commentZhCn?, rung:{branches, boxes?, coils?}}]}")] string ladRungBlockJson)
        {
            try
            {
                var spec = JsonSerializer.Deserialize<LadRungBlockSpec>(
                    ladRungBlockJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? throw new ArgumentException("Invalid ladRungBlockJson.");

                var inputs = spec.Inputs.Select(m => new PlcBlockMemberDefinition(m.Name, m.Datatype, m.CommentZhCn));
                var outputs = spec.Outputs.Select(m => new PlcBlockMemberDefinition(m.Name, m.Datatype, m.CommentZhCn));
                var nets = spec.Networks.Select(n => new PlcLadFcBlockXmlComposer.LadNetwork(
                    FlgNetRungXmlBuilder.BuildFlgNet(n.Rung ?? throw new ArgumentException("Each network requires a 'rung' object.")),
                    n.TitleZhCn,
                    n.CommentZhCn)).ToList();

                var xml = PlcLadFcBlockXmlComposer.ComposeXml(
                    spec.BlockName,
                    spec.BlockNumber,
                    inputs,
                    outputs,
                    nets,
                    spec.BlockCommentZhCn,
                    spec.BlockTitleZhCn);

                return ResponseJsonReport.Success(JsonSerializer.Serialize(new
                {
                    blockName = spec.BlockName,
                    blockNumber = spec.BlockNumber,
                    networkCount = nets.Count,
                    xml
                }));
            }
            catch (Exception ex)
            {
                throw new McpException($"ComposePlcLadRungBlockXml failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }

        [McpServerTool(Name = "ComposePlcFbdRungBlockXml"), Description("[L2][PLC-Builders][Offline] Compose a complete TIA V17-V21 FBD FC block XML from structured FlgNet networks. Pair with ImportBlock.")]
        public static ResponseJsonReport ComposePlcFbdRungBlockXml(
            [Description("JSON LadRungBlockSpec: {blockName, blockNumber, inputs?, outputs?, blockTitleZhCn?, blockCommentZhCn?, networks:[{titleZhCn?, commentZhCn?, rung:{branches, boxes?, coils?}}]}")] string fbdRungBlockJson)
        {
            try
            {
                var spec = JsonSerializer.Deserialize<LadRungBlockSpec>(
                    fbdRungBlockJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? throw new ArgumentException("Invalid fbdRungBlockJson.");

                var inputs = spec.Inputs.Select(m => new PlcBlockMemberDefinition(m.Name, m.Datatype, m.CommentZhCn));
                var outputs = spec.Outputs.Select(m => new PlcBlockMemberDefinition(m.Name, m.Datatype, m.CommentZhCn));
                var nets = spec.Networks.Select(n => new PlcLadFcBlockXmlComposer.LadNetwork(
                    FlgNetRungXmlBuilder.BuildFlgNet(n.Rung ?? throw new ArgumentException("Each network requires a 'rung' object.")),
                    n.TitleZhCn,
                    n.CommentZhCn)).ToList();

                var ladXml = PlcLadFcBlockXmlComposer.ComposeXml(
                    spec.BlockName,
                    spec.BlockNumber,
                    inputs,
                    outputs,
                    nets,
                    spec.BlockCommentZhCn,
                    spec.BlockTitleZhCn);

                var fbdXml = ladXml.Replace("<ProgrammingLanguage>LAD</ProgrammingLanguage>", "<ProgrammingLanguage>FBD</ProgrammingLanguage>");

                return ResponseJsonReport.Success(JsonSerializer.Serialize(new
                {
                    blockName = spec.BlockName,
                    blockNumber = spec.BlockNumber,
                    programmingLanguage = "FBD",
                    networkCount = nets.Count,
                    xml = fbdXml
                }));
            }
            catch (Exception ex)
            {
                throw new McpException($"ComposePlcFbdRungBlockXml failed: {ex.Message}", ex, McpErrorCode.InternalError);
            }
        }
    }
}
