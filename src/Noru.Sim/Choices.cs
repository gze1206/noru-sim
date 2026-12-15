using System;
using System.Collections.Generic;

namespace Noru.Sim
{
    /// <summary>
    /// 생성기가 난수를 뽑는 유일한 통로. 뽑은 값은 모두 원자로 기록된다.
    /// </summary>
    public sealed class Choices
    {
        /// <summary>시행 하나의 원자 수 상한.</summary>
        public const int MaxAtoms = 16384;

        private Choices()
        {
        }

        /// <summary>시드에서 무작위로 뽑는 선택 통로를 만든다.</summary>
        public static Choices FromSeed(ulong seed) => throw new NotImplementedException();

        /// <summary>기록한 테이프를 엄격 읽기로 재생하는 선택 통로를 만든다.</summary>
        public static Choices Replay(IReadOnlyList<Atom> tape) => throw new NotImplementedException();

        /// <summary><c>[0, width)</c>의 값 하나를 뽑아 기록한다.</summary>
        public ulong Draw(ulong width) => throw new NotImplementedException();

        /// <summary>지금까지 기록한 원자.</summary>
        public IReadOnlyList<Atom> Recorded => throw new NotImplementedException();
    }
}
