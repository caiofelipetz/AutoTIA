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

using Microsoft.Extensions.Logging;
using System;

namespace TiaMcpServer.Siemens
{
    /// <summary>
    /// Centralizes repetitive try/catch boilerplate in Portal.cs methods.
    /// One call replaces ~8 lines of identical exception-handling code per method.
    /// </summary>
    internal static class Operation
    {
        /// <summary>
        /// Runs <paramref name="body"/> and returns true on success.
        /// Logs PortalException at Warning, all others at Error.
        /// Returns false on any exception (never rethrows).
        /// </summary>
        public static bool Run(ILogger? logger, string operationName, Action body)
        {
            try
            {
                body();
                return true;
            }
            catch (PortalException pex)
            {
                logger?.LogWarning(pex, "{Op} failed: [{Code}] {Msg}", operationName, pex.Code, pex.Message);
                return false;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "{Op} unexpected failure: {Msg}", operationName, ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Runs <paramref name="body"/> and returns its result, or null on any exception.
        /// </summary>
        public static T? Run<T>(ILogger? logger, string operationName, Func<T> body)
            where T : class
        {
            try
            {
                return body();
            }
            catch (PortalException pex)
            {
                logger?.LogWarning(pex, "{Op} failed: [{Code}] {Msg}", operationName, pex.Code, pex.Message);
                return null;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "{Op} unexpected failure: {Msg}", operationName, ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Runs <paramref name="body"/> and returns its result, or <paramref name="fallback"/> on any exception.
        /// </summary>
        public static T RunValue<T>(ILogger? logger, string operationName, Func<T> body, T fallback = default!)
            where T : struct
        {
            try
            {
                return body();
            }
            catch (PortalException pex)
            {
                logger?.LogWarning(pex, "{Op} failed: [{Code}] {Msg}", operationName, pex.Code, pex.Message);
                return fallback;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "{Op} unexpected failure: {Msg}", operationName, ex.Message);
                return fallback;
            }
        }
    }
}
