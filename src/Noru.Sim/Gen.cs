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
        public Gen<TResult> Select<TResult>(Func<T, TResult> selector) => throw new NotImplementedException();

        /// <summary>조건을 만족하는 값만 남긴다. 버린 입력은 시행으로 세지 않는다.</summary>
        public Gen<T> Where(Func<T, bool> predicate) => throw new NotImplementedException();

        /// <summary>만든 값으로 다음 생성기를 골라 이어서 만든다.</summary>
        public Gen<TResult> SelectMany<TResult>(Func<T, Gen<TResult>> selector) => throw new NotImplementedException();

        /// <summary>질의 식 <c>from a in g1 from b in g2 select ...</c>를 지원한다.</summary>
        public Gen<TResult> SelectMany<TMiddle, TResult>(Func<T, Gen<TMiddle>> selector, Func<T, TMiddle, TResult> resultSelector) =>
            throw new NotImplementedException();
    }

    /// <summary>기본 생성기.</summary>
    public static class Gen
    {
        /// <summary>선택 통로를 직접 쓰는 생성기를 만든다.</summary>
        public static Gen<T> Create<T>(Func<Choices, T> generate) => throw new NotImplementedException();

        /// <summary>늘 같은 값을 내는 생성기. 원자를 뽑지 않는다.</summary>
        public static Gen<T> Constant<T>(T value) => throw new NotImplementedException();

        /// <summary><c>[min, max]</c>(양 끝 포함)의 정수. 원자 하나(폭 <c>max - min + 1</c>, 값 <c>x - min</c>)를 뽑는다.</summary>
        public static Gen<int> Int(int min, int max) => throw new NotImplementedException();

        /// <summary><c>[min, max]</c>(양 끝 포함)의 64비트 정수.</summary>
        public static Gen<long> Long(long min, long max) => throw new NotImplementedException();

        /// <summary>불리언. 폭 2 원자 하나를 뽑는다(1이면 참).</summary>
        public static Gen<bool> Bool() => throw new NotImplementedException();

        /// <summary>길이 <c>0 ~ maxLength</c>의 바이트 열. 목록과 같은 계속·끝 원자를 쓴다.</summary>
        public static Gen<byte[]> Bytes(int maxLength) => throw new NotImplementedException();

        /// <summary>길이 <c>0 ~ maxLength</c>의 목록.</summary>
        public static Gen<IReadOnlyList<T>> List<T>(Gen<T> element, int maxLength) => throw new NotImplementedException();

        /// <summary>생성기 하나를 골라(폭 = 개수인 원자) 그 생성기로 만든다.</summary>
        public static Gen<T> OneOf<T>(params Gen<T>[] generators) => throw new NotImplementedException();
    }
}
