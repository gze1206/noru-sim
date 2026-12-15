using System;

namespace Noru.Sim.Xunit
{
    /// <summary>시드의 출처.</summary>
    public enum SeedSource
    {
        /// <summary>환경 변수 <c>NORU_SIM_SEED</c>.</summary>
        Environment,

        /// <summary>시험 특성 <see cref="NoruSimSeedAttribute"/>.</summary>
        Attribute,

        /// <summary>운영체제 엔트로피.</summary>
        Entropy,
    }

    /// <summary>정한 시드와 출처.</summary>
    public readonly struct ResolvedSeed
    {
        /// <summary>시드와 출처를 묶는다.</summary>
        public ResolvedSeed(ulong seed, SeedSource source)
        {
            Seed = seed;
            Source = source;
        }

        /// <summary>시드.</summary>
        public ulong Seed { get; }

        /// <summary>출처.</summary>
        public SeedSource Source { get; }

        /// <summary>출처를 사람이 읽는 말로 적는다.</summary>
        public string SourceText => throw new NotImplementedException();
    }

    /// <summary>시드 우선순위: 환경 변수 → 시험 특성 → 운영체제 엔트로피.</summary>
    public static class SeedResolver
    {
        /// <summary>시드를 정한다. 엔트로피는 앞의 둘이 모두 없을 때만 한 번 부른다.</summary>
        /// <exception cref="FormatException">환경 변수 값이 10진수나 <c>0x</c> 16진수 <c>ulong</c>이 아니다.</exception>
        public static ResolvedSeed Resolve(string? environmentValue, ulong? attributeSeed, Func<ulong> entropy) =>
            throw new NotImplementedException();
    }
}
