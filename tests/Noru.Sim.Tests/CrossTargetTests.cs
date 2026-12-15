using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Versioning;
using System.Text;
using Xunit;

public class CrossTargetTests
{
    private static string[] RunSuite(TargetBuild.Loaded loaded)
    {
        var suite = loaded.Fixture.GetType("Noru.Sim.Fixture.FixtureSuite", true)!;
        try
        {
            return (string[])suite.GetMethod("Run")!.Invoke(null, null)!;
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            throw e.InnerException;
        }
    }

    // GH-2 AC-11
    [Fact]
    public void BothTargetBuildsGiveByteIdenticalResults()
    {
        var modern = TargetBuild.Load(TargetBuild.Modern);
        var standard = TargetBuild.Load(TargetBuild.Standard);
        Assert.NotSame(modern.Context, standard.Context);
        Assert.NotSame(typeof(Noru.Sim.Atom).Assembly, modern.Engine);
        Assert.NotSame(typeof(Noru.Sim.Atom).Assembly, standard.Engine);
        Assert.Equal(".NETCoreApp,Version=v11.0", modern.Engine.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName);
        Assert.Equal(".NETStandard,Version=v2.1", standard.Engine.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName);

        var a = RunSuite(modern);
        var b = RunSuite(standard);
        Assert.NotEmpty(a);
        Assert.Contains(a, line => line.Contains("nsim1_"));
        Assert.Equal(Encoding.UTF8.GetBytes(string.Join("\n", a)), Encoding.UTF8.GetBytes(string.Join("\n", b)));
    }

    private static readonly string[] ForbiddenTypes =
    {
        "System.Random",
        "System.Security.Cryptography.RandomNumberGenerator",
        "System.Diagnostics.Stopwatch",
        "System.IO.File",
        "System.IO.Directory",
        "System.Threading.ThreadPool",
    };

    private static readonly string[] ForbiddenMembers =
    {
        "System.DateTime::get_Now",
        "System.DateTime::get_UtcNow",
        "System.DateTimeOffset::get_Now",
        "System.DateTimeOffset::get_UtcNow",
        "System.Environment::get_TickCount",
        "System.Environment::get_TickCount64",
        "System.Environment::GetEnvironmentVariable",
        "System.Guid::NewGuid",
        "System.Threading.Tasks.Task::Run",
    };

    // GH-2 AC-16
    [Theory]
    [InlineData(TargetBuild.Modern)]
    [InlineData(TargetBuild.Standard)]
    public void EngineDoesNotReferenceNondeterministicApis(string tfm)
    {
        var found = ReferenceScan.Find(TargetBuild.Load(tfm).EnginePath, ForbiddenTypes, ForbiddenMembers);
        Assert.Empty(found);
    }

    // GH-2 AC-16
    [Fact]
    public void ScannerFindsReferencesInAdapter()
    {
        var adapter = typeof(Noru.Sim.Xunit.NoruSim).Assembly.Location;
        var found = ReferenceScan.Find(adapter, ForbiddenTypes, ForbiddenMembers);
        Assert.Contains("System.Security.Cryptography.RandomNumberGenerator", found);
        Assert.Contains("System.Environment::GetEnvironmentVariable", found);
        Assert.Contains("System.IO.File", found);
    }

    private static string BaselinePath => Path.Combine(TargetBuild.RepositoryRoot, "src", "Noru.Sim", "PublicAPI.txt");

    // GH-2 AC-17
    [Fact]
    public void PublicApiMatchesSingleBaselineForBothTargets()
    {
        var modern = PublicApi.Describe(TargetBuild.Load(TargetBuild.Modern).Engine);
        var standard = PublicApi.Describe(TargetBuild.Load(TargetBuild.Standard).Engine);
        if (Environment.GetEnvironmentVariable("NORU_SIM_UPDATE_API") == "1") File.WriteAllText(BaselinePath, modern);
        Assert.True(File.Exists(BaselinePath), "공개 API 기준선이 없다: " + BaselinePath);
        var baseline = File.ReadAllText(BaselinePath).Replace("\r\n", "\n");
        Assert.Equal(baseline, modern);
        Assert.Equal(baseline, standard);
    }
}

internal static class ReferenceScan
{
    public static List<string> Find(string path, IReadOnlyCollection<string> types, IReadOnlyCollection<string> members) =>
        throw new NotImplementedException();
}

internal static class PublicApi
{
    public static string Describe(Assembly assembly) => throw new NotImplementedException();
}
