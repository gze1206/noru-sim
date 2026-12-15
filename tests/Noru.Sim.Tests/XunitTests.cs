using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Noru.Sim;
using Noru.Sim.Xunit;
using Xunit;

public sealed class XunitTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "noru-sim-tests", Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string?> env = new Dictionary<string, string?>();
    private readonly List<string> output = new List<string>();
    private readonly List<string> warnings = new List<string>();
    private ulong entropyCalls;

    public XunitTests()
    {
        Directory.CreateDirectory(root);
        env[NoruSim.FailuresDirectoryVariable] = Path.Combine(root, "failures");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(root, true);
        }
        catch (IOException)
        {
        }
    }

    private NoruSimHost Host() => new NoruSimHost(
        name => env.TryGetValue(name, out var v) ? v : null,
        () => 1000 + entropyCalls++,
        root,
        line => { lock (output) output.Add(line); },
        line => { lock (warnings) warnings.Add(line); });

    private static readonly PropertyIdentity Id = new PropertyIdentity("sum_is_small", "tests/sum.cs");
    private static readonly Gen<IReadOnlyList<int>> ListGen = Gen.List(Gen.Int(0, 1000), 50);

    private static Action<IReadOnlyList<int>> SumBelow(int limit) => xs => Property.Assert(xs.Sum() < limit, "sum");

    private NoruSimFailureException Fails(Action action) => Assert.Throws<NoruSimFailureException>(action);

    // GH-2 AC-13
    [Fact]
    public void FailureMessageCarriesSeedInputIdentityTokenAndReplay()
    {
        env[NoruSim.SeedVariable] = "42";
        var e = Fails(() => Host().Check(Id, null, ListGen, SumBelow(100), null));
        var expected = Property.Check(Id, 42, ListGen, SumBelow(100));
        Assert.Contains("42", e.Message);
        Assert.Contains("NORU_SIM_SEED", e.Message);
        Assert.Contains("[100]", e.Message);
        Assert.Contains("assert:sum", e.Message);
        Assert.Contains(expected.Failure!.Token!, e.Message);
        Assert.Contains("NORU_SIM_REPLAY=" + expected.Failure.Token, e.Message);
    }

    // GH-2 AC-13
    [Fact]
    public void ReplayVariableRunsStrictReplay()
    {
        var token = Property.Check(Id, 42, ListGen, SumBelow(100)).Failure!.Token!;
        env[NoruSim.ReplayVariable] = token;
        var e = Fails(() => Host().Check(Id, null, ListGen, SumBelow(100), null));
        Assert.Contains("[100]", e.Message);
        Assert.Equal(0UL, entropyCalls);

        var other = new PropertyIdentity("other", "tests/other.cs");
        var mismatch = Fails(() => Host().Check(other, null, ListGen, SumBelow(100), null));
        Assert.Contains("sum_is_small", mismatch.Message);
        Assert.Contains("tests/sum.cs", mismatch.Message);
    }

    // GH-2 AC-14
    [Fact]
    public void FailuresAreStoredReplayedFirstAndRemovedWhenFixed()
    {
        env[NoruSim.SeedVariable] = "42";
        Fails(() => Host().Check(Id, null, ListGen, SumBelow(100), null));
        var file = Path.Combine(root, "failures", Id.HashHex + ".tokens");
        var lines = File.ReadAllLines(file);
        var stored = Assert.Single(lines);

        env[NoruSim.SeedVariable] = "7";
        var replayed = Fails(() => Host().Check(Id, null, ListGen, SumBelow(100), null));
        Assert.Contains("저장한 실패", replayed.Message);
        Assert.Contains(stored, replayed.Message);

        Host().Check(Id, null, ListGen, SumBelow(int.MaxValue), null);
        Assert.False(File.Exists(file) && File.ReadAllLines(file).Contains(stored));
    }

    // GH-2 AC-14
    [Fact]
    public void LocateUsesEnvironmentThenGitRoot()
    {
        var repo = Path.Combine(root, "repo");
        var nested = Path.Combine(repo, "a", "b");
        Directory.CreateDirectory(nested);
        Directory.CreateDirectory(Path.Combine(repo, ".git"));
        Assert.Equal("/x/y", FailureStore.Locate("/x/y", nested));
        Assert.Equal(Path.Combine(repo, ".noru-sim", "failures"), FailureStore.Locate(null, nested));
        Assert.Equal(Path.Combine(repo, ".noru-sim", "failures"), FailureStore.Locate("", nested));
    }

    // GH-2 AC-14
    [Fact]
    public void StoreKeepsAtMostSixteenDistinctTokens()
    {
        var store = new FailureStore(Path.Combine(root, "cap"), w => warnings.Add(w));
        var tokens = Enumerable.Range(0, 20).Select(i => new ReplayToken((ulong)i, Id, new[] { new Atom((ulong)i, 100) }).Encode()!).ToList();
        foreach (var t in tokens) store.Add(Id, t);
        store.Add(Id, tokens[19]);
        Assert.Equal(tokens.Skip(4), store.Load(Id));
        Assert.Empty(warnings);
    }

    // GH-2 AC-18
    [Fact]
    public void ParallelFailuresWriteOneFilePerProperty()
    {
        env[NoruSim.SeedVariable] = "3";
        var ids = Enumerable.Range(0, 8).Select(i => new PropertyIdentity("prop" + i, "tests/p.cs")).ToArray();
        Parallel.ForEach(ids, id => Assert.Throws<NoruSimFailureException>(() => Host().Check(id, null, ListGen, SumBelow(100), null)));
        var files = Directory.GetFiles(Path.Combine(root, "failures"));
        Assert.Equal(8, files.Length);
        foreach (var id in ids)
        {
            var line = Assert.Single(File.ReadAllLines(Path.Combine(root, "failures", id.HashHex + ".tokens")));
            Assert.True(ReplayToken.TryDecode(line, out var token, out _));
            Assert.Equal(id, token!.Identity);
        }
    }

    // GH-2 AC-18
    [Fact]
    public void CorruptAndForeignLinesWarnAndAreDroppedOnUpdate()
    {
        var dir = Path.Combine(root, "failures");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, Id.HashHex + ".tokens");
        var foreign = new ReplayToken(1, new PropertyIdentity("x", "y.cs"), new[] { new Atom(1, 2) }).Encode()!;
        File.WriteAllLines(file, new[] { "garbage", foreign, "nsim1_AAAA" });

        env[NoruSim.SeedVariable] = "5";
        Host().Check(Id, null, ListGen, SumBelow(int.MaxValue), null);
        Assert.True(warnings.Count >= 3, string.Join("\n", warnings));

        Fails(() => Host().Check(Id, null, ListGen, SumBelow(100), null));
        var lines = File.ReadAllLines(file);
        var line = Assert.Single(lines);
        Assert.True(ReplayToken.TryDecode(line, out _, out _));
    }

    // GH-2 AC-18
    [Fact]
    public void UnwritableDirectoryWarnsAndKeepsPropertyResult()
    {
        var blocker = Path.Combine(root, "blocker");
        File.WriteAllText(blocker, "file, not a directory");
        env[NoruSim.FailuresDirectoryVariable] = blocker;
        env[NoruSim.SeedVariable] = "5";

        Host().Check(Id, null, ListGen, SumBelow(int.MaxValue), null);
        var e = Fails(() => Host().Check(Id, null, ListGen, SumBelow(100), null));
        Assert.Contains("[100]", e.Message);
        Assert.NotEmpty(warnings);
    }

    // GH-2 AC-18
    [Fact]
    public void InvalidDirectoryPathWarnsAndKeepsPropertyResult()
    {
        env[NoruSim.FailuresDirectoryVariable] = Path.Combine(root, "bad\0dir");
        env[NoruSim.SeedVariable] = "5";

        Host().Check(Id, null, ListGen, SumBelow(int.MaxValue), null);
        var e = Fails(() => Host().Check(Id, null, ListGen, SumBelow(100), null));
        Assert.Contains("[100]", e.Message);
        Assert.NotEmpty(warnings);
    }

    // GH-2 AC-19
    [Fact]
    public void SeedPrecedence()
    {
        var calls = 0;
        Func<ulong> entropy = () => (ulong)(500 + calls++);
        var a = SeedResolver.Resolve("77", 5, entropy);
        Assert.Equal((77UL, SeedSource.Environment), (a.Seed, a.Source));
        Assert.Equal(0x1FUL, SeedResolver.Resolve("0x1F", null, entropy).Seed);
        var b1 = SeedResolver.Resolve(null, 5, entropy);
        var b2 = SeedResolver.Resolve("", 5, entropy);
        Assert.Equal((5UL, SeedSource.Attribute), (b1.Seed, b1.Source));
        Assert.Equal((5UL, SeedSource.Attribute), (b2.Seed, b2.Source));
        Assert.Equal(0, calls);
        var c1 = SeedResolver.Resolve(null, null, entropy);
        var c2 = SeedResolver.Resolve(null, null, entropy);
        Assert.Equal(SeedSource.Entropy, c1.Source);
        Assert.NotEqual(c1.Seed, c2.Seed);
        Assert.Equal(2, calls);
        Assert.Throws<FormatException>(() => SeedResolver.Resolve("not a seed", null, entropy));
    }

    // GH-2 AC-19
    [Fact]
    public void HostReportsSeedAndSourceInOutputAndFailure()
    {
        env[NoruSim.SeedVariable] = "9";
        var e1 = Fails(() => Host().Check(Id, 5, ListGen, SumBelow(100), null));
        Assert.Contains("9", e1.Message);
        Assert.Contains("NORU_SIM_SEED", e1.Message);
        Assert.Contains(output, l => l.Contains("9") && l.Contains("NORU_SIM_SEED"));

        env[NoruSim.SeedVariable] = null;
        env[NoruSim.FailuresDirectoryVariable] = Path.Combine(root, "other");
        output.Clear();
        Host().Check(Id, 5, ListGen, SumBelow(int.MaxValue), null);
        Host().Check(Id, 5, ListGen, SumBelow(int.MaxValue), null);
        Assert.Equal(2, output.Count(l => l.Contains("5") && l.Contains("NoruSimSeed")));
        Assert.Equal(0UL, entropyCalls);

        output.Clear();
        Host().Check(Id, null, ListGen, SumBelow(int.MaxValue), null);
        Host().Check(Id, null, ListGen, SumBelow(int.MaxValue), null);
        Assert.Equal(2UL, entropyCalls);
        Assert.Contains(output, l => l.Contains("1000") && l.Contains("엔트로피"));
        Assert.Contains(output, l => l.Contains("1001") && l.Contains("엔트로피"));
    }

    // GH-2 AC-19
    [Fact]
    [NoruSimSeed(123)]
    public void AttributeSeedIsReadFromRunningTest()
    {
        Assert.Equal(123UL, NoruSim.CurrentAttributeSeed());
    }

    // GH-2 AC-13
    [Fact]
    public void CallerFileBecomesRepositoryRelative()
    {
        var repo = Path.Combine(root, "repo2");
        Directory.CreateDirectory(Path.Combine(repo, ".git"));
        Directory.CreateDirectory(Path.Combine(repo, "tests"));
        Assert.Equal("tests/a.cs", NoruSim.RepositoryRelative(Path.Combine(repo, "tests", "a.cs")));
        Assert.EndsWith("XunitTests.cs", NoruSim.RepositoryRelative(Path.Combine(root, "XunitTests.cs")));
    }
}
