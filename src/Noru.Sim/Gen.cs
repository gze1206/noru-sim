using System;
using System.Collections.Generic;

namespace Noru.Sim
{
    /// <summary>
    /// 값 생성기. 선택 테이프(<see cref="Choices"/>)로만 난수를 뽑는다.
    /// </summary>
    /// <typeparam name="T">만드는 값의 형식.</typeparam>
    public sealed class Gen<T>
    {
        private const int WhereAttempts = 10;

        private readonly Func<Choices, T> generate;

        internal Gen(Func<Choices, T> generate)
        {
            this.generate = generate;
        }

        /// <summary>선택 통로에서 값 하나를 만든다.</summary>
        public T Generate(Choices choices)
        {
            if (choices == null) throw new ArgumentNullException(nameof(choices));
            return generate(choices);
        }

        /// <summary>만든 값을 바꾼다.</summary>
        public Gen<TResult> Select<TResult>(Func<T, TResult> selector)
        {
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            return new Gen<TResult>(c => selector(generate(c)));
        }

        /// <summary>조건을 만족하는 값만 남긴다. 버린 입력은 시행으로 세지 않는다.</summary>
        public Gen<T> Where(Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            return new Gen<T>(c =>
            {
                for (var attempt = 0; attempt < WhereAttempts; attempt++)
                {
                    var value = generate(c);
                    if (predicate(value)) return value;
                }

                throw new GenerationRejectedException();
            });
        }

        /// <summary>만든 값으로 다음 생성기를 골라 이어서 만든다.</summary>
        public Gen<TResult> SelectMany<TResult>(Func<T, Gen<TResult>> selector)
        {
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            return new Gen<TResult>(c => selector(generate(c)).Generate(c));
        }

        /// <summary>질의 식 <c>from a in g1 from b in g2 select ...</c>를 지원한다.</summary>
        public Gen<TResult> SelectMany<TMiddle, TResult>(Func<T, Gen<TMiddle>> selector, Func<T, TMiddle, TResult> resultSelector)
        {
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            if (resultSelector == null) throw new ArgumentNullException(nameof(resultSelector));
            return new Gen<TResult>(c =>
            {
                var first = generate(c);
                return resultSelector(first, selector(first).Generate(c));
            });
        }
    }

    /// <summary>기본 생성기.</summary>
    public static class Gen
    {
        // 무작위 모드에서 목록이 한 원소 더 이어질 확률(7/8, 평균 길이 약 7).
        private const ulong ContinueNumerator = 7;
        private const ulong ContinueDenominator = 8;

        /// <summary>선택 통로를 직접 쓰는 생성기를 만든다.</summary>
        public static Gen<T> Create<T>(Func<Choices, T> generate)
        {
            if (generate == null) throw new ArgumentNullException(nameof(generate));
            return new Gen<T>(generate);
        }

        /// <summary>늘 같은 값을 내는 생성기. 원자를 뽑지 않는다.</summary>
        public static Gen<T> Constant<T>(T value) => new Gen<T>(_ => value);

        /// <summary><c>[min, max]</c>(양 끝 포함)의 정수. 원자 하나(폭 <c>max - min + 1</c>, 값 <c>x - min</c>)를 뽑는다.</summary>
        public static Gen<int> Int(int min, int max)
        {
            if (min > max) throw new ArgumentOutOfRangeException(nameof(max));
            var width = (ulong)((long)max - min) + 1;
            return new Gen<int>(c => (int)(min + (long)c.Draw(width)));
        }

        /// <summary><c>[min, max]</c>(양 끝 포함)의 64비트 정수. 원자 하나를 뽑는다.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/>이 <paramref name="max"/>보다 크거나 범위가 64비트 전체다.</exception>
        public static Gen<long> Long(long min, long max)
        {
            if (min > max) throw new ArgumentOutOfRangeException(nameof(max));
            var width = unchecked((ulong)(max - min) + 1);
            if (width == 0) throw new ArgumentOutOfRangeException(nameof(max), "폭이 2^64인 범위는 원자 하나로 나타낼 수 없다.");
            return new Gen<long>(c => unchecked(min + (long)c.Draw(width)));
        }

        /// <summary>불리언. 폭 2 원자 하나를 뽑는다(1이면 참).</summary>
        public static Gen<bool> Bool() => new Gen<bool>(c => c.Draw(2) == 1);

        /// <summary>길이 <c>0 ~ maxLength</c>의 바이트 열. 목록과 같은 계속·끝 원자를 쓴다.</summary>
        public static Gen<byte[]> Bytes(int maxLength)
        {
            var list = List(new Gen<byte>(c => (byte)c.Draw(256)), maxLength);
            return new Gen<byte[]>(c =>
            {
                var items = list.Generate(c);
                var bytes = new byte[items.Count];
                for (var i = 0; i < bytes.Length; i++) bytes[i] = items[i];
                return bytes;
            });
        }

        /// <summary>길이 <c>0 ~ maxLength</c>의 목록.</summary>
        public static Gen<IReadOnlyList<T>> List<T>(Gen<T> element, int maxLength)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            if (maxLength < 0) throw new ArgumentOutOfRangeException(nameof(maxLength));
            return new Gen<IReadOnlyList<T>>(c =>
            {
                var items = new List<T>();
                while (items.Count < maxLength && c.DrawWeighted(ContinueNumerator, ContinueDenominator))
                {
                    items.Add(element.Generate(c));
                }

                return items;
            });
        }

        /// <summary>생성기 하나를 골라(폭 = 개수인 원자) 그 생성기로 만든다.</summary>
        public static Gen<T> OneOf<T>(params Gen<T>[] generators)
        {
            if (generators == null) throw new ArgumentNullException(nameof(generators));
            if (generators.Length == 0) throw new ArgumentException("생성기가 하나 이상 있어야 한다.", nameof(generators));
            var copy = (Gen<T>[])generators.Clone();
            foreach (var g in copy)
            {
                if (g == null) throw new ArgumentNullException(nameof(generators));
            }

            return new Gen<T>(c => copy[(int)c.Draw((ulong)copy.Length)].Generate(c));
        }
    }
}

namespace Noru.Sim
{
    /// <summary><see cref="Gen{T}.Where"/>가 입력을 버릴 때 난다. 실행기는 버린 입력을 시행으로 세지 않는다.</summary>
    internal sealed class GenerationRejectedException : Exception
    {
        public GenerationRejectedException()
            : base("거르기가 입력을 버렸다.")
        {
        }
    }
}
