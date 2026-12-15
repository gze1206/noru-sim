using System;
using System.Collections.Generic;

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
    /// </summary>
    public sealed class ReplayToken
    {
        /// <summary>토큰 접두사.</summary>
        public const string Prefix = "nsim1_";

        /// <summary>토큰 문자열 길이 상한.</summary>
        public const int MaxLength = 65536;

        /// <summary>토큰을 만든다.</summary>
        /// <exception cref="ArgumentException">테이프 원자 수가 <see cref="Choices.MaxAtoms"/>를 넘는다.</exception>
        public ReplayToken(ulong seed, PropertyIdentity identity, IReadOnlyList<Atom> tape) => throw new NotImplementedException();

        /// <summary>실행 시드.</summary>
        public ulong Seed => throw new NotImplementedException();

        /// <summary>토큰 주인의 속성 신원.</summary>
        public PropertyIdentity Identity => throw new NotImplementedException();

        /// <summary>재생할 테이프.</summary>
        public IReadOnlyList<Atom> Tape => throw new NotImplementedException();

        /// <summary>정규형 토큰 문자열을 만든다. 길이가 <see cref="MaxLength"/>를 넘으면 <c>null</c>이다.</summary>
        public string? Encode() => throw new NotImplementedException();

        /// <summary>토큰 문자열을 디코드한다. 정규형만 받고, 받지 못하면 진단을 낸다. 예외를 던지지 않는다.</summary>
        public static bool TryDecode(string? text, out ReplayToken? token, out TokenDiagnostic? diagnostic) =>
            throw new NotImplementedException();
    }
}
