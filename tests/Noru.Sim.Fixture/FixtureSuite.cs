using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Noru.Sim.Fixture
{
    /// <summary>
    /// 엔진의 프레임워크 간 동치 시험(GH-2 AC-11)이 대상별 빌드에서 돌리는 고정 속성 묶음.
    /// 결과를 줄 단위 문자열로 내고, 시험은 두 대상의 줄을 바이트 단위로 대조한다.
    /// </summary>
    public static class FixtureSuite
    {
        private const string File = "tests/Noru.Sim.Fixture/FixtureSuite.cs";

        public static string[] Run()
        {
            var lines = new List<string>();

            var rng = new SplitMix64(ulong.MaxValue);
            lines.Add("splitmix|" + string.Join(",", Enumerable.Range(0, 4).Select(_ => rng.NextUInt64().ToString(CultureInfo.InvariantCulture))));
            var below = new SplitMix64(0);
            lines.Add("below|" + string.Join(",", new ulong[] { 1, 2, 3, 10, (1UL << 63) + 1, ulong.MaxValue }.Select(n => below.Below(n).ToString(CultureInfo.InvariantCulture))));

            var integer = new PropertyIdentity("int_below_1000", File);
            var list = new PropertyIdentity("list_sum_below_100", File);
            var bytes = new PropertyIdentity("bytes_without_large", File);
            var mixed = new PropertyIdentity("mixed_generators", File);
            var wide = new PropertyIdentity("long_below_12345", File);
            var pass = new PropertyIdentity("always_true", File);
            lines.Add("identity|" + integer.HashHex + "|" + list.HashHex);

            var mixedGen =
                from n in Gen.Int(0, 6)
                from tag in Gen.OneOf(Gen.Constant("a"), Gen.Bool().Select(b => b ? "t" : "f"))
                from xs in Gen.List(Gen.Int(0, 255).Where(x => x % 3 != 0), n)
                select new KeyValuePair<string, IReadOnlyList<int>>(tag, xs);

            for (ulong seed = 1; seed <= 5; seed++)
            {
                lines.Add(Line("int", Property.Check(integer, seed, Gen.Int(0, int.MaxValue), x => x < 1000)));
                lines.Add(Line("list", Property.Check(list, seed, Gen.List(Gen.Int(0, 1000), 50), xs => xs.Sum() < 100)));
                lines.Add(Line("bytes", Property.Check(bytes, seed, Gen.Bytes(32), bs => bs.All(b => b < 200))));
                lines.Add(Line("mixed", Property.Check(mixed, seed, mixedGen, kv => kv.Value.Sum() < 300 || kv.Key != "t")));
                lines.Add(Line("long", Property.Check(wide, seed, Gen.Long(-1000000000000L, 1000000000000L), x => x < 12345)));
                lines.Add(Line("pass", Property.Check(pass, seed, Gen.List(Gen.Int(-5, 5), 10), _ => true)));
            }

            var failed = Property.Check(list, 9, Gen.List(Gen.Int(0, 1000), 50), xs => xs.Sum() < 100);
            lines.Add(Line("replay-strict", Property.Replay(list, failed.Failure!.Token!, Gen.List(Gen.Int(0, 1000), 50), xs => xs.Sum() < 100)));
            lines.Add(Line("replay-lenient", Property.Replay(list, failed.Failure.Token!, Gen.List(Gen.Int(0, 1000), 50), xs => xs.Sum() < 50, ReplayMode.Lenient)));
            lines.Add(Line("replay-foreign", Property.Replay(integer, failed.Failure.Token!, Gen.Int(0, 10), _ => true)));

            foreach (var text in new[] { "nsim1_", "nsim1_AAAA", "bad", failed.Failure.Token!.Substring(0, 20) })
            {
                ReplayToken.TryDecode(text, out _, out var diagnostic);
                lines.Add("decode|" + text + "|" + diagnostic);
            }

            return lines.ToArray();
        }

        private static string Line<T>(string name, PropertyResult<T> r)
        {
            var parts = new List<string>
            {
                name,
                "seed=" + r.Seed.ToString(CultureInfo.InvariantCulture),
                r.Outcome.ToString(),
                "trials=" + r.TrialsRun.ToString(CultureInfo.InvariantCulture),
                "runs=" + r.ShrinkRuns.ToString(CultureInfo.InvariantCulture),
                "exhausted=" + (r.ShrinkBudgetExhausted ? "1" : "0"),
                r.Diagnostic ?? string.Empty,
            };
            if (r.Failure != null)
            {
                parts.Add(r.Failure.Identity);
                parts.Add(r.Failure.InputText);
                parts.Add(r.Failure.Token ?? "-");
                parts.Add(string.Join(",", r.Failure.Tape.Select(a => a.ToString())));
            }

            foreach (var other in r.OtherFailures)
            {
                parts.Add("other:" + other.Identity + "=" + other.InputText + "=" + other.Token);
            }

            return string.Join("|", parts);
        }
    }
}
