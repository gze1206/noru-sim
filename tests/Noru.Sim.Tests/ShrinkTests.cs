using System;
using System.Collections.Generic;
using System.Linq;
using Noru.Sim;
using Xunit;

public class ShrinkTests
{
    private static Atom A(ulong value, ulong width) => new Atom(value, width);

    public static TheoryData<ulong> Seeds()
    {
        var data = new TheoryData<ulong>();
        for (ulong s = 1; s <= 20; s++) data.Add(s);
        return data;
    }

    // GH-2 AC-6
    [Theory]
    [MemberData(nameof(Seeds))]
    public void IntegerShrinksToBoundary(ulong seed)
    {
        var r = Property.Check(TestIds.Id, seed, Gen.Int(0, int.MaxValue), x => x < 1000);
        Assert.Equal(PropertyOutcome.Failed, r.Outcome);
        Assert.Equal(1000, r.Failure!.Input);
        Assert.False(r.ShrinkBudgetExhausted);
    }

    // GH-2 AC-6
    [Theory]
    [MemberData(nameof(Seeds))]
    public void ListSumShrinksToSingleHundred(ulong seed)
    {
        var r = Property.Check(TestIds.Id, seed, Gen.List(Gen.Int(0, 1000), 50), xs => xs.Sum() < 100);
        Assert.Equal(PropertyOutcome.Failed, r.Outcome);
        Assert.Equal(new[] { 100 }, r.Failure!.Input);
        Assert.Equal("[100]", r.Failure.InputText);
        Assert.False(r.ShrinkBudgetExhausted);
    }

    // GH-2 AC-6
    [Fact]
    public void ExhaustedBudgetIsReported()
    {
        var r = Property.Check(TestIds.Id, 3, Gen.List(Gen.Int(0, 1000), 50), xs => xs.Sum() < 100, new PropertyOptions { ShrinkBudget = 3 });
        Assert.Equal(PropertyOutcome.Failed, r.Outcome);
        Assert.True(r.ShrinkBudgetExhausted);
        Assert.Equal(3, r.ShrinkRuns);
    }

    // GH-2 AC-6
    [Fact]
    public void RedistributionReachesDistantAtoms()
    {
        // 국소 최소는 모든 두 원자 쌍의 값 옮기기에 대해 성립해야 한다(거리 제한 없음).
        var gen = Gen.Create(c => Enumerable.Range(0, 10).Select(_ => (int)c.Draw(2)).ToArray());
        var start = Enumerable.Range(0, 10).Select(i => A(i == 0 ? 1UL : 0UL, 2)).ToArray();
        var r = Property.ShrinkFrom(TestIds.Id, start, gen, xs => xs[0] == xs[9]);
        Assert.Equal(PropertyOutcome.Failed, r.Outcome);
        Assert.Equal("[0, 0, 0, 0, 0, 0, 0, 0, 0, 1]", r.Failure!.InputText);
        Assert.False(r.ShrinkBudgetExhausted);
    }

    // GH-2 AC-6
    [Fact]
    public void SpanDeletionTriesEveryLength()
    {
        // 0이 나올 때까지 읽는 열. 첫 값 1 뒤에 1이 3의 배수 개 오고 그다음이 2일 때만 실패한다.
        // [1,1,1,1,2]에서 더 줄이려면 길이 3 구간(원자 1~3)을 지워 [1,2]로 가야 한다.
        var gen = Gen.Create(c =>
        {
            var xs = new List<int>();
            for (var i = 0; i < 10; i++)
            {
                var x = (int)c.Draw(3);
                if (x == 0) break;
                xs.Add(x);
            }

            return xs;
        });
        var start = new[] { A(1, 3), A(1, 3), A(1, 3), A(1, 3), A(2, 3), A(0, 3) };
        Func<List<int>, bool> holds = xs =>
        {
            if (xs.Count == 0 || xs[0] != 1) return true;
            var ones = xs.Skip(1).TakeWhile(x => x == 1).Count();
            return !(ones % 3 == 0 && xs.ElementAtOrDefault(1 + ones) == 2);
        };
        var r = Property.ShrinkFrom(TestIds.Id, start, gen, holds);
        Assert.Equal(PropertyOutcome.Failed, r.Outcome);
        Assert.Equal("[1, 2]", r.Failure!.InputText);
    }

    // GH-2 AC-7
    [Fact]
    public void ShrinkKeepsTargetIdentityAndReportsOthers()
    {
        Action<int> body = x =>
        {
            if (x >= 1000) throw new InvalidOperationException();
            Property.Assert(x < 10, "small");
        };
        var r = Property.ShrinkFrom(TestIds.Id, new[] { A(5000, 10001) }, Gen.Int(0, 10000), body);
        Assert.Equal(PropertyOutcome.Failed, r.Outcome);
        Assert.Equal("error:System.InvalidOperationException", r.Failure!.Identity);
        Assert.Equal(1000, r.Failure.Input);
        var other = Assert.Single(r.OtherFailures);
        Assert.Equal("assert:small", other.Identity);
        Assert.InRange(other.Input, 10, 999);
    }

    // GH-2 AC-20
    [Fact]
    public void MaxLengthListShrinksBelowMaxWithoutShapeErrors()
    {
        var gen = Gen.List(Gen.Int(0, 1000), 50);
        var tape = Enumerable.Range(0, 50).SelectMany(_ => new[] { A(1, 2), A(1000, 1001) }).ToArray();

        var sum = Property.ShrinkFrom(TestIds.Id, tape, gen, xs => xs.Sum() < 1);
        Assert.Equal(PropertyOutcome.Failed, sum.Outcome);
        Assert.Equal(new[] { 1 }, sum.Failure!.Input);
        Assert.Empty(sum.OtherFailures);

        var length = Property.ShrinkFrom(TestIds.Id, tape, gen, xs => xs.Count < 10);
        Assert.Equal(PropertyOutcome.Failed, length.Outcome);
        Assert.Equal(new int[10], length.Failure!.Input);
        Assert.Empty(length.OtherFailures);
    }

    // GH-2 AC-20
    [Fact]
    public void ShrinkFromPassingTapeReportsPassed()
    {
        var r = Property.ShrinkFrom(TestIds.Id, new[] { A(3, 11) }, Gen.Int(0, 10), x => x < 5);
        Assert.Equal(PropertyOutcome.Passed, r.Outcome);
    }
}
