using System;
using System.Collections.Generic;
using System.Linq;
using Noru.Sim;
using Xunit;

/// <summary>심은 버그를 켜고 끌 수 있는 예제 델타 코덱. 상태는 필드 세 개(int, int, byte)다.</summary>
public enum PlantedBug
{
    None,
    MissingChangedBit,
    EqualValueBitSet,
    AcceptNonCanonical,
}

public readonly record struct State(int A, int B, byte C);

public sealed class DeltaCodec
{
    public DeltaCodec(PlantedBug bug) => Bug = bug;

    public PlantedBug Bug { get; }

    // 형식: 마스크 바이트(비트 0=A, 1=B, 2=C) 뒤에 바뀐 필드 값(A·B는 4바이트 작은 끝, C는 1바이트).
    // 심은 버그: MissingChangedBit는 C의 비트를 빠뜨리고, EqualValueBitSet은 B가 같아도 B 비트를 세우고,
    // AcceptNonCanonical은 이전과 같은 값을 담은 필드도 받는다.
    public byte[] Encode(State previous, State current)
    {
        var mask = 0;
        if (previous.A != current.A) mask |= 1;
        if (previous.B != current.B || Bug == PlantedBug.EqualValueBitSet) mask |= 2;
        if (previous.C != current.C && Bug != PlantedBug.MissingChangedBit) mask |= 4;
        var bytes = new List<byte> { (byte)mask };
        if ((mask & 1) != 0) bytes.AddRange(BitConverter.GetBytes(current.A));
        if ((mask & 2) != 0) bytes.AddRange(BitConverter.GetBytes(current.B));
        if ((mask & 4) != 0) bytes.Add(current.C);
        return bytes.ToArray();
    }

    public bool TryDecode(State previous, IReadOnlyList<byte> bytes, out State current)
    {
        current = previous;
        if (bytes.Count < 1 || bytes[0] > 7) return false;
        var mask = bytes[0];
        var at = 1;
        int a = previous.A, b = previous.B;
        var c = previous.C;
        if ((mask & 1) != 0)
        {
            if (!ReadInt(bytes, ref at, out a) || (a == previous.A && Bug != PlantedBug.AcceptNonCanonical)) return false;
        }

        if ((mask & 2) != 0)
        {
            if (!ReadInt(bytes, ref at, out b) || (b == previous.B && Bug != PlantedBug.AcceptNonCanonical)) return false;
        }

        if ((mask & 4) != 0)
        {
            if (at >= bytes.Count) return false;
            c = bytes[at++];
            if (c == previous.C && Bug != PlantedBug.AcceptNonCanonical) return false;
        }

        if (at != bytes.Count) return false;
        current = new State(a, b, c);
        return true;
    }

    private static bool ReadInt(IReadOnlyList<byte> bytes, ref int at, out int value)
    {
        value = 0;
        if (bytes.Count - at < 4) return false;
        value = bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16) | (bytes[at + 3] << 24);
        at += 4;
        return true;
    }
}

public class DeltaCodecTests
{
    private static readonly Gen<State> SmallState =
        from a in Gen.Int(0, 3)
        from b in Gen.Int(0, 3)
        from c in Gen.Int(0, 3)
        select new State(a, b, (byte)c);

    private static readonly Gen<(State Previous, State Current)> Pairs =
        from p in SmallState
        from c in SmallState
        select (p, c);

    // 마스크와 필드 값을 따로 뽑아, 같은 값 비트가 선 비정규 입력이 자주 나오게 한다.
    private static readonly Gen<(State Previous, byte[] Bytes)> Encodings =
        from p in SmallState
        from mask in Gen.Int(0, 7)
        from a in Gen.Int(0, 3)
        from b in Gen.Int(0, 3)
        from c in Gen.Int(0, 3)
        select (p, Build(mask, a, b, c));

    private static byte[] Build(int mask, int a, int b, int c)
    {
        var bytes = new List<byte> { (byte)mask };
        if ((mask & 1) != 0) bytes.AddRange(BitConverter.GetBytes(a));
        if ((mask & 2) != 0) bytes.AddRange(BitConverter.GetBytes(b));
        if ((mask & 4) != 0) bytes.Add((byte)c);
        return bytes.ToArray();
    }

    private static readonly PropertyIdentity RoundTrip = new PropertyIdentity("delta_round_trip", "tests/Noru.Sim.Tests/DeltaCodecTests.cs");
    private static readonly PropertyIdentity MinimalMask = new PropertyIdentity("delta_minimal_mask", "tests/Noru.Sim.Tests/DeltaCodecTests.cs");
    private static readonly PropertyIdentity Canonical = new PropertyIdentity("delta_canonical_decode", "tests/Noru.Sim.Tests/DeltaCodecTests.cs");

    private static Action<(State Previous, State Current)> RoundTripBody(DeltaCodec codec) => pair =>
    {
        var ok = codec.TryDecode(pair.Previous, codec.Encode(pair.Previous, pair.Current), out var decoded);
        Property.Assert(ok && decoded == pair.Current, "round_trip");
    };

    private static Action<(State Previous, State Current)> MinimalMaskBody(DeltaCodec codec) => pair =>
    {
        var expected = (pair.Previous.A != pair.Current.A ? 1 : 0) | (pair.Previous.B != pair.Current.B ? 2 : 0) | (pair.Previous.C != pair.Current.C ? 4 : 0);
        Property.Assert(codec.Encode(pair.Previous, pair.Current)[0] == expected, "minimal_mask");
    };

    private static Action<(State Previous, byte[] Bytes)> CanonicalBody(DeltaCodec codec) => input =>
    {
        if (codec.TryDecode(input.Previous, input.Bytes, out var decoded))
        {
            Property.Assert(codec.Encode(input.Previous, decoded).SequenceEqual(input.Bytes), "canonical_only");
        }
    };

    // GH-2 AC-12
    [Fact]
    public void CorrectCodecPassesAllProperties()
    {
        var codec = new DeltaCodec(PlantedBug.None);
        Assert.Equal(PropertyOutcome.Passed, Property.Check(RoundTrip, 1, Pairs, RoundTripBody(codec)).Outcome);
        Assert.Equal(PropertyOutcome.Passed, Property.Check(MinimalMask, 1, Pairs, MinimalMaskBody(codec)).Outcome);
        Assert.Equal(PropertyOutcome.Passed, Property.Check(Canonical, 1, Encodings, CanonicalBody(codec)).Outcome);
    }

    private static void AssertCaughtShrunkAndReplayed<T>(PropertyIdentity id, Gen<T> gen, Action<T> body, string identity, string minimal)
    {
        var r = Property.Check(id, 1, gen, body);
        Assert.Equal(PropertyOutcome.Failed, r.Outcome);
        Assert.Equal(identity, r.Failure!.Identity);
        Assert.Equal(minimal, r.Failure.InputText);
        Assert.False(r.ShrinkBudgetExhausted);
        var replay = Property.Replay(id, r.Failure.Token!, gen, body);
        Assert.Equal(PropertyOutcome.Failed, replay.Outcome);
        Assert.Equal(identity, replay.Failure!.Identity);
        Assert.Equal(r.Failure.InputText, replay.Failure.InputText);
    }

    // GH-2 AC-12
    [Fact]
    public void MissingChangedBitIsCaught()
    {
        var codec = new DeltaCodec(PlantedBug.MissingChangedBit);
        AssertCaughtShrunkAndReplayed(RoundTrip, Pairs, RoundTripBody(codec), "assert:round_trip",
            "(State { A = 0, B = 0, C = 0 }, State { A = 0, B = 0, C = 1 })");
    }

    // GH-2 AC-12
    [Fact]
    public void EqualValueBitIsCaught()
    {
        var codec = new DeltaCodec(PlantedBug.EqualValueBitSet);
        AssertCaughtShrunkAndReplayed(MinimalMask, Pairs, MinimalMaskBody(codec), "assert:minimal_mask",
            "(State { A = 0, B = 0, C = 0 }, State { A = 0, B = 0, C = 0 })");
    }

    // GH-2 AC-12
    [Fact]
    public void NonCanonicalAcceptanceIsCaught()
    {
        var codec = new DeltaCodec(PlantedBug.AcceptNonCanonical);
        AssertCaughtShrunkAndReplayed(Canonical, Encodings, CanonicalBody(codec), "assert:canonical_only",
            "(State { A = 0, B = 0, C = 0 }, 0x0100000000)");
    }
}
