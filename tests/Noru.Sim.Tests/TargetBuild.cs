using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;

/// <summary>
/// 고정 속성 묶음(Noru.Sim.Fixture)을 대상별로 따로 빌드하고, 빌드마다 다른 AssemblyLoadContext에 로드한다.
/// 빌드는 한 번에 하나씩, 임시 artifacts 경로에서 한다.
/// </summary>
internal static class TargetBuild
{
    public const string Modern = "net11.0";
    public const string Standard = "netstandard2.1";

    private static readonly object Gate = new object();
    private static readonly ConcurrentDictionary<string, Lazy<Loaded>> Builds = new ConcurrentDictionary<string, Lazy<Loaded>>();

    public static string RepositoryRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Noru.Sim.slnx"))) directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("Noru.Sim.slnx를 찾지 못했다.");
        }
    }

    public static Loaded Load(string tfm) => Builds.GetOrAdd(tfm, t => new Lazy<Loaded>(() => BuildAndLoad(t))).Value;

    private static Loaded BuildAndLoad(string tfm)
    {
        lock (Gate)
        {
            var root = Path.Combine(Path.GetTempPath(), "noru-sim-target-build", Guid.NewGuid().ToString("N"));
            var output = Path.Combine(root, "out");
            var project = Path.Combine(RepositoryRoot, "tests", "Noru.Sim.Fixture", "Noru.Sim.Fixture.csproj");
            var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = RepositoryRoot,
            };
            foreach (var arg in new[]
            {
                "build", project, "-c", "Release", "-f", tfm, "-o", output, "--artifacts-path", Path.Combine(root, "artifacts"),
                "-nodeReuse:false", "-p:UseSharedCompilation=false",
            })
            {
                start.ArgumentList.Add(arg);
            }

            foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                start.Environment.Remove(key);
            }

            using var process = Process.Start(start)!;
            var log = new StringBuilder();
            process.OutputDataReceived += (_, e) => { lock (log) log.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { lock (log) log.AppendLine(e.Data); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (!process.WaitForExit(600_000))
            {
                process.Kill(true);
                throw new TimeoutException(tfm + " 대상 빌드가 10분 안에 끝나지 않았다.");
            }

            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException(tfm + " 대상 빌드 실패:\n" + log);

            var context = new TargetContext(output, "noru-sim-" + tfm);
            var fixture = context.LoadFromAssemblyPath(Path.Combine(output, "Noru.Sim.Fixture.dll"));
            var engine = context.LoadFromAssemblyName(new AssemblyName("Noru.Sim"));
            return new Loaded(tfm, output, context, fixture, engine);
        }
    }

    internal sealed class Loaded
    {
        public Loaded(string tfm, string directory, AssemblyLoadContext context, Assembly fixture, Assembly engine)
        {
            Tfm = tfm;
            Directory = directory;
            Context = context;
            Fixture = fixture;
            Engine = engine;
        }

        public string Tfm { get; }

        public string Directory { get; }

        public AssemblyLoadContext Context { get; }

        public Assembly Fixture { get; }

        public Assembly Engine { get; }

        public string EnginePath => Path.Combine(Directory, "Noru.Sim.dll");
    }

    private sealed class TargetContext : AssemblyLoadContext
    {
        private readonly string directory;

        public TargetContext(string directory, string name)
            : base(name)
        {
            this.directory = directory;
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var path = Path.Combine(directory, assemblyName.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}
