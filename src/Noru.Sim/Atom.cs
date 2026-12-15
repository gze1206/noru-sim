using System;

namespace Noru.Sim
{
    /// <summary>선택 테이프의 원자. <see cref="Value"/>는 <c>0 ≤ 값 &lt; 폭</c>이고 축소 방향은 0이다.</summary>
    public readonly struct Atom : IEquatable<Atom>
    {
        /// <summary>원자를 만든다.</summary>
        /// <exception cref="ArgumentOutOfRangeException">폭이 0이거나 값이 폭 이상이다.</exception>
        public Atom(ulong value, ulong width)
        {
            if (width == 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (value >= width) throw new ArgumentOutOfRangeException(nameof(value));
            Value = value;
            Width = width;
        }

        /// <summary>뽑은 값.</summary>
        public ulong Value { get; }

        /// <summary>값의 범위 크기.</summary>
        public ulong Width { get; }

        /// <inheritdoc />
        public bool Equals(Atom other) => Value == other.Value && Width == other.Width;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Atom other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((int)(Value * 31 + Width));

        /// <inheritdoc />
        public override string ToString() => Value + "/" + Width;
    }
}
