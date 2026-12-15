using System;

namespace Noru.Sim
{
    /// <summary>
    /// SplitMix64 난수 생성기. 같은 시드는 모든 대상과 런타임에서 같은 수열을 낸다(정수 연산만 쓴다).
    /// </summary>
    public struct SplitMix64
    {
        private ulong state;

        /// <summary>시드로 생성기를 만든다.</summary>
        public SplitMix64(ulong seed)
        {
            state = seed;
        }

        /// <summary>다음 64비트 값을 낸다.</summary>
        public ulong NextUInt64()
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// <c>[0, n)</c>의 값을 거부 표본추출로 낸다. <paramref name="n"/>이 1이면 난수를 소비하지 않고 0을 낸다.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/>이 0이다.</exception>
        public ulong Below(ulong n)
        {
            throw new NotImplementedException();
        }
    }
}
