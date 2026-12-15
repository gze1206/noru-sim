using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Noru.Sim;
using Xunit;

public class TokenTests
{
    private static Atom A(ulong value, ulong width) => new Atom(value, width);

    private static readonly Gen<IReadOnlyList<int>> ListGen = Gen.List(Gen.Int(0, 1000), 50);

    // GH-2 AC-8
    [Fact]
    public void IdentityHashMatchesReference()
    {
        Assert.Equal("87c06fec81db036f730e3a4b3950f191", new PropertyIdentity("prop", "tests/x.cs").HashHex);
        Assert.Equal("43ce24145ac0adeda6f31f66ab27b87f", new PropertyIdentity("속성", "t/한.cs").HashHex);
        Assert.Throws<ArgumentException>(() => new PropertyIdentity(new string('a', 1025), "f"));
        Assert.Throws<ArgumentException>(() => new PropertyIdentity("n", new string('가', 342)));
    }

    // GH-2 AC-8
    [Fact]
    public void Crc32CMatchesCheckValue()
    {
        var data = Encoding.ASCII.GetBytes("123456789");
        Assert.Equal(0xE3069283u, Crc32C.Compute(data, 0, data.Length));
    }

    // GH-2 AC-8
    [Fact]
    public void FailureTokenRoundTripsAndReplays()
    {
        var r = Property.Check(TestIds.Id, 11, ListGen, xs => xs.Sum() < 100);
        var token = r.Failure!.Token!;
        Assert.StartsWith("nsim1_", token);
        Assert.True(ReplayToken.TryDecode(token, out var decoded, out var diagnostic), diagnostic?.ToString());
        Assert.Equal(token, decoded!.Encode());
        Assert.Equal(11UL, decoded.Seed);
        Assert.Equal(TestIds.Id, decoded.Identity);
        Assert.Equal(r.Failure.Tape, decoded.Tape);

        var replay = Property.Replay(TestIds.Id, token, ListGen, xs => xs.Sum() < 100);
        Assert.Equal(PropertyOutcome.Failed, replay.Outcome);
        Assert.Equal(r.Failure.InputText, replay.Failure!.InputText);
        Assert.Equal(token, replay.Failure.Token);
    }

    // GH-2 AC-8
    [Fact]
    public void CorruptedCrcIsRejected()
    {
        var token = new ReplayToken(5, TestIds.Id, new[] { A(3, 7), A(1, 2) }).Encode()!;
        var chars = token.ToCharArray();
        var at = Base64Position(token, 10);
        chars[at] = chars[at] == 'A' ? 'B' : 'A';
        Assert.False(ReplayToken.TryDecode(new string(chars), out var decoded, out var diagnostic));
        Assert.Null(decoded);
        Assert.Equal("CRC", diagnostic!.Code);

        var replay = Property.Replay(TestIds.Id, new string(chars), Gen.Int(0, 6), _ => true);
        Assert.Equal(PropertyOutcome.InvalidToken, replay.Outcome);
        Assert.Contains("CRC", replay.Diagnostic);
    }

    private static int Base64Position(string token, int offset) => ReplayToken.Prefix.Length + offset;

    // GH-2 AC-9
    [Fact]
    public void ForeignTokenIsRefusedWithoutRunning()
    {
        var owner = new PropertyIdentity("other_property", "tests/other.cs");
        var token = new ReplayToken(1, owner, new[] { A(3, 11) }).Encode()!;
        var runs = 0;
        var r = Property.Replay(TestIds.Id, token, Gen.Int(0, 10), _ => { runs++; });
        Assert.Equal(PropertyOutcome.IdentityMismatch, r.Outcome);
        Assert.Equal(0, runs);
        Assert.Contains("other_property", r.Diagnostic);
        Assert.Contains("tests/other.cs", r.Diagnostic);
    }

    // GH-2 AC-10
    [Theory]
    [InlineData(new ulong[] { 3, 21 })]
    [InlineData(new ulong[] { })]
    [InlineData(new ulong[] { 3, 11, 1, 2 })]
    public void StrictReplayRejectsShapeMismatch(ulong[] flat)
    {
        var tape = new List<Atom>();
        for (var i = 0; i < flat.Length; i += 2) tape.Add(A(flat[i], flat[i + 1]));
        var token = new ReplayToken(1, TestIds.Id, tape).Encode()!;
        var r = Property.Replay(TestIds.Id, token, Gen.Int(0, 10), _ => true);
        Assert.Equal(PropertyOutcome.ShapeMismatch, r.Outcome);
        Assert.NotNull(r.Diagnostic);

        var lenient = Property.Replay(TestIds.Id, token, Gen.Int(0, 10), _ => true, ReplayMode.Lenient);
        Assert.Equal(PropertyOutcome.Passed, lenient.Outcome);
    }

    // GH-2 AC-10
    [Fact]
    public void StrictReplayReportsShapeMismatchEvenWhenBodyFailsOrRejects()
    {
        var token = new ReplayToken(1, TestIds.Id, new[] { A(3, 11), A(1, 2) }).Encode()!;
        var failing = Property.Replay(TestIds.Id, token, Gen.Int(0, 10), _ => throw new InvalidOperationException());
        Assert.Equal(PropertyOutcome.ShapeMismatch, failing.Outcome);
        var falsified = Property.Replay(TestIds.Id, token, Gen.Int(0, 10), _ => false);
        Assert.Equal(PropertyOutcome.ShapeMismatch, falsified.Outcome);
        var rejected = Property.Replay(TestIds.Id, token, Gen.Int(0, 10).Where(_ => false), _ => true);
        Assert.Equal(PropertyOutcome.ShapeMismatch, rejected.Outcome);
    }

    // GH-2 AC-10
    [Fact]
    public void StrictReplayOfMatchingShapePasses()
    {
        var token = new ReplayToken(1, TestIds.Id, new[] { A(3, 11) }).Encode()!;
        Assert.Equal(PropertyOutcome.Passed, Property.Replay(TestIds.Id, token, Gen.Int(0, 10), x => x == 3).Outcome);
    }

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    private static long Check(string input, out bool ok, out TokenDiagnostic? diagnostic)
    {
        ReplayToken? token = null;
        diagnostic = null;
        var before = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            ok = ReplayToken.TryDecode(input, out token, out diagnostic);
        }
        catch (Exception e)
        {
            throw new Xunit.Sdk.XunitException("처리하지 않은 예외: " + e);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (ok)
        {
            Assert.Equal(input, token!.Encode());
            Assert.True(allocated <= input.Length + (16L * token.Tape.Count) + 8192, "할당 " + allocated + ", 입력 " + input.Length + ", 원자 " + token.Tape.Count);
        }
        else
        {
            Assert.NotNull(diagnostic);
            Assert.True(allocated <= input.Length + 8192, "거부 할당 " + allocated + ", 입력 " + input.Length + ", " + diagnostic);
        }

        return allocated;
    }

    private static string ValidToken(ref SplitMix64 rng)
    {
        var name = new string('n', (int)rng.Below(40)) + (rng.Below(2) == 0 ? "속성" : "_p");
        var file = "tests/" + new string('f', (int)rng.Below(40)) + ".cs";
        var count = (int)rng.Below(65);
        var tape = new Atom[count];
        for (var i = 0; i < count; i++)
        {
            var width = rng.Below(4) switch
            {
                0 => 2UL,
                1 => 1 + rng.Below(1000),
                2 => ulong.MaxValue,
                _ => 1 + rng.Below(ulong.MaxValue),
            };
            tape[i] = A(rng.Below(width), width);
        }

        return new ReplayToken(rng.NextUInt64(), new PropertyIdentity(name, file), tape).Encode()!;
    }

    // GH-2 AC-15
    [Fact]
    public void FuzzRandomPayloads()
    {
        var rng = new SplitMix64(20261215);
        Check(ValidToken(ref rng), out _, out _);
        for (var n = 0; n < 10000; n++)
        {
            var bytes = new byte[(int)rng.Below(4097)];
            for (var i = 0; i < bytes.Length; i++) bytes[i] = (byte)rng.Below(256);
            Check(ReplayToken.Prefix + Base64Url.Encode(bytes, 0, bytes.Length), out _, out _);
        }
    }

    // GH-2 AC-15
    [Fact]
    public void FuzzMutatedTokens()
    {
        var rng = new SplitMix64(20261215);
        var accepted = 0;
        for (var n = 0; n < 10000; n++)
        {
            var token = ValidToken(ref rng);
            Assert.True(ReplayToken.TryDecode(token, out _, out var d0), d0?.ToString());
            string mutated;
            switch (rng.Below(3))
            {
                case 0:
                    var chars = token.ToCharArray();
                    var at = (int)rng.Below((ulong)chars.Length);
                    var pool = Alphabet + "=+/!가 ";
                    chars[at] = pool[(int)rng.Below((ulong)pool.Length)];
                    mutated = new string(chars);
                    break;
                case 1:
                    mutated = token.Substring(0, (int)rng.Below((ulong)token.Length));
                    break;
                default:
                    var extra = new StringBuilder();
                    var k = 1 + (int)rng.Below(8);
                    for (var i = 0; i < k; i++) extra.Append(Alphabet[(int)rng.Below(64)]);
                    mutated = token + extra;
                    break;
            }

            Check(mutated, out var ok, out _);
            if (ok) accepted++;
        }

        // 바꾼 문자가 원래와 같은 경우만 다시 받는다.
        Assert.True(accepted < 500, "받은 변형 " + accepted);
    }

    // GH-2 AC-15
    [Fact]
    public void FuzzOverLimitInputsAreRejected()
    {
        var rng = new SplitMix64(20261215);
        for (var n = 0; n < 10000; n++)
        {
            string input;
            var kind = rng.Below(3);
            if (kind == 0)
            {
                input = ReplayToken.Prefix + new string('A', ReplayToken.MaxLength - ReplayToken.Prefix.Length + 1 + (int)rng.Below(4096));
            }
            else if (kind == 1)
            {
                input = RawToken(Encoding.UTF8.GetBytes("p"), Encoding.UTF8.GetBytes("f"), Choices.MaxAtoms + 1 + (int)rng.Below(4000));
            }
            else
            {
                var name = Encoding.UTF8.GetBytes(new string('n', PropertyIdentity.MaxPartBytes + 1 + (int)rng.Below(500)));
                input = rng.Below(2) == 0 ? RawToken(name, new byte[] { 0x66 }, 1) : RawToken(new byte[] { 0x70 }, name, 1);
            }

            Check(input, out var ok, out var diagnostic);
            Assert.False(ok);
            Assert.Contains(diagnostic!.Code, new[] { "LENGTH", "LIMIT" });
        }
    }

    // GH-2 AC-15
    [Theory]
    [InlineData("TRAILING")]
    [InlineData("ATOM")]
    public void LargeTapeRejectedLateDoesNotAllocateAtomArray(string code)
    {
        var input = RawToken(Encoding.UTF8.GetBytes("p"), Encoding.UTF8.GetBytes("f"), Choices.MaxAtoms, code == "TRAILING", code == "ATOM");
        Check(input, out _, out _);
        Check(input, out var ok, out var diagnostic);
        Assert.False(ok);
        Assert.Equal(code, diagnostic!.Code);
    }

    private static string RawToken(byte[] name, byte[] file, int atoms, bool trailing = false, bool badLastAtom = false)
    {
        var payload = new List<byte>(Encoding.ASCII.GetBytes("NSIM")) { 1, 0 };
        payload.AddRange(new byte[8]);
        Uleb(payload, (ulong)name.Length);
        payload.AddRange(name);
        Uleb(payload, (ulong)file.Length);
        payload.AddRange(file);
        var hash = new byte[16];
        PropertyIdentity.ComputeHash(name, 0, name.Length, file, 0, file.Length, hash, 0);
        payload.AddRange(hash);
        Uleb(payload, (ulong)atoms);
        for (var i = 0; i < atoms; i++)
        {
            payload.Add(badLastAtom && i == atoms - 1 ? (byte)0 : (byte)1);
            payload.Add(0);
        }

        if (trailing) payload.Add(0);

        var bytes = payload.ToArray();
        var crc = Crc32C.Compute(bytes, 0, bytes.Length);
        var all = bytes.Concat(new[] { (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc }).ToArray();
        return ReplayToken.Prefix + Base64Url.Encode(all, 0, all.Length);
    }

    private static void Uleb(List<byte> output, ulong value)
    {
        while (value >= 0x80)
        {
            output.Add((byte)(value | 0x80));
            value >>= 7;
        }

        output.Add((byte)value);
    }
}
