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

using System;
using System.Collections.Concurrent;
using System.IO;

namespace TiaMcpServer
{
    /// <summary>
    /// Thread-safe blocking stream backed by a concurrent queue.
    /// One thread writes (HTTP side), another thread reads (MCP SDK side).
    /// Read blocks until data is available; Write never blocks.
    /// </summary>
    internal sealed class McpBlockingStream : Stream
    {
        private readonly BlockingCollection<byte[]> _chunks = new BlockingCollection<byte[]>();
        private byte[] _current = Array.Empty<byte>();
        private int _currentOffset = 0;
        private bool _completed = false;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count <= 0) return 0;

            // Return bytes from the current chunk if any remain
            if (_currentOffset < _current.Length)
            {
                int available = _current.Length - _currentOffset;
                int toRead = Math.Min(count, available);
                Array.Copy(_current, _currentOffset, buffer, offset, toRead);
                _currentOffset += toRead;
                return toRead;
            }

            // Wait for the next chunk; returns 0 on stream completion
            if (_completed) return 0;

            try
            {
                _current = _chunks.Take();
            }
            catch (InvalidOperationException)
            {
                // Collection was completed
                _completed = true;
                return 0;
            }

            _currentOffset = 0;
            int toRead2 = Math.Min(count, _current.Length);
            Array.Copy(_current, 0, buffer, offset, toRead2);
            _currentOffset = toRead2;
            return toRead2;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (count <= 0) return;
            var chunk = new byte[count];
            Array.Copy(buffer, offset, chunk, 0, count);
            _chunks.Add(chunk);
        }

        /// <summary>Signals that no more data will be written.</summary>
        public void CompleteWriting() => _chunks.CompleteAdding();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
