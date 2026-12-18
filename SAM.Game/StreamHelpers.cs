/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.IO;
using System.Text;

namespace SAM.Game
{
    internal static class StreamHelpers
    {
        public static byte ReadValueU8(this Stream stream)
        {
            int value = stream.ReadByte();
            if (value < 0) throw new EndOfStreamException();
            return (byte)value;
        }

        private static byte[] ReadExactly(Stream stream, int size)
        {
            var bytes = new byte[size];
            int offset = 0;
            while (offset < size)
            {
                int read = stream.Read(bytes, offset, size - offset);
                if (read == 0) throw new EndOfStreamException();
                offset += read;
            }
            return bytes;
        }

        public static int ReadValueS32(this Stream stream) => BitConverter.ToInt32(ReadExactly(stream, 4), 0);
        public static uint ReadValueU32(this Stream stream) => BitConverter.ToUInt32(ReadExactly(stream, 4), 0);
        public static ulong ReadValueU64(this Stream stream) => BitConverter.ToUInt64(ReadExactly(stream, 8), 0);
        public static float ReadValueF32(this Stream stream) => BitConverter.ToSingle(ReadExactly(stream, 4), 0);

        public static string ReadStringUnicode(this Stream stream)
        {
            using var bytes = new MemoryStream();
            while (bytes.Length <= 1024 * 1024)
            {
                byte next = stream.ReadValueU8();
                if (next == 0) return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
                bytes.WriteByte(next);
            }
            throw new InvalidDataException("Schema string exceeds 1 MiB.");
        }
    }
}
