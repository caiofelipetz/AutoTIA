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

using System.Xml.Linq;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    /// <summary>
    /// Single source of truth for SimaticML XML schema namespaces and Engineering version
    /// across TIA Portal V17–V21.
    /// </summary>
    public static class SimaticMlNamespaces
    {
        public static int EffectiveMajorVersion =>
            Engineering.TiaMajorVersion > 0 ? Engineering.TiaMajorVersion : 21;

        public static string EngineeringVersion => $"V{EffectiveMajorVersion}";

        public static string InterfaceVersion => EffectiveMajorVersion < 17 ? "v4" : "v5";
        public static string StructuredTextVersion => EffectiveMajorVersion < 18 ? "v3" : "v4";
        public static string FlgNetVersion => EffectiveMajorVersion < 19 ? "v4" : "v5";

        public static string InterfaceUri =>
            $"http://www.siemens.com/automation/Openness/SW/Interface/{InterfaceVersion}";

        public static string StructuredTextUri =>
            $"http://www.siemens.com/automation/Openness/SW/NetworkSource/StructuredText/{StructuredTextVersion}";

        public static string FlgNetUri =>
            $"http://www.siemens.com/automation/Openness/SW/NetworkSource/FlgNet/{FlgNetVersion}";

        public static XNamespace Interface => InterfaceUri;
        public static XNamespace StructuredText => StructuredTextUri;
        public static XNamespace FlgNet => FlgNetUri;
    }
}
