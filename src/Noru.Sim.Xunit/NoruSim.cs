using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using Xunit.v3;

namespace Noru.Sim.Xunit
{
    /// <summary>속성 실패를 알리는 예외. 메시지에 시드, 최소 입력, 실패 신원, 토큰, 재생 방법을 담는다.</summary>
    public sealed class NoruSimFailureException : Exception
    {
        internal NoruSimFailureException(string message, Exception? inner)
            : base(message, inner)
        {
        }
    }

    /// <summary>xUnit 시험에서 속성을 돌리는 진입점.</summary>
    public static class NoruSim
    {
        /// <summary>재생할 토큰을 담는 환경 변수.</summary>
        public const string ReplayVariable = "NORU_SIM_REPLAY";

        /// <summary>시드를 담는 환경 변수.</summary>
        public const string SeedVariable = "NORU_SIM_SEED";

        /// <summary>실패 저장 디렉터리를 담는 환경 변수.</summary>
        public const string FailuresDirectoryVariable = "NORU_SIM_FAILURES_DIR";

        /// <summary>
        /// 속성을 돌린다. 속성 신원은 호출한 시험 메서드 이름과 저장소 상대 파일 경로다.
        /// 실패하면 <see cref="NoruSimFailureException"/>을 던진다.
        /// </summary>
        public static void Check<T>(
            Gen<T> gen,
            Action<T> body,
            PropertyOptions? options = null,
            [CallerMemberName] string name = "",
            [CallerFilePath] string file = "")
        {
            var identity = new PropertyIdentity(name, RepositoryRelative(file));
            CreateDefaultHost().Check(identity, CurrentAttributeSeed(), gen, body, options);
        }

        /// <summary>술어 형태의 <see cref="Check{T}(Gen{T}, Action{T}, PropertyOptions, string, string)"/>.</summary>
        public static void Check<T>(
            Gen<T> gen,
            Func<T, bool> predicate,
            PropertyOptions? options = null,
            [CallerMemberName] string name = "",
            [CallerFilePath] string file = "")
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            Check(gen, value => Property.Assert(predicate(value), "property"), options, name, file);
        }

        /// <summary>지금 실행 중인 시험 메서드의 <see cref="NoruSimSeedAttribute"/> 시드.</summary>
        internal static ulong? CurrentAttributeSeed()
        {
            var method = (TestContext.Current.TestMethod as IXunitTestMethod)?.Method;
            return method?.GetCustomAttribute<NoruSimSeedAttribute>()?.Seed;
        }

        /// <summary>호출 파일의 절대 경로를 가장 가까운 <c>.git</c> 디렉터리 기준의 상대 경로(<c>/</c> 구분)로 바꾼다.</summary>
        internal static string RepositoryRelative(string file)
        {
            if (string.IsNullOrEmpty(file)) return string.Empty;
            var full = Path.GetFullPath(file);
            var root = FindRepositoryRoot(Path.GetDirectoryName(full) ?? full);
            var relative = root == null ? Path.GetFileName(full) : Path.GetRelativePath(root, full);
            return relative.Replace('\\', '/');
        }

        internal static string? FindRepositoryRoot(string start)
        {
            var directory = new DirectoryInfo(start);
            while (directory != null)
            {
                var git = Path.Combine(directory.FullName, ".git");
                if (System.IO.Directory.Exists(git) || File.Exists(git)) return directory.FullName;
                directory = directory.Parent;
            }

            return null;
        }

        private static NoruSimHost CreateDefaultHost()
        {
            void Output(string line) => TestContext.Current.TestOutputHelper?.WriteLine(line);
            return new NoruSimHost(
                Environment.GetEnvironmentVariable,
                () =>
                {
                    var bytes = new byte[8];
                    RandomNumberGenerator.Fill(bytes);
                    return BitConverter.ToUInt64(bytes, 0);
                },
                System.IO.Directory.GetCurrentDirectory(),
                Output,
                line =>
                {
                    Output(line);
                    TestContext.Current.AddWarning(line);
                });
        }
    }

    /// <summary>환경과 출력을 주입받아 속성을 돌린다. 시험에서 환경 변수와 엔트로피를 바꿔 끼운다.</summary>
    internal sealed class NoruSimHost
    {
        private readonly Func<string, string?> environment;
        private readonly Func<ulong> entropy;
        private readonly string workingDirectory;
        private readonly Action<string> output;
        private readonly Action<string> warn;

        public NoruSimHost(Func<string, string?> environment, Func<ulong> entropy, string workingDirectory, Action<string> output, Action<string> warn)
        {
            this.environment = environment;
            this.entropy = entropy;
            this.workingDirectory = workingDirectory;
            this.output = output;
            this.warn = warn;
        }

        public void Check<T>(PropertyIdentity identity, ulong? attributeSeed, Gen<T> gen, Action<T> body, PropertyOptions? options)
        {
            var replay = environment(NoruSim.ReplayVariable)?.Trim();
            if (!string.IsNullOrEmpty(replay))
            {
                output("noru-sim: " + NoruSim.ReplayVariable + " 토큰을 엄격 읽기로 재생한다.");
                var replayed = Property.Replay(identity, replay!, gen, body, ReplayMode.Strict, options);
                if (replayed.Outcome == PropertyOutcome.Passed)
                {
                    output("noru-sim: 재생한 토큰이 통과했다.");
                    return;
                }

                throw Report(identity, "토큰 재생", "토큰의 시드 " + Seed(replayed.Seed), replayed, null);
            }

            var directory = FailureStore.Locate(environment(NoruSim.FailuresDirectoryVariable), workingDirectory);
            if (directory == null)
            {
                warn("noru-sim: " + NoruSim.FailuresDirectoryVariable + "가 없고 .git 디렉터리도 찾지 못해 실패를 저장하지 않는다.");
            }

            var store = new FailureStore(directory, warn);
            foreach (var stored in store.Load(identity))
            {
                var result = Property.Replay(identity, stored, gen, body, ReplayMode.Lenient, options);
                if (result.Outcome == PropertyOutcome.Passed)
                {
                    output("noru-sim: 저장한 실패가 이제 통과해 지운다: " + stored);
                    store.Remove(identity, stored);
                    continue;
                }

                if (result.Outcome != PropertyOutcome.Failed)
                {
                    warn("noru-sim: 저장한 토큰을 재생할 수 없어 지운다(" + result.Diagnostic + "): " + stored);
                    store.Remove(identity, stored);
                    continue;
                }

                throw Report(identity, "저장한 실패 재생(" + store.PathFor(identity) + ")", "저장한 토큰의 시드 " + Seed(result.Seed), result, stored);
            }

            var seed = SeedResolver.Resolve(environment(NoruSim.SeedVariable), attributeSeed, entropy);
            output("noru-sim: 시드 " + seed);
            var run = Property.Check(identity, seed.Seed, gen, body, options);
            if (run.Outcome == PropertyOutcome.Passed) return;
            if (run.Failure?.Token != null) store.Add(identity, run.Failure.Token);
            throw Report(identity, "속성 실행", seed.ToString(), run, null);
        }

        private static string Seed(ulong seed) => seed.ToString(CultureInfo.InvariantCulture);

        private static NoruSimFailureException Report<T>(PropertyIdentity identity, string mode, string seedText, PropertyResult<T> result, string? storedToken)
        {
            var text = new StringBuilder();
            text.Append("noru-sim 속성 실패: ").Append(identity.Name).Append(" (").Append(identity.File).Append(")\n");
            text.Append("방식: ").Append(mode).Append('\n');
            text.Append("실행 시드: ").Append(seedText).Append('\n');
            if (storedToken != null) text.Append("저장한 토큰: ").Append(storedToken).Append('\n');
            var failure = result.Failure;
            if (failure == null)
            {
                text.Append("결말: ").Append(result.Outcome).Append('\n');
                text.Append("진단: ").Append(result.Diagnostic).Append('\n');
                return new NoruSimFailureException(text.ToString(), null);
            }

            text.Append("실패 신원: ").Append(failure.Identity).Append('\n');
            text.Append("최소 입력: ").Append(failure.InputText).Append('\n');
            text.Append("축소: 후보 ").Append(result.ShrinkRuns).Append("회 실행");
            text.Append(result.ShrinkBudgetExhausted ? ", 예산을 다 써서 멈췄다(국소 최소를 보장하지 않는다)\n" : ", 예산 안에서 끝났다\n");
            if (failure.Token != null)
            {
                text.Append("토큰: ").Append(failure.Token).Append('\n');
                text.Append("재생: 환경 변수 ").Append(NoruSim.ReplayVariable).Append('=').Append(failure.Token).Append("를 두고 이 시험만 실행한다.\n");
            }
            else
            {
                text.Append("토큰: 없음(테이프가 토큰 길이 상한을 넘는다). 시드로 다시 돌린다.\n");
            }

            if (result.OtherFailures.Count > 0)
            {
                text.Append("다른 신원의 실패 ").Append(result.OtherFailures.Count).Append("건:\n");
                foreach (var other in result.OtherFailures)
                {
                    text.Append("- ").Append(other.Identity).Append(": ").Append(other.InputText);
                    if (other.Token != null) text.Append(" (토큰 ").Append(other.Token).Append(')');
                    text.Append('\n');
                }
            }

            text.Append("예외: ").Append(failure.Exception.GetType().FullName).Append(": ").Append(failure.Exception.Message);
            return new NoruSimFailureException(text.ToString(), failure.Exception);
        }
    }
}
