using System;
using Noru.Sim;
using Xunit;

public class RandomTests
{
    // GH-2 AC-1
    [Theory]
    [InlineData(0UL, new ulong[] {
        0xE220A8397B1DCDAFUL, 0x6E789E6AA1B965F4UL, 0x06C45D188009454FUL, 0xF88BB8A8724C81ECUL,
        0x1B39896A51A8749BUL, 0x53CB9F0C747EA2EAUL, 0x2C829ABE1F4532E1UL, 0xC584133AC916AB3CUL,
        0x3EE5789041C98AC3UL, 0xF3B8488C368CB0A6UL, 0x657EECDD3CB13D09UL, 0xC2D326E0055BDEF6UL,
        0x8621A03FE0BBDB7BUL, 0x8E1F7555983AA92FUL, 0xB54E0F1600CC4D19UL, 0x84BB3F97971D80ABUL })]
    [InlineData(1UL, new ulong[] {
        0x910A2DEC89025CC1UL, 0xBEEB8DA1658EEC67UL, 0xF893A2EEFB32555EUL, 0x71C18690EE42C90BUL,
        0x71BB54D8D101B5B9UL, 0xC34D0BFF90150280UL, 0xE099EC6CD7363CA5UL, 0x85E7BB0F12278575UL,
        0x491718DE357E3DA8UL, 0xCB435C8E74616796UL, 0x6775DC7701564F61UL, 0x9AFCD44D14CF8BFEUL,
        0x7476CF8A4BAA5DC0UL, 0x87B341D690D7A28AUL, 0x6F9B6DAE6F4C57A8UL, 0x2AC2CE17A5794A3BUL })]
    [InlineData(ulong.MaxValue, new ulong[] {
        0xE4D971771B652C20UL, 0xE99FF867DBF682C9UL, 0x382FF84CB27281E9UL, 0x6D1DB36CCBA982D2UL,
        0xB4A0472E578069AEUL, 0xD31DADBDA438BB33UL, 0xF14F2CF802083FA5UL, 0x405DA438A39E8064UL,
        0xC4FEA708156E0C84UL, 0x031E50FE7BBD6E1CUL, 0x03B234961E71CF15UL, 0xCE755952D3025DA7UL,
        0x01C9558BD006BADBUL, 0xDD90E10F6F7C1C8AUL, 0x354D0DF8B25878C1UL, 0xACEEA13CA07E34E8UL })]
    public void SplitMix64MatchesReferenceVectors(ulong seed, ulong[] expected)
    {
        var rng = new SplitMix64(seed);
        var actual = new ulong[expected.Length];
        for (var i = 0; i < actual.Length; i++) actual[i] = rng.NextUInt64();
        Assert.Equal(expected, actual);
    }

    // GH-2 AC-2
    [Fact]
    public void BelowMatchesReferenceVector()
    {
        var rng = new SplitMix64(0);
        var actual = new[]
        {
            rng.Below(1), rng.Below(2), rng.Below(3), rng.Below(10),
            rng.Below((1UL << 63) + 1), rng.Below(ulong.MaxValue),
        };
        Assert.Equal(new ulong[] { 0, 1, 0, 9, 8686239339925766635UL, 1961750202426094747UL }, actual);
    }

    // GH-2 AC-2
    [Fact]
    public void BelowOneDoesNotConsume()
    {
        var a = new SplitMix64(42);
        var b = new SplitMix64(42);
        Assert.Equal(0UL, a.Below(1));
        Assert.Equal(b.NextUInt64(), a.NextUInt64());
    }

    // GH-2 AC-2
    [Fact]
    public void BelowZeroThrows()
    {
        var rng = new SplitMix64(0);
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.Below(0));
    }

    // GH-2 AC-2
    [Fact]
    public void BelowStaysInRange()
    {
        var rng = new SplitMix64(7);
        foreach (var n in new ulong[] { 2, 3, 5, 7, 1000, (1UL << 32) + 3, ulong.MaxValue - 1 })
            for (var i = 0; i < 1000; i++)
                Assert.True(rng.Below(n) < n);
    }
}
