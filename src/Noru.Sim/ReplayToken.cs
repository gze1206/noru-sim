using System;
using System.Collections.Generic;
using System.Globalization;

namespace Noru.Sim
{
    /// <summary>토큰을 거부한 이유.</summary>
    public sealed class TokenDiagnostic
    {
        internal TokenDiagnostic(string code, string message)
        {
            Code = code;
            Message = message;
        }

        /// <summary>
        /// 진단 코드: <c>LENGTH</c>, <c>PREFIX</c>, <c>BASE64</c>, <c>TRUNCATED</c>, <c>CRC</c>, <c>MAGIC</c>, <c>VERSION</c>,
        /// <c>FLAGS</c>, <c>ULEB</c>, <c>LIMIT</c>, <c>UTF8</c>, <c>IDENTITY</c>, <c>ATOM</c>, <c>TRAILING</c>.
        /// </summary>
        public string Code { get; }

        /// <summary>사람이 읽는 설명.</summary>
        public string Message { get; }

        /// <inheritdoc />
        public override string ToString() => Code + ": " + Message;
    }

    /// <summary>
    /// 재생 토큰. <c>nsim1_</c> 뒤에 <c>base64url(payload || crc32c)</c>를 붙인다. payload는 형식 버전, 시드, 신원, 테이프를 담는다.
    /// 바이트 배치는 <c>docs/design/replay-token.md</c>에 적는다.
    /// </summary>
    public sealed class ReplayToken
    {
        /// <summary>토큰 접두사.</summary>
        public const string Prefix = "nsim1_";

        /// <summary>토큰 문자열 길이 상한.</summary>
        public const int MaxLength = 65536;

        private const byte Version = 1;
        private const int HeaderBytes = 4 + 1 + 1 + 8;
        private static readonly byte[] Magic = { (byte)'N', (byte)'S', (byte)'I', (byte)'M' };

        private readonly Atom[] tape;

        /// <summary>토큰을 만든다.</summary>
        /// <exception cref="ArgumentException">테이프 원자 수가 <see cref="Choices.MaxAtoms"/>를 넘거나 폭이 0인 원자가 있다.</exception>
        public ReplayToken(ulong seed, PropertyIdentity identity, IReadOnlyList<Atom> tape)
        {
            Identity = identity ?? throw new ArgumentNullException(nameof(identity));
            if (tape == null) throw new ArgumentNullException(nameof(tape));
            if (tape.Count > Choices.MaxAtoms) throw new ArgumentException("원자 수가 " + Choices.MaxAtoms + "을 넘는다.", nameof(tape));
            var copy = new Atom[tape.Count];
            for (var i = 0; i < copy.Length; i++)
            {
                copy[i] = tape[i];
                if (copy[i].Width == 0) throw new ArgumentException("폭이 0인 원자가 있다.", nameof(tape));
            }

            Seed = seed;
            this.tape = copy;
            Tape = Array.AsReadOnly(copy);
        }

        private ReplayToken(ulong seed, PropertyIdentity identity, Atom[] tape)
        {
            Seed = seed;
            Identity = identity;
            this.tape = tape;
            Tape = Array.AsReadOnly(tape);
        }

        /// <summary>실행 시드.</summary>
        public ulong Seed { get; }

        /// <summary>토큰 주인의 속성 신원.</summary>
        public PropertyIdentity Identity { get; }

        /// <summary>재생할 테이프.</summary>
        public IReadOnlyList<Atom> Tape { get; }

        /// <summary>정규형 토큰 문자열을 만든다. 길이가 <see cref="MaxLength"/>를 넘으면 <c>null</c>이다.</summary>
        public string? Encode()
        {
            var name = Identity.NameBytes();
            var file = Identity.FileBytes();
            var size = HeaderBytes + UlebSize((ulong)name.Length) + name.Length + UlebSize((ulong)file.Length) + file.Length + 16
                + UlebSize((ulong)tape.Length);
            foreach (var atom in tape) size += UlebSize(atom.Width) + UlebSize(atom.Value);
            if (Prefix.Length + Base64Url.EncodedLength(size + 4) > MaxLength) return null;

            var bytes = new byte[size + 4];
            var o = 0;
            for (var i = 0; i < Magic.Length; i++) bytes[o++] = Magic[i];
            bytes[o++] = Version;
            bytes[o++] = 0;
            for (var i = 7; i >= 0; i--) bytes[o++] = (byte)(Seed >> (8 * i));
            o = WriteUleb(bytes, o, (ulong)name.Length);
            Buffer.BlockCopy(name, 0, bytes, o, name.Length);
            o += name.Length;
            o = WriteUleb(bytes, o, (ulong)file.Length);
            Buffer.BlockCopy(file, 0, bytes, o, file.Length);
            o += file.Length;
            Buffer.BlockCopy(Identity.Hash, 0, bytes, o, 16);
            o += 16;
            o = WriteUleb(bytes, o, (ulong)tape.Length);
            foreach (var atom in tape)
            {
                o = WriteUleb(bytes, o, atom.Width);
                o = WriteUleb(bytes, o, atom.Value);
            }

            var crc = Crc32C.Compute(bytes, 0, size);
            bytes[o++] = (byte)(crc >> 24);
            bytes[o++] = (byte)(crc >> 16);
            bytes[o++] = (byte)(crc >> 8);
            bytes[o] = (byte)crc;
            return Base64Url.Encode(Prefix, bytes, 0, bytes.Length);
        }

        /// <inheritdoc />
        public override string ToString() => Encode() ?? "(토큰 길이 상한 초과)";

        internal static ReplayToken CreateUnchecked(ulong seed, PropertyIdentity identity, IReadOnlyList<Atom> tape)
        {
            var copy = new Atom[tape.Count];
            for (var i = 0; i < copy.Length; i++) copy[i] = tape[i];
            return new ReplayToken(seed, identity, copy);
        }

        /// <summary>토큰 문자열을 디코드한다. 정규형만 받고, 받지 못하면 진단을 낸다. 예외를 던지지 않는다.</summary>
        public static bool TryDecode(string? text, out ReplayToken? token, out TokenDiagnostic? diagnostic)
        {
            token = null;
            diagnostic = Decode(text, out token);
            return diagnostic == null;
        }

        private static TokenDiagnostic? Decode(string? text, out ReplayToken? token)
        {
            token = null;
            if (text == null) return Fail("LENGTH", "토큰이 없다.");
            if (text.Length > MaxLength)
            {
                return Fail("LENGTH", "토큰 길이 " + text.Length.ToString(CultureInfo.InvariantCulture) + "자가 상한 " + MaxLength.ToString(CultureInfo.InvariantCulture) + "자를 넘는다.");
            }

            if (!text.StartsWith(Prefix, StringComparison.Ordinal)) return Fail("PREFIX", "접두사 " + Prefix + "로 시작하지 않는다.");
            var bytes = Base64Url.Decode(text, Prefix.Length);
            if (bytes == null) return Fail("BASE64", "정규형 base64url이 아니다.");
            if (bytes.Length < 4) return Fail("TRUNCATED", "CRC를 담기에 짧다.");
            var size = bytes.Length - 4;
            var expected = ((uint)bytes[size] << 24) | ((uint)bytes[size + 1] << 16) | ((uint)bytes[size + 2] << 8) | bytes[size + 3];
            if (Crc32C.Compute(bytes, 0, size) != expected) return Fail("CRC", "CRC-32C가 맞지 않는다.");
            if (size < HeaderBytes) return Fail("TRUNCATED", "머리가 잘렸다.");
            for (var i = 0; i < Magic.Length; i++)
            {
                if (bytes[i] != Magic[i]) return Fail("MAGIC", "payload가 NSIM으로 시작하지 않는다.");
            }

            if (bytes[4] != Version) return Fail("VERSION", "모르는 형식 버전 " + bytes[4].ToString(CultureInfo.InvariantCulture) + "이다.");
            if (bytes[5] != 0) return Fail("FLAGS", "모르는 플래그가 있다.");
            ulong seed = 0;
            for (var i = 6; i < 14; i++) seed = (seed << 8) | bytes[i];
            var p = HeaderBytes;

            var d = ReadPart(bytes, size, ref p, "이름", out var nameOffset, out var nameCount);
            if (d != null) return d;
            d = ReadPart(bytes, size, ref p, "파일", out var fileOffset, out var fileCount);
            if (d != null) return d;
            if (size - p < 16) return Fail("TRUNCATED", "신원 해시가 잘렸다.");
            var hash = new byte[16];
            PropertyIdentity.ComputeHash(bytes, nameOffset, nameCount, bytes, fileOffset, fileCount, hash, 0);
            for (var i = 0; i < 16; i++)
            {
                if (bytes[p + i] != hash[i]) return Fail("IDENTITY", "신원 해시가 이름·파일과 맞지 않는다.");
            }

            p += 16;
            d = ReadUleb(bytes, size, ref p, out var count);
            if (d != null) return d;
            if (count > Choices.MaxAtoms)
            {
                return Fail("LIMIT", "원자 수 " + count.ToString(CultureInfo.InvariantCulture) + "가 상한 " + Choices.MaxAtoms.ToString(CultureInfo.InvariantCulture) + "을 넘는다.");
            }

            if (2 * count > (ulong)(size - p)) return Fail("TRUNCATED", "선언한 원자 수만큼 바이트가 없다.");
            // 첫 번째 읽기는 할당 없이 모든 원자와 끝을 검사한다. 거부할 입력에는 원자 배열을 만들지 않는다.
            var tapeStart = p;
            for (ulong i = 0; i < count; i++)
            {
                d = ReadAtom(bytes, size, ref p, i, out _, out _);
                if (d != null) return d;
            }

            if (p != size) return Fail("TRAILING", "테이프 뒤에 남은 바이트가 있다.");
            p = tapeStart;
            var atoms = new Atom[(int)count];
            for (var i = 0; i < atoms.Length; i++)
            {
                ReadAtom(bytes, size, ref p, (ulong)i, out var width, out var value);
                atoms[i] = new Atom(value, width);
            }

            var identity = new PropertyIdentity(
                PropertyIdentity.StrictUtf8.GetString(bytes, nameOffset, nameCount),
                PropertyIdentity.StrictUtf8.GetString(bytes, fileOffset, fileCount),
                hash);
            token = new ReplayToken(seed, identity, atoms);
            return null;
        }

        private static TokenDiagnostic? ReadAtom(byte[] bytes, int size, ref int p, ulong index, out ulong width, out ulong value)
        {
            value = 0;
            var d = ReadUleb(bytes, size, ref p, out width);
            if (d != null) return d;
            d = ReadUleb(bytes, size, ref p, out value);
            if (d != null) return d;
            if (width == 0 || value >= width) return Fail("ATOM", "원자 " + index.ToString(CultureInfo.InvariantCulture) + "의 값이 폭 범위 밖이다.");
            return null;
        }

        private static TokenDiagnostic? ReadPart(byte[] bytes, int size, ref int p, string label, out int offset, out int count)
        {
            offset = 0;
            count = 0;
            var d = ReadUleb(bytes, size, ref p, out var length);
            if (d != null) return d;
            if (length > PropertyIdentity.MaxPartBytes) return Fail("LIMIT", label + "이 UTF-8 " + PropertyIdentity.MaxPartBytes.ToString(CultureInfo.InvariantCulture) + "바이트를 넘는다.");
            if (length > (ulong)(size - p)) return Fail("TRUNCATED", label + "이 잘렸다.");
            offset = p;
            count = (int)length;
            if (!Utf8Check.IsValid(bytes, offset, count)) return Fail("UTF8", label + "이 올바른 UTF-8이 아니다.");
            p += count;
            return null;
        }

        private static TokenDiagnostic? ReadUleb(byte[] bytes, int size, ref int p, out ulong value)
        {
            value = 0;
            for (var shift = 0; shift < 70; shift += 7)
            {
                if (p >= size) return Fail("TRUNCATED", "uleb128 값이 잘렸다.");
                var b = bytes[p++];
                if (shift == 63 && b > 1) return Fail("ULEB", "uleb128 값이 64비트를 넘는다.");
                value |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    if (b == 0 && shift > 0) return Fail("ULEB", "uleb128 값이 최단 형식이 아니다.");
                    return null;
                }
            }

            return Fail("ULEB", "uleb128 값이 너무 길다.");
        }

        private static TokenDiagnostic Fail(string code, string message) => new TokenDiagnostic(code, message);

        private static int UlebSize(ulong value)
        {
            var size = 1;
            while (value >= 0x80)
            {
                value >>= 7;
                size++;
            }

            return size;
        }

        private static int WriteUleb(byte[] output, int offset, ulong value)
        {
            while (value >= 0x80)
            {
                output[offset++] = (byte)(value | 0x80);
                value >>= 7;
            }

            output[offset++] = (byte)value;
            return offset;
        }
    }
}
