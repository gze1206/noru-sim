using System;
using System.Text;

namespace Noru.Sim
{
    /// <summary>
    /// 속성 신원: 속성 이름과 시험 파일의 저장소 상대 경로. 재생 토큰과 실패 저장 파일 이름이 이 신원의 해시를 쓴다.
    /// </summary>
    public sealed class PropertyIdentity : IEquatable<PropertyIdentity>
    {
        /// <summary>이름과 파일 각각의 UTF-8 바이트 수 상한.</summary>
        public const int MaxPartBytes = 1024;

        internal static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private static readonly byte[] HashPrefix = Encoding.ASCII.GetBytes("noru-sim-identity-v1\n");

        private readonly byte[] hash;
        private string? hashHex;

        /// <summary>신원을 만든다.</summary>
        /// <exception cref="ArgumentException">이름이나 파일이 UTF-8로 1,024바이트를 넘거나 올바른 UTF-16이 아니다.</exception>
        public PropertyIdentity(string name, string file)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            File = file ?? throw new ArgumentNullException(nameof(file));
            var nameBytes = ToUtf8(name, nameof(name));
            var fileBytes = ToUtf8(file, nameof(file));
            hash = new byte[16];
            ComputeHash(nameBytes, 0, nameBytes.Length, fileBytes, 0, fileBytes.Length, hash, 0);
        }

        internal PropertyIdentity(string name, string file, byte[] hash)
        {
            Name = name;
            File = file;
            this.hash = hash;
        }

        /// <summary>속성 이름.</summary>
        public string Name { get; }

        /// <summary>시험 파일의 저장소 상대 경로.</summary>
        public string File { get; }

        /// <summary>신원 해시(FNV-1a 128)의 소문자 16진 32자.</summary>
        public string HashHex
        {
            get
            {
                if (hashHex == null)
                {
                    var chars = new char[32];
                    for (var i = 0; i < 16; i++)
                    {
                        chars[2 * i] = "0123456789abcdef"[hash[i] >> 4];
                        chars[(2 * i) + 1] = "0123456789abcdef"[hash[i] & 15];
                    }

                    hashHex = new string(chars);
                }

                return hashHex;
            }
        }

        internal byte[] Hash => hash;

        /// <summary>
        /// 신원 해시: FNV-1a 128(<c>"noru-sim-identity-v1\n"</c> + 이름 + <c>"\n"</c> + 파일)의 UTF-8 바이트, 큰 끝 16바이트.
        /// </summary>
        internal static void ComputeHash(byte[] name, int nameOffset, int nameCount, byte[] file, int fileOffset, int fileCount, byte[] destination, int offset)
        {
            var fnv = Fnv128.Create();
            fnv.Append(HashPrefix, 0, HashPrefix.Length);
            fnv.Append(name, nameOffset, nameCount);
            fnv.Append((byte)'\n');
            fnv.Append(file, fileOffset, fileCount);
            fnv.WriteTo(destination, offset);
        }

        internal byte[] NameBytes() => StrictUtf8.GetBytes(Name);

        internal byte[] FileBytes() => StrictUtf8.GetBytes(File);

        /// <inheritdoc />
        public bool Equals(PropertyIdentity? other) =>
            other != null && string.Equals(Name, other.Name, StringComparison.Ordinal) && string.Equals(File, other.File, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as PropertyIdentity);

        /// <inheritdoc />
        public override int GetHashCode() => hash[0] | (hash[1] << 8) | (hash[2] << 16) | (hash[3] << 24);

        /// <inheritdoc />
        public override string ToString() => Name + " (" + File + ")";

        private static byte[] ToUtf8(string value, string parameter)
        {
            byte[] bytes;
            try
            {
                bytes = StrictUtf8.GetBytes(value);
            }
            catch (EncoderFallbackException e)
            {
                throw new ArgumentException("올바른 UTF-16 문자열이 아니다.", parameter, e);
            }

            if (bytes.Length > MaxPartBytes)
            {
                throw new ArgumentException("UTF-8로 " + MaxPartBytes + "바이트를 넘는다.", parameter);
            }

            return bytes;
        }
    }
}
