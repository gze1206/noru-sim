using System;
using System.Linq;
using Noru.Sim;
using Xunit;

public class TapeTests
{
    // GH-2 AC-3
    [Fact]
    public void EveryDrawIsRecordedAsAtom()
    {
        var choices = Choices.FromSeed(5);
        var widths = new ulong[] { 1, 2, 10, 1000, ulong.MaxValue };
        var values = widths.Select(w => choices.Draw(w)).ToArray();
        Assert.Equal(widths.Length, choices.Recorded.Count);
        for (var i = 0; i < widths.Length; i++)
        {
            Assert.Equal(widths[i], choices.Recorded[i].Width);
            Assert.Equal(values[i], choices.Recorded[i].Value);
            Assert.True(values[i] < widths[i]);
        }
    }

    // GH-2 AC-3
    [Fact]
    public void ReplayingRecordedTapeGivesSameValues()
    {
        var first = Choices.FromSeed(99);
        var widths = new ulong[] { 3, 7, 1UL << 40, 2, 2, 256 };
        var values = widths.Select(w => first.Draw(w)).ToArray();
        var replay = Choices.Replay(first.Recorded.ToArray());
        Assert.Equal(values, widths.Select(w => replay.Draw(w)).ToArray());
        Assert.Equal(first.Recorded, replay.Recorded);
    }

    // GH-2 AC-3
    [Fact]
    public void DrawZeroWidthThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Choices.FromSeed(1).Draw(0));
    }
}
