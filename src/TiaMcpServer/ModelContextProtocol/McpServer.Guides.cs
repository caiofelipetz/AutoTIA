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
using System.ComponentModel;
using System.Text.Json.Nodes;

namespace TiaMcpServer.ModelContextProtocol
{
    // On-demand authoring cheat sheets (see McpGuides). Purpose: models driving this server
    // from hosts that never load SKILL.md (VS Code / Cursor / third-party agents) kept
    // hand-writing fragile FlgNet XML, mixing up BOM rules, and retry-looping on syntax
    // errors — this tool hands them the verified rules right before they write code.
    public static partial class McpServer
    {
        [McpServerTool(Name = "GetAuthoringGuide"), Description("[L0][Guide] Verified syntax + workflow cheat sheet for authoring TIA content through this server. CALL THIS BEFORE writing any SCL/LAD/DB/HMI content — it prevents the common encoding, syntax and tool-routing mistakes. Topics: workflow, scl, lad, db, hmi, errors. Read-only, does not touch TIA Portal.")]
        public static ResponseMessage GetAuthoringGuide(
            [Description("topic: one of workflow | scl | lad | db | hmi | errors")] string topic)
        {
            var text = McpGuides.Topic(topic);
            if (text == null)
            {
                return new ResponseMessage
                {
                    Message = $"Unknown topic '{topic}'. Available topics: {McpGuides.TopicList}.",
                    Meta = new JsonObject { ["success"] = false, ["topics"] = McpGuides.TopicList },
                };
            }
            return new ResponseMessage
            {
                Message = text,
                Meta = new JsonObject { ["success"] = true, ["topic"] = topic.Trim().ToLowerInvariant() },
            };
        }
    }
}
