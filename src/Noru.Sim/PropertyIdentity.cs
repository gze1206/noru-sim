using System;

namespace Noru.Sim
{
    /// <summary>
    /// 속성 신원: 속성 이름과 시험 파일의 저장소 상대 경로. 재생 토큰과 실패 저장 파일 이름이 이 신원의 해시를 쓴다.
    /// </summary>
    public sealed class PropertyIdentity : IEquatable<PropertyIdentity>
    {
        /// <summary>이름과 파일 각각의 UTF-8 바이트 수 상한.</summary>
        public const int MaxPartBytes = 1024;

        /// <summary>신원을 만든다.</summary>
        /// <exception cref="ArgumentException">이름이나 파일이 UTF-8로 1,024바이트를 넘거나 올바른 UTF-16이 아니다.</exception>
        public PropertyIdentity(string name, string file)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            File = file ?? throw new ArgumentNullException(nameof(file));
        }

        /// <summary>속성 이름.</summary>
        public string Name { get; }

        /// <summary>시험 파일의 저장소 상대 경로.</summary>
        public string File { get; }

        /// <summary>신원 해시(FNV-1a 128)의 소문자 16진 32자.</summary>
        public string HashHex => throw new NotImplementedException();

        /// <inheritdoc />
        public bool Equals(PropertyIdentity? other) => throw new NotImplementedException();

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as PropertyIdentity);

        /// <inheritdoc />
        public override int GetHashCode() => throw new NotImplementedException();
    }
}
