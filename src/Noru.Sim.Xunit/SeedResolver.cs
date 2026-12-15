using System;
using System.Globalization;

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
        public string SourceText
        {
            get
            {
                switch (Source)
                {
                    case SeedSource.Environment:
                        return "환경 변수 " + NoruSim.SeedVariable;
                    case SeedSource.Attribute:
                        return "시험 특성 NoruSimSeed";
                    default:
                        return "운영체제 엔트로피";
                }
            }
        }

        /// <inheritdoc />
        public override string ToString() => Seed.ToString(CultureInfo.InvariantCulture) + " (출처: " + SourceText + ")";
    }

    /// <summary>시드 우선순위: 환경 변수 → 시험 특성 → 운영체제 엔트로피.</summary>
    public static class SeedResolver
    {
        /// <summary>시드를 정한다. 엔트로피는 앞의 둘이 모두 없을 때만 한 번 부른다.</summary>
        /// <exception cref="FormatException">환경 변수 값이 10진수나 <c>0x</c> 16진수 <c>ulong</c>이 아니다.</exception>
        public static ResolvedSeed Resolve(string? environmentValue, ulong? attributeSeed, Func<ulong> entropy)
        {
            if (entropy == null) throw new ArgumentNullException(nameof(entropy));
            var text = environmentValue?.Trim();
            if (!string.IsNullOrEmpty(text)) return new ResolvedSeed(Parse(text!), SeedSource.Environment);
            if (attributeSeed.HasValue) return new ResolvedSeed(attributeSeed.Value, SeedSource.Attribute);
            return new ResolvedSeed(entropy(), SeedSource.Entropy);
        }

        private static ulong Parse(string text)
        {
            var hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
            var ok = hex
                ? ulong.TryParse(text.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
                : ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
            if (!ok) throw new FormatException(NoruSim.SeedVariable + " 값 '" + text + "'를 읽을 수 없다. 10진수나 0x 16진수 ulong을 쓴다.");
            return value;
        }
    }
}
