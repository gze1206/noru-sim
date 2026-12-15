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

        public PropertyFailure<T> ToFailure() => new PropertyFailure<T>(Identity!, Input, Tape, Error!);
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

        public static PropertyResult<T> Run<T>(ulong seed, Gen<T> gen, Action<T> body, PropertyOptions options)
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
                        return new PropertyResult<T>(PropertyOutcome.Failed, seed, passed + 1)
                        {
                            Failure = trial.ToFailure(),
                        };
                }
            }

            return new PropertyResult<T>(PropertyOutcome.Passed, seed, passed);
        }
    }
}
