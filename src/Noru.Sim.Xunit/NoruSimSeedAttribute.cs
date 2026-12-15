using System;

namespace Noru.Sim.Xunit
{
    /// <summary>
    /// 속성 시험의 고정 시드. 환경 변수 <c>NORU_SIM_SEED</c>가 없을 때 쓴다. 둘 다 없으면 실행마다 운영체제 엔트로피로 시드를 정한다.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class NoruSimSeedAttribute : Attribute
    {
        /// <summary>시드를 정한다.</summary>
        public NoruSimSeedAttribute(ulong seed)
        {
            Seed = seed;
        }

        /// <summary>시드.</summary>
        public ulong Seed { get; }
    }
}
