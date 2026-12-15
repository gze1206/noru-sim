using System;
using System.Collections.Generic;

namespace Noru.Sim
{
    /// <summary>속성 실행 설정.</summary>
    public sealed class PropertyOptions
    {
        /// <summary>통과해야 하는 시행 수. 기본 100.</summary>
        public int Trials { get; set; } = 100;

        /// <summary>축소 후보 실행 수의 상한. 기본 10,000.</summary>
        public int ShrinkBudget { get; set; } = 10000;
    }

    /// <summary>토큰 테이프를 읽는 방식.</summary>
    public enum ReplayMode
    {
        /// <summary>엄격 읽기. 사용자가 준 토큰에 쓴다. 원자 수와 폭이 정확히 맞아야 한다.</summary>
        Strict,

        /// <summary>관대 읽기. 저장한 실패에 쓴다. 실패하면 그 테이프에서 축소한다.</summary>
        Lenient,
    }

    /// <summary>속성 실행의 결말.</summary>
    public enum PropertyOutcome
    {
        /// <summary>모든 시행이 통과했다.</summary>
        Passed,

        /// <summary>속성이 실패했다.</summary>
        Failed,

        /// <summary>거르기가 입력을 계속 버려 입력을 만들지 못했다.</summary>
        GenerationFailed,

        /// <summary>시행의 원자 수가 상한을 넘었다.</summary>
        TapeOverflow,

        /// <summary>엄격 재생에서 테이프 모양이 속성과 맞지 않았다.</summary>
        ShapeMismatch,

        /// <summary>토큰의 속성 신원이 지금 속성과 다르다.</summary>
        IdentityMismatch,

        /// <summary>토큰을 디코드할 수 없다.</summary>
        InvalidToken,
    }

    /// <summary>실패 하나: 신원, 입력, 테이프, 예외.</summary>
    /// <typeparam name="T">입력 형식.</typeparam>
    public sealed class PropertyFailure<T>
    {
        internal PropertyFailure(string identity, T input, IReadOnlyList<Atom> tape, Exception exception)
        {
            Identity = identity;
            Input = input;
            Tape = tape;
            Exception = exception;
            InputText = ValueText.Format(input);
        }

        /// <summary>실패 신원(<c>assert:이름</c> 또는 <c>error:예외 형식</c>).</summary>
        public string Identity { get; }

        /// <summary>실패한 입력.</summary>
        public T Input { get; }

        /// <summary>입력을 문화권과 무관하게 적은 문자열.</summary>
        public string InputText { get; }

        /// <summary>입력을 만든 테이프.</summary>
        public IReadOnlyList<Atom> Tape { get; }

        /// <summary>속성이 낸 예외.</summary>
        public Exception Exception { get; }

        /// <summary>이 실패를 다시 내는 재생 토큰. 토큰이 길이 상한을 넘으면 <c>null</c>이다.</summary>
        public string? Token { get; internal set; }
    }

    /// <summary>속성 실행 결과.</summary>
    /// <typeparam name="T">입력 형식.</typeparam>
    public sealed class PropertyResult<T>
    {
        internal PropertyResult(PropertyOutcome outcome, ulong seed, int trialsRun)
        {
            Outcome = outcome;
            Seed = seed;
            TrialsRun = trialsRun;
        }

        /// <summary>결말.</summary>
        public PropertyOutcome Outcome { get; }

        /// <summary>실행 시드.</summary>
        public ulong Seed { get; }

        /// <summary>돌린 시행 수(버린 입력 제외).</summary>
        public int TrialsRun { get; }

        /// <summary>목표 실패(축소 결과). 실패가 아니면 <c>null</c>.</summary>
        public PropertyFailure<T>? Failure { get; internal set; }

        /// <summary>축소 중 만난 다른 신원의 실패. 신원마다 가장 작은 것 하나.</summary>
        public IReadOnlyList<PropertyFailure<T>> OtherFailures { get; internal set; } = Array.Empty<PropertyFailure<T>>();

        /// <summary>축소 예산을 다 써서 멈췄는지.</summary>
        public bool ShrinkBudgetExhausted { get; internal set; }

        /// <summary>실행한 축소 후보 수.</summary>
        public int ShrinkRuns { get; internal set; }

        /// <summary>실패하지 않은 결말(입력 생성 실패, 모양 불일치 등)의 설명.</summary>
        public string? Diagnostic { get; internal set; }
    }

    /// <summary>속성 본문에서 이름 붙은 어서션 실패를 낸다.</summary>
    public sealed class PropertyAssertionException : Exception
    {
        /// <summary>어서션 이름으로 예외를 만든다.</summary>
        public PropertyAssertionException(string name)
            : base("속성 어서션 실패: " + name)
        {
            AssertionName = name;
        }

        /// <summary>어서션 이름. 실패 신원은 <c>assert:이름</c>이다.</summary>
        public string AssertionName { get; }
    }

    /// <summary>속성 실행기.</summary>
    public static class Property
    {
        /// <summary>조건이 거짓이면 <c>assert:name</c> 신원으로 실패한다.</summary>
        public static void Assert(bool condition, string name)
        {
            if (!condition) throw new PropertyAssertionException(name);
        }

        /// <summary>시드로 속성을 돌린다. 본문이 예외를 던지면 실패다.</summary>
        public static PropertyResult<T> Check<T>(PropertyIdentity identity, ulong seed, Gen<T> gen, Action<T> body, PropertyOptions? options = null)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            if (gen == null) throw new ArgumentNullException(nameof(gen));
            if (body == null) throw new ArgumentNullException(nameof(body));
            return Runner.Run(identity, seed, gen, body, Validate(options));
        }

        /// <summary>시드로 속성을 돌린다. 술어가 거짓이면 <c>assert:property</c> 신원으로 실패한다.</summary>
        public static PropertyResult<T> Check<T>(PropertyIdentity identity, ulong seed, Gen<T> gen, Func<T, bool> predicate, PropertyOptions? options = null)
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            return Check(identity, seed, gen, AsBody(predicate), options);
        }

        /// <summary>
        /// 주어진 테이프를 관대 읽기로 재생해 실패하면 그 테이프에서 축소를 시작한다. 통과하면 <see cref="PropertyOutcome.Passed"/>다.
        /// 저장한 실패를 다시 돌리거나 축소 시작점을 정해 시험할 때 쓴다.
        /// </summary>
        public static PropertyResult<T> ShrinkFrom<T>(PropertyIdentity identity, IReadOnlyList<Atom> tape, Gen<T> gen, Action<T> body, PropertyOptions? options = null)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            if (tape == null) throw new ArgumentNullException(nameof(tape));
            if (gen == null) throw new ArgumentNullException(nameof(gen));
            if (body == null) throw new ArgumentNullException(nameof(body));
            return Runner.ShrinkFrom(identity, 0, tape, gen, body, Validate(options));
        }

        /// <summary>술어 형태의 <see cref="ShrinkFrom{T}(PropertyIdentity, IReadOnlyList{Atom}, Gen{T}, Action{T}, PropertyOptions)"/>.</summary>
        public static PropertyResult<T> ShrinkFrom<T>(PropertyIdentity identity, IReadOnlyList<Atom> tape, Gen<T> gen, Func<T, bool> predicate, PropertyOptions? options = null)
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            return ShrinkFrom(identity, tape, gen, AsBody(predicate), options);
        }

        /// <summary>
        /// 토큰으로 재생한다. 먼저 토큰의 신원을 지금 속성과 대조하고, 다르면 시행 없이 <see cref="PropertyOutcome.IdentityMismatch"/>다.
        /// <see cref="ReplayMode.Strict"/>는 시행 하나만 돌리고 모양이 맞지 않으면 <see cref="PropertyOutcome.ShapeMismatch"/>다.
        /// <see cref="ReplayMode.Lenient"/>는 관대 읽기로 재생하고 실패하면 축소한다.
        /// </summary>
        public static PropertyResult<T> Replay<T>(PropertyIdentity identity, string token, Gen<T> gen, Action<T> body, ReplayMode mode = ReplayMode.Strict, PropertyOptions? options = null)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            if (gen == null) throw new ArgumentNullException(nameof(gen));
            if (body == null) throw new ArgumentNullException(nameof(body));
            return Runner.Replay(identity, token, gen, body, mode, Validate(options));
        }

        /// <summary>술어 형태의 <see cref="Replay{T}(PropertyIdentity, string, Gen{T}, Action{T}, ReplayMode, PropertyOptions)"/>.</summary>
        public static PropertyResult<T> Replay<T>(PropertyIdentity identity, string token, Gen<T> gen, Func<T, bool> predicate, ReplayMode mode = ReplayMode.Strict, PropertyOptions? options = null)
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            return Replay(identity, token, gen, AsBody(predicate), mode, options);
        }

        internal static Action<T> AsBody<T>(Func<T, bool> predicate) => value => Assert(predicate(value), "property");

        internal static PropertyOptions Validate(PropertyOptions? options)
        {
            options = options ?? new PropertyOptions();
            if (options.Trials < 1) throw new ArgumentOutOfRangeException(nameof(options), "Trials는 1 이상이다.");
            if (options.ShrinkBudget < 0) throw new ArgumentOutOfRangeException(nameof(options), "ShrinkBudget은 0 이상이다.");
            return options;
        }
    }
}
