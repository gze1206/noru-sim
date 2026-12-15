using System.Collections.Generic;
using System.Linq;
using Noru.Sim;
using Xunit;

public class RunnerTests
{
    // GH-2 AC-5
    [Fact]
    public void SameSeedGivesSameTrialsAndFailure()
    {
        var gen = Gen.List(Gen.Int(0, 1000), 20);
        var seen1 = new List<string>();
        var seen2 = new List<string>();
        var r1 = Property.Check(TestIds.Id, 42, gen, xs => { seen1.Add(string.Join(",", xs)); return xs.Sum() < 3000; });
        var r2 = Property.Check(TestIds.Id, 42, gen, xs => { seen2.Add(string.Join(",", xs)); return xs.Sum() < 3000; });
        Assert.Equal(PropertyOutcome.Failed, r1.Outcome);
        Assert.Equal(seen1, seen2);
        Assert.Equal(r1.TrialsRun, r2.TrialsRun);
        Assert.Equal(r1.Failure!.InputText, r2.Failure!.InputText);
        Assert.Equal(r1.Failure.Tape, r2.Failure.Tape);
        Assert.Equal("assert:property", r1.Failure.Identity);
        Assert.NotNull(r1.Failure.Token);
        Assert.Equal(r1.Failure.Token, r2.Failure.Token);
    }

    // GH-2 AC-5
    [Fact]
    public void PassingPropertyRunsConfiguredTrials()
    {
        var r = Property.Check(TestIds.Id, 7, Gen.Int(0, 10), x => x <= 10, new PropertyOptions { Trials = 37 });
        Assert.Equal(PropertyOutcome.Passed, r.Outcome);
        Assert.Equal(37, r.TrialsRun);
        Assert.Null(r.Failure);
    }

    // GH-2 AC-5
    [Fact]
    public void ExceptionIdentityUsesTypeName()
    {
        var r = Property.Check(TestIds.Id, 1, Gen.Int(0, 10), x => { if (x > 3) throw new System.InvalidOperationException(); });
        Assert.Equal("error:System.InvalidOperationException", r.Failure!.Identity);
        var named = Property.Check(TestIds.Id, 1, Gen.Int(0, 10), x => Property.Assert(x < 3, "small"));
        Assert.Equal("assert:small", named.Failure!.Identity);
    }

    // GH-2 AC-5
    [Fact]
    public void FilterThatRejectsEverythingIsGenerationFailure()
    {
        var r = Property.Check(TestIds.Id, 1, Gen.Int(0, 10).Where(_ => false), _ => true, new PropertyOptions { Trials = 10 });
        Assert.Equal(PropertyOutcome.GenerationFailed, r.Outcome);
        Assert.NotNull(r.Diagnostic);
    }
}
