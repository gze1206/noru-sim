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
    /// <summary>어셈블리 메타데이터의 형식 참조와 멤버 참조에서 금지 목록에 든 것을 찾는다.</summary>
    public static List<string> Find(string path, IReadOnlyCollection<string> types, IReadOnlyCollection<string> members)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var handle in reader.TypeReferences)
        {
            var name = TypeName(reader, handle);
            if (types.Contains(name)) found.Add(name);
        }

        foreach (var handle in reader.MemberReferences)
        {
            var member = reader.GetMemberReference(handle);
            string? parent = member.Parent.Kind switch
            {
                HandleKind.TypeReference => TypeName(reader, (TypeReferenceHandle)member.Parent),
                HandleKind.TypeSpecification => null,
                _ => null,
            };
            if (parent == null) continue;
            var key = parent + "::" + reader.GetString(member.Name);
            if (members.Contains(key)) found.Add(key);
        }

        return found.ToList();
    }

    private static string TypeName(MetadataReader reader, TypeReferenceHandle handle)
    {
        var type = reader.GetTypeReference(handle);
        var name = reader.GetString(type.Name);
        if (type.ResolutionScope.Kind == HandleKind.TypeReference)
        {
            return TypeName(reader, (TypeReferenceHandle)type.ResolutionScope) + "+" + name;
        }

        var ns = reader.GetString(type.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }
}

internal static class PublicApi
{
    /// <summary>공개 형식과 멤버를 정렬한 줄로 적는다. 두 대상 빌드를 같은 런타임에서 반사로 읽으므로 형식 이름이 같게 나온다.</summary>
    public static string Describe(Assembly assembly)
    {
        var text = new StringBuilder();
        foreach (var type in assembly.GetExportedTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            text.Append("type ").Append(Kind(type)).Append(' ').Append(type.FullName);
            var bases = new List<string>();
            if (type.BaseType != null && type.BaseType != typeof(object) && type.BaseType != typeof(ValueType) && type.BaseType != typeof(Enum))
            {
                bases.Add(type.BaseType.ToString());
            }

            bases.AddRange(type.GetInterfaces().Select(i => i.ToString()).OrderBy(n => n, StringComparer.Ordinal));
            if (bases.Count > 0) text.Append(" : ").Append(string.Join(", ", bases));
            text.Append('\n');
            var lines = new List<string>();
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (member is MethodInfo method && method.IsSpecialName && !method.Name.StartsWith("op_", StringComparison.Ordinal)) continue;
                if (member is Type) continue;
                lines.Add("  " + Member(member));
            }

            foreach (var line in lines.OrderBy(l => l, StringComparer.Ordinal)) text.Append(line).Append('\n');
        }

        return text.ToString();
    }

    private static string Kind(Type type)
    {
        if (type.IsEnum) return "enum";
        if (type.IsInterface) return "interface";
        if (type.IsValueType) return "struct";
        if (type.IsAbstract && type.IsSealed) return "static class";
        if (type.IsAbstract) return "abstract class";
        return type.IsSealed ? "sealed class" : "class";
    }

    private static string Member(MemberInfo member)
    {
        switch (member)
        {
            case FieldInfo field when field.IsLiteral:
                return "const " + field.FieldType + " " + field.Name + " = " + Convert.ToString(field.GetRawConstantValue(), System.Globalization.CultureInfo.InvariantCulture);
            case FieldInfo field:
                return (field.IsStatic ? "static " : string.Empty) + (field.IsInitOnly ? "readonly " : string.Empty) + field.FieldType + " " + field.Name;
            case PropertyInfo property:
                var accessors = (property.GetMethod?.IsPublic == true ? "get; " : string.Empty) + (property.SetMethod?.IsPublic == true ? "set; " : string.Empty);
                var isStatic = (property.GetMethod ?? property.SetMethod)!.IsStatic;
                return (isStatic ? "static " : string.Empty) + property + " { " + accessors + "}";
            case MethodBase method:
                return (method.IsStatic ? "static " : string.Empty) + method;
            default:
                return member.MemberType + " " + member;
        }
    }
}
