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

        private readonly ChoiceMode mode;
        private readonly Atom[]? source;
        private readonly List<Atom> recorded = new List<Atom>();
        private SplitMix64 rng;
        private int position;
        private string? mismatchDetail;

        private Choices(ChoiceMode mode, SplitMix64 rng, Atom[]? source)
        {
            this.mode = mode;
            this.rng = rng;
            this.source = source;
        }

        /// <summary>시드에서 무작위로 뽑는 선택 통로를 만든다.</summary>
        public static Choices FromSeed(ulong seed) => new Choices(ChoiceMode.Random, new SplitMix64(seed), null);

        /// <summary>기록한 테이프를 엄격 읽기로 재생하는 선택 통로를 만든다.</summary>
        public static Choices Replay(IReadOnlyList<Atom> tape) => new Choices(ChoiceMode.Strict, default, Copy(tape));

        /// <summary>관대 읽기로 재생하는 선택 통로. 축소 후보와 저장한 실패에 쓴다.</summary>
        internal static Choices Lenient(IReadOnlyList<Atom> tape) => new Choices(ChoiceMode.Lenient, default, Copy(tape));

        /// <summary>지금까지 기록한 원자.</summary>
        public IReadOnlyList<Atom> Recorded => recorded;

        /// <summary>엄격 읽기에서 테이프 모양이 맞지 않았는지.</summary>
        internal bool ShapeMismatch { get; private set; }

        /// <summary>원자 수 상한을 넘었는지.</summary>
        internal bool Overflowed { get; private set; }

        /// <summary>모양 불일치의 설명.</summary>
        internal string MismatchDetail =>
            HasUnreadAtoms && !ShapeMismatch
                ? "토큰에 읽지 않은 원자 " + (source!.Length - position) + "개가 남았다."
                : mismatchDetail ?? string.Empty;

        /// <summary>엄격 읽기에서 읽지 않고 남은 원자가 있는지.</summary>
        internal bool HasUnreadAtoms => mode == ChoiceMode.Strict && source != null && position < source.Length;

        /// <summary><c>[0, width)</c>의 값 하나를 뽑아 기록한다.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/>가 0이다.</exception>
        public ulong Draw(ulong width)
        {
            if (width == 0) throw new ArgumentOutOfRangeException(nameof(width));
            return DrawCore(width, 0, 0);
        }

        /// <summary>
        /// 폭 2 원자 하나를 뽑는다. 무작위 모드에서는 <c>numerator / denominator</c> 확률로 1을 낸다.
        /// 재생 모드에서는 다른 원자와 똑같이 테이프를 읽는다.
        /// </summary>
        internal bool DrawWeighted(ulong numerator, ulong denominator) => DrawCore(2, numerator, denominator) == 1;

        private ulong DrawCore(ulong width, ulong numerator, ulong denominator)
        {
            if (recorded.Count >= MaxAtoms)
            {
                Overflowed = true;
                throw new TapeOverflowException();
            }

            ulong value;
            switch (mode)
            {
                case ChoiceMode.Random:
                    value = denominator == 0 ? rng.Below(width) : (rng.Below(denominator) < numerator ? 1UL : 0UL);
                    break;
                case ChoiceMode.Strict:
                    if (position >= source!.Length || source[position].Width != width)
                    {
                        ShapeMismatch = true;
                        mismatchDetail = position >= source.Length
                            ? "토큰의 원자 " + source.Length + "개를 다 읽은 뒤 원자 " + position + "(폭 " + width + ")을 더 뽑았다."
                            : "원자 " + position + "의 폭이 토큰은 " + source[position].Width + ", 속성은 " + width + "이다.";
                        throw new ShapeMismatchException(position, width);
                    }

                    value = source[position++].Value;
                    break;
                default:
                    if (position < source!.Length)
                    {
                        value = source[position++].Value;
                        if (value >= width) value = width - 1;
                    }
                    else
                    {
                        value = 0;
                    }

                    break;
            }

            recorded.Add(new Atom(value, width));
            return value;
        }

        private static Atom[] Copy(IReadOnlyList<Atom> tape)
        {
            if (tape == null) throw new ArgumentNullException(nameof(tape));
            var copy = new Atom[tape.Count];
            for (var i = 0; i < copy.Length; i++) copy[i] = tape[i];
            return copy;
        }

        private enum ChoiceMode
        {
            Random,
            Strict,
            Lenient,
        }
    }

    /// <summary>엄격 읽기에서 테이프 모양이 속성과 맞지 않을 때 난다.</summary>
    public sealed class ShapeMismatchException : Exception
    {
        internal ShapeMismatchException(int position, ulong width)
            : base("테이프 모양 불일치: 원자 " + position + "에서 폭 " + width + "를 기대했다.")
        {
        }
    }

    /// <summary>시행의 원자 수가 <see cref="Choices.MaxAtoms"/>를 넘을 때 난다.</summary>
    public sealed class TapeOverflowException : Exception
    {
        internal TapeOverflowException()
            : base("테이프 넘침: 시행 하나의 원자 수가 " + Choices.MaxAtoms + "을 넘었다.")
        {
        }
    }
}
