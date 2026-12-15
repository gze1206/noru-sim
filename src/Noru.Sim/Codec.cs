using System;

namespace Noru.Sim
{
    /// <summary>CRC-32C(Castagnoli, 반사 다항식 0x82F63B78).</summary>
    internal static class Crc32C
    {
        private static readonly uint[] Table = BuildTable();

        public static uint Compute(byte[] data, int offset, int count)
        {
            var crc = 0xFFFFFFFFu;
            for (var i = offset; i < offset + count; i++)
            {
                crc = Table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            }

            return crc ^ 0xFFFFFFFFu;
        }

        private static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                var c = i;
                for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0x82F63B78u : c >> 1;
                table[i] = c;
            }

            return table;
        }
    }

    /// <summary>채움 없는 base64url. 디코드는 정규형(남는 비트가 0)만 받는다.</summary>
    internal static class Base64Url
    {
        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

        public static int EncodedLength(int count) => ((count / 3) * 4) + (count % 3 == 0 ? 0 : (count % 3) + 1);

        public static string Encode(byte[] data, int offset, int count) => Encode(string.Empty, data, offset, count);

        public static string Encode(string prefix, byte[] data, int offset, int count)
        {
            var chars = new char[prefix.Length + EncodedLength(count)];
            prefix.CopyTo(0, chars, 0, prefix.Length);
            var o = prefix.Length;
            var i = offset;
            var end = offset + count;
            for (; i + 3 <= end; i += 3)
            {
                var v = (data[i] << 16) | (data[i + 1] << 8) | data[i + 2];
                chars[o++] = Alphabet[(v >> 18) & 63];
                chars[o++] = Alphabet[(v >> 12) & 63];
                chars[o++] = Alphabet[(v >> 6) & 63];
                chars[o++] = Alphabet[v & 63];
            }

            if (end - i == 1)
            {
                var v = data[i] << 16;
                chars[o++] = Alphabet[(v >> 18) & 63];
                chars[o++] = Alphabet[(v >> 12) & 63];
            }
            else if (end - i == 2)
            {
                var v = (data[i] << 16) | (data[i + 1] << 8);
                chars[o++] = Alphabet[(v >> 18) & 63];
                chars[o++] = Alphabet[(v >> 12) & 63];
                chars[o++] = Alphabet[(v >> 6) & 63];
            }

            return new string(chars);
        }

        /// <summary><paramref name="text"/>의 <paramref name="start"/>부터 끝까지를 디코드한다. 정규형이 아니면 <c>null</c>이다.</summary>
        public static byte[]? Decode(string text, int start)
        {
            var length = text.Length - start;
            var rest = length % 4;
            if (rest == 1) return null;
            var output = new byte[((length / 4) * 3) + (rest == 0 ? 0 : rest - 1)];
            var o = 0;
            var i = start;
            for (; i + 4 <= text.Length; i += 4)
            {
                int a = Value(text[i]), b = Value(text[i + 1]), c = Value(text[i + 2]), d = Value(text[i + 3]);
                if ((a | b | c | d) < 0) return null;
                var v = (a << 18) | (b << 12) | (c << 6) | d;
                output[o++] = (byte)(v >> 16);
                output[o++] = (byte)(v >> 8);
                output[o++] = (byte)v;
            }

            if (rest == 2)
            {
                int a = Value(text[i]), b = Value(text[i + 1]);
                if ((a | b) < 0 || (b & 0x0F) != 0) return null;
                output[o] = (byte)((a << 2) | (b >> 4));
            }
            else if (rest == 3)
            {
                int a = Value(text[i]), b = Value(text[i + 1]), c = Value(text[i + 2]);
                if ((a | b | c) < 0 || (c & 0x03) != 0) return null;
                var v = (a << 18) | (b << 12) | (c << 6);
                output[o++] = (byte)(v >> 16);
                output[o] = (byte)(v >> 8);
            }

            return output;
        }

        private static int Value(char c)
        {
            if (c >= 'A' && c <= 'Z') return c - 'A';
            if (c >= 'a' && c <= 'z') return c - 'a' + 26;
            if (c >= '0' && c <= '9') return c - '0' + 52;
            if (c == '-') return 62;
            if (c == '_') return 63;
            return -1;
        }
    }

    /// <summary>FNV-1a 128. 정수 연산만 쓴다(<c>UInt128</c>이 없는 대상과 같은 결과).</summary>
    internal struct Fnv128
    {
        private ulong hi;
        private ulong lo;

        public static Fnv128 Create() => new Fnv128 { hi = 0x6C62272E07BB0142UL, lo = 0x62B821756295C58DUL };

        public void Append(byte value)
        {
            unchecked
            {
                lo ^= value;

                // prime = 2^88 + 0x13B. x * prime = x * 0x13B + (x << 88) (mod 2^128).
                const ulong c = 0x13B;
                var a = lo >> 32;
                var b = lo & 0xFFFFFFFFUL;
                var carry = ((a * c) + ((b * c) >> 32)) >> 32;
                var newLo = lo * c;
                var newHi = (hi * c) + carry + (lo << 24);
                hi = newHi;
                lo = newLo;
            }
        }

        public void Append(byte[] data, int offset, int count)
        {
            for (var i = offset; i < offset + count; i++) Append(data[i]);
        }

        public void WriteTo(byte[] destination, int offset)
        {
            for (var i = 0; i < 8; i++)
            {
                destination[offset + i] = (byte)(hi >> (56 - (8 * i)));
                destination[offset + 8 + i] = (byte)(lo >> (56 - (8 * i)));
            }
        }
    }

    /// <summary>엄격한 UTF-8 검사(최단 형식, 서로게이트 제외, U+10FFFF 이하). 할당하지 않는다.</summary>
    internal static class Utf8Check
    {
        public static bool IsValid(byte[] data, int offset, int count)
        {
            var i = offset;
            var end = offset + count;
            while (i < end)
            {
                int b0 = data[i];
                if (b0 < 0x80)
                {
                    i++;
                    continue;
                }

                int need;
                int min;
                int cp;
                if (b0 >= 0xC2 && b0 <= 0xDF)
                {
                    need = 1;
                    min = 0x80;
                    cp = b0 & 0x1F;
                }
                else if (b0 >= 0xE0 && b0 <= 0xEF)
                {
                    need = 2;
                    min = 0x800;
                    cp = b0 & 0x0F;
                }
                else if (b0 >= 0xF0 && b0 <= 0xF4)
                {
                    need = 3;
                    min = 0x10000;
                    cp = b0 & 0x07;
                }
                else
                {
                    return false;
                }

                if (end - i - 1 < need) return false;
                for (var k = 1; k <= need; k++)
                {
                    int b = data[i + k];
                    if ((b & 0xC0) != 0x80) return false;
                    cp = (cp << 6) | (b & 0x3F);
                }

                if (cp < min || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF)) return false;
                i += need + 1;
            }

            return true;
        }
    }
}
