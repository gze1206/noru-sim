using System;
using System.Collections.Generic;

namespace Noru.Sim
{
    internal enum TrialStatus
    {
        Pass,
        Reject,
        Fail,
        Overflow,
        ShapeMismatch,
    }

    internal sealed class Trial<T>
    {
        public Trial(TrialStatus status, T input, IReadOnlyList<Atom> tape, Exception? error)
        {
            Status = status;
            Input = input;
            Tape = tape;
            Error = error;
            Identity = error == null ? null : Runner.IdentityOf(error);
        }

        public TrialStatus Status { get; }

        public T Input { get; }

        public IReadOnlyList<Atom> Tape { get; }

        public Exception? Error { get; }

        public string? Identity { get; }

        public PropertyFailure<T> ToFailure(ulong seed, PropertyIdentity identity) =>
            new PropertyFailure<T>(Identity!, Input, Tape, Error!)
            {
                Token = ReplayToken.CreateUnchecked(seed, identity, Tape).Encode(),
            };
    }

    internal static class Runner
    {
        public static string IdentityOf(Exception error) =>
            error is PropertyAssertionException assertion
                ? "assert:" + assertion.AssertionName
                : "error:" + error.GetType().FullName;

        public static Trial<T> RunTrial<T>(Choices choices, Gen<T> gen, Action<T> body)
        {
            var input = default(T)!;
            Exception? error = null;
            var rejected = false;
            try
            {
                input = gen.Generate(choices);
                body(input);
            }
            catch (GenerationRejectedException)
            {
                rejected = true;
            }
            catch (Exception e)
            {
                error = e;
            }

            var tape = choices.Recorded;
            if (choices.Overflowed) return new Trial<T>(TrialStatus.Overflow, input, tape, null);
            if (choices.ShapeMismatch || (error == null && !rejected && choices.HasUnreadAtoms))
            {
                return new Trial<T>(TrialStatus.ShapeMismatch, input, tape, null);
            }

            if (rejected) return new Trial<T>(TrialStatus.Reject, input, tape, null);
            return error == null
                ? new Trial<T>(TrialStatus.Pass, input, tape, null)
                : new Trial<T>(TrialStatus.Fail, input, tape, error);
        }

        public static PropertyResult<T> Run<T>(PropertyIdentity identity, ulong seed, Gen<T> gen, Action<T> body, PropertyOptions options)
        {
            var rng = new SplitMix64(seed);
            var passed = 0;
            var rejections = 0;
            var maxRejections = (long)options.Trials * 10;
            while (passed < options.Trials)
            {
                var trial = RunTrial(Choices.FromSeed(rng.NextUInt64()), gen, body);
                switch (trial.Status)
                {
                    case TrialStatus.Pass:
                        passed++;
                        break;
                    case TrialStatus.Reject:
                        if (++rejections > maxRejections)
                        {
                            return new PropertyResult<T>(PropertyOutcome.GenerationFailed, seed, passed)
                            {
                                Diagnostic = "입력 생성 실패: 거르기가 입력을 " + rejections + "번 버렸다(상한 " + maxRejections + ").",
                            };
                        }

                        break;
                    case TrialStatus.Overflow:
                        return new PropertyResult<T>(PropertyOutcome.TapeOverflow, seed, passed)
                        {
                            Diagnostic = "테이프 넘침: 시행 하나의 원자 수가 " + Choices.MaxAtoms + "을 넘었다.",
                        };
                    default:
                        return Shrink(identity, seed, passed + 1, gen, body, trial, options);
                }
            }

            return new PropertyResult<T>(PropertyOutcome.Passed, seed, passed);
        }

        public static PropertyResult<T> ShrinkFrom<T>(PropertyIdentity identity, ulong seed, IReadOnlyList<Atom> tape, Gen<T> gen, Action<T> body, PropertyOptions options)
        {
            var trial = RunTrial(Choices.Lenient(tape), gen, body);
            switch (trial.Status)
            {
                case TrialStatus.Fail:
                    return Shrink(identity, seed, 1, gen, body, trial, options);
                case TrialStatus.Overflow:
                    return new PropertyResult<T>(PropertyOutcome.TapeOverflow, seed, 1)
                    {
                        Diagnostic = "테이프 넘침: 시행 하나의 원자 수가 " + Choices.MaxAtoms + "을 넘었다.",
                    };
                case TrialStatus.Reject:
                    return new PropertyResult<T>(PropertyOutcome.GenerationFailed, seed, 0)
                    {
                        Diagnostic = "입력 생성 실패: 거르기가 테이프의 입력을 버렸다.",
                    };
                default:
                    return new PropertyResult<T>(PropertyOutcome.Passed, seed, 1);
            }
        }

        public static PropertyResult<T> Replay<T>(PropertyIdentity identity, string token, Gen<T> gen, Action<T> body, ReplayMode mode, PropertyOptions options)
        {
            if (!ReplayToken.TryDecode(token, out var decoded, out var diagnostic))
            {
                return new PropertyResult<T>(PropertyOutcome.InvalidToken, 0, 0)
                {
                    Diagnostic = "토큰을 받을 수 없다: " + diagnostic,
                };
            }

            if (!decoded!.Identity.Equals(identity))
            {
                return new PropertyResult<T>(PropertyOutcome.IdentityMismatch, decoded.Seed, 0)
                {
                    Diagnostic = "다른 속성의 토큰이다. 토큰 주인: 이름 '" + decoded.Identity.Name + "', 파일 '" + decoded.Identity.File
                        + "'. 지금 속성: 이름 '" + identity.Name + "', 파일 '" + identity.File + "'.",
                };
            }

            if (mode == ReplayMode.Lenient) return ShrinkFrom(identity, decoded.Seed, decoded.Tape, gen, body, options);

            var choices = Choices.Replay(decoded.Tape);
            var trial = RunTrial(choices, gen, body);
            switch (trial.Status)
            {
                case TrialStatus.Pass:
                    return new PropertyResult<T>(PropertyOutcome.Passed, decoded.Seed, 1);
                case TrialStatus.Fail:
                    return new PropertyResult<T>(PropertyOutcome.Failed, decoded.Seed, 1) { Failure = trial.ToFailure(decoded.Seed, identity) };
                case TrialStatus.ShapeMismatch:
                    return new PropertyResult<T>(PropertyOutcome.ShapeMismatch, decoded.Seed, 1)
                    {
                        Diagnostic = "테이프 모양 불일치: " + choices.MismatchDetail,
                    };
                case TrialStatus.Reject:
                    return new PropertyResult<T>(PropertyOutcome.GenerationFailed, decoded.Seed, 0)
                    {
                        Diagnostic = "입력 생성 실패: 거르기가 토큰의 입력을 버렸다.",
                    };
                default:
                    return new PropertyResult<T>(PropertyOutcome.TapeOverflow, decoded.Seed, 1)
                    {
                        Diagnostic = "테이프 넘침: 시행 하나의 원자 수가 " + Choices.MaxAtoms + "을 넘었다.",
                    };
            }
        }

        private static PropertyResult<T> Shrink<T>(PropertyIdentity identity, ulong seed, int trialsRun, Gen<T> gen, Action<T> body, Trial<T> start, PropertyOptions options)
        {
            var shrinker = new Shrinker<T>(gen, body, options.ShrinkBudget, start);
            shrinker.Run();
            var others = new PropertyFailure<T>[shrinker.Others.Count];
            for (var i = 0; i < others.Length; i++) others[i] = shrinker.Others[i].ToFailure(seed, identity);
            return new PropertyResult<T>(PropertyOutcome.Failed, seed, trialsRun)
            {
                Failure = shrinker.Best.ToFailure(seed, identity),
                OtherFailures = others,
                ShrinkRuns = shrinker.Runs,
                ShrinkBudgetExhausted = shrinker.Exhausted,
            };
        }
    }
}
