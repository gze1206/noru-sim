using System;
using System.Collections.Generic;
using System.Linq;
using Noru.Sim;
using Xunit;

public class GenTests
{
    private static Atom A(ulong value, ulong width) => new Atom(value, width);

    private static void AssertReplays<T>(Gen<T> gen, Func<T, T, bool>? equal = null)
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var first = Choices.FromSeed(seed);
            var value = gen.Generate(first);
            var replay = Choices.Replay(first.Recorded.ToArray());
            var again = gen.Generate(replay);
            Assert.True(equal == null ? EqualityComparer<T>.Default.Equals(value, again) : equal(value, again));
            Assert.Equal(first.Recorded, replay.Recorded);
            var second = gen.Generate(Choices.FromSeed(seed));
            Assert.True(equal == null ? EqualityComparer<T>.Default.Equals(value, second) : equal(value, second));
        }
    }

    // GH-2 AC-4
    [Fact]
    public void IntUsesOneAtomOffsetFromMin()
    {
        Assert.Equal(8, Gen.Int(5, 10).Generate(Choices.Replay(new[] { A(3, 6) })));
        Assert.Equal(int.MinValue, Gen.Int(int.MinValue, int.MaxValue).Generate(Choices.Replay(new[] { A(0, 1UL << 32) })));
        var c = Choices.FromSeed(3);
        var x = Gen.Int(-7, 7).Generate(c);
        Assert.Equal(new[] { A((ulong)(x + 7), 15) }, c.Recorded);
        AssertReplays(Gen.Int(-1000, 1000));
        AssertReplays(Gen.Long(long.MinValue + 1, long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => Gen.Int(2, 1));
    }

    // GH-2 AC-4
    [Fact]
    public void BoolUsesWidthTwoAtom()
    {
        Assert.True(Gen.Bool().Generate(Choices.Replay(new[] { A(1, 2) })));
        Assert.False(Gen.Bool().Generate(Choices.Replay(new[] { A(0, 2) })));
        AssertReplays(Gen.Bool());
    }

    // GH-2 AC-4
    [Fact]
    public void ListUsesContinueAndEndAtoms()
    {
        var gen = Gen.List(Gen.Int(0, 9), 3);
        var tape = new[] { A(1, 2), A(4, 10), A(1, 2), A(7, 10), A(0, 2) };
        Assert.Equal(new[] { 4, 7 }, gen.Generate(Choices.Replay(tape)));
        Assert.Empty(gen.Generate(Choices.Replay(new[] { A(0, 2) })));
        var full = new[] { A(1, 2), A(1, 10), A(1, 2), A(2, 10), A(1, 2), A(3, 10) };
        Assert.Equal(new[] { 1, 2, 3 }, gen.Generate(Choices.Replay(full)));
        AssertReplays(Gen.List(Gen.Int(0, 1000), 50), (a, b) => a.SequenceEqual(b));
    }

    // GH-2 AC-4
    [Fact]
    public void BytesUseListShape()
    {
        var tape = new[] { A(1, 2), A(0xAB, 256), A(0, 2) };
        Assert.Equal(new byte[] { 0xAB }, Gen.Bytes(8).Generate(Choices.Replay(tape)));
        AssertReplays(Gen.Bytes(64), (a, b) => a.SequenceEqual(b));
    }

    // GH-2 AC-4
    [Fact]
    public void OneOfDrawsIndexThenValue()
    {
        var gen = Gen.OneOf(Gen.Constant(-1), Gen.Int(10, 20));
        Assert.Equal(-1, gen.Generate(Choices.Replay(new[] { A(0, 2) })));
        Assert.Equal(15, gen.Generate(Choices.Replay(new[] { A(1, 2), A(5, 11) })));
        AssertReplays(gen);
    }

    // GH-2 AC-4
    [Fact]
    public void CombinatorsDrawOnlyThroughTape()
    {
        var pairs =
            from n in Gen.Int(0, 5)
            from xs in Gen.List(Gen.Int(0, 9).Select(v => v * 2), n)
            select (n, xs.Sum());
        AssertReplays(pairs);
        AssertReplays(Gen.Int(0, 100).Where(v => v % 4 != 0));
        AssertReplays(Gen.Int(0, 3).SelectMany(n => Gen.Bytes(n)), (a, b) => a.SequenceEqual(b));
        AssertReplays(Gen.Create(c => c.Draw(7) + c.Draw(1UL << 50)));
    }
}
