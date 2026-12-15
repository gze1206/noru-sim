using System;
using System.Collections.Generic;

namespace Noru.Sim
{
    /// <summary>
    /// 실패한 테이프를 shortlex 순서로 줄인다. 후보는 관대 읽기로 재생하고, 같은 신원으로 실패하면서
    /// 결과 테이프가 지금보다 작을 때만 받는다.
    /// </summary>
    internal sealed class Shrinker<T>
    {
        // 빠른 패스는 짧은 구간과 가까운 원자 쌍만 본다. 빠른 패스가 더 줄이지 못하면 모든 구간 길이와
        // 모든 원자 쌍을 보는 전수 패스를 돌린다. 그래서 예산 안에서 끝나면 결과는 네 패스 전체에 대한 국소 최소다.
        private static readonly int[] QuickDeleteSizes = { 8, 4, 2, 1 };
        private const int QuickRedistributeWindow = 8;

        private readonly Gen<T> gen;
        private readonly Action<T> body;
        private readonly int budget;
        private readonly string target;
        private readonly List<Trial<T>> others = new List<Trial<T>>();
        private Trial<T> best;

        public Shrinker(Gen<T> gen, Action<T> body, int budget, Trial<T> start)
        {
            this.gen = gen;
            this.body = body;
            this.budget = budget;
            best = start;
            target = start.Identity!;
        }

        public int Runs { get; private set; }

        public bool Exhausted { get; private set; }

        public Trial<T> Best => best;

        public IReadOnlyList<Trial<T>> Others => others;

        public static bool Less(IReadOnlyList<Atom> a, IReadOnlyList<Atom> b)
        {
            if (a.Count != b.Count) return a.Count < b.Count;
            for (var i = 0; i < a.Count; i++)
            {
                if (a[i].Value != b[i].Value) return a[i].Value < b[i].Value;
            }

            return false;
        }

        public void Run()
        {
            var improved = true;
            while (improved && !Exhausted)
            {
                improved = false;
                improved |= DeleteSpans(QuickDeleteSizes);
                improved |= ZeroAtoms();
                improved |= BinarySearchAtoms();
                improved |= Redistribute(QuickRedistributeWindow);
                if (improved || Exhausted) continue;

                improved |= DeleteSpans(AllSizes(best.Tape.Count));
                improved |= Redistribute(int.MaxValue);
            }
        }

        private static int[] AllSizes(int count)
        {
            var sizes = new int[count];
            for (var i = 0; i < count; i++) sizes[i] = count - i;
            return sizes;
        }

        private bool DeleteSpans(int[] sizes)
        {
            var improved = false;
            foreach (var size in sizes)
            {
                var i = 0;
                while (!Exhausted && i + size <= best.Tape.Count)
                {
                    var tape = best.Tape;
                    var candidate = new Atom[tape.Count - size];
                    for (var k = 0; k < i; k++) candidate[k] = tape[k];
                    for (var k = i + size; k < tape.Count; k++) candidate[k - size] = tape[k];
                    if (Try(candidate)) improved = true;
                    else i++;
                }
            }

            return improved;
        }

        private bool ZeroAtoms()
        {
            var improved = false;
            for (var i = 0; !Exhausted && i < best.Tape.Count; i++)
            {
                if (best.Tape[i].Value != 0 && TryValue(i, 0)) improved = true;
            }

            return improved;
        }

        private bool BinarySearchAtoms()
        {
            var improved = false;
            for (var i = 0; !Exhausted && i < best.Tape.Count; i++)
            {
                ulong lo = 0;
                var hi = best.Tape[i].Value;
                while (!Exhausted && lo < hi)
                {
                    var mid = lo + ((hi - lo) / 2);
                    if (TryValue(i, mid))
                    {
                        improved = true;
                        if (i >= best.Tape.Count) break;
                        hi = Math.Min(mid, best.Tape[i].Value);
                    }
                    else
                    {
                        lo = mid + 1;
                    }
                }
            }

            return improved;
        }

        private bool Redistribute(int window)
        {
            var improved = false;
            for (var i = 0; !Exhausted && i < best.Tape.Count; i++)
            {
                for (var j = i + 1; !Exhausted && j < best.Tape.Count && j - i <= window; j++)
                {
                    var from = best.Tape[i];
                    var to = best.Tape[j];
                    var room = to.Width - 1 - to.Value;
                    var amount = Math.Min(from.Value, room);
                    while (!Exhausted && amount > 0)
                    {
                        var candidate = Copy(best.Tape);
                        candidate[i] = new Atom(from.Value - amount, from.Width);
                        candidate[j] = new Atom(to.Value + amount, to.Width);
                        if (Try(candidate))
                        {
                            improved = true;
                            break;
                        }

                        amount /= 2;
                    }

                    if (i >= best.Tape.Count) break;
                }
            }

            return improved;
        }

        private bool TryValue(int index, ulong value)
        {
            var candidate = Copy(best.Tape);
            candidate[index] = new Atom(value, candidate[index].Width);
            return Try(candidate);
        }

        private bool Try(Atom[] candidate)
        {
            if (Runs >= budget)
            {
                Exhausted = true;
                return false;
            }

            Runs++;
            var trial = Runner.RunTrial(Choices.Lenient(candidate), gen, body);
            if (trial.Status != TrialStatus.Fail) return false;
            if (trial.Identity != target)
            {
                RecordOther(trial);
                return false;
            }

            if (!Less(trial.Tape, best.Tape)) return false;
            best = trial;
            return true;
        }

        private void RecordOther(Trial<T> trial)
        {
            for (var i = 0; i < others.Count; i++)
            {
                if (others[i].Identity == trial.Identity)
                {
                    if (Less(trial.Tape, others[i].Tape)) others[i] = trial;
                    return;
                }
            }

            others.Add(trial);
        }

        private static Atom[] Copy(IReadOnlyList<Atom> tape)
        {
            var copy = new Atom[tape.Count];
            for (var i = 0; i < copy.Length; i++) copy[i] = tape[i];
            return copy;
        }
    }
}
