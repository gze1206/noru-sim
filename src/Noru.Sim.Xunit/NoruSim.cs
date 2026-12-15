using System;
using System.Runtime.CompilerServices;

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
            [CallerFilePath] string file = "") => throw new NotImplementedException();

        /// <summary>술어 형태의 <see cref="Check{T}(Gen{T}, Action{T}, PropertyOptions, string, string)"/>.</summary>
        public static void Check<T>(
            Gen<T> gen,
            Func<T, bool> predicate,
            PropertyOptions? options = null,
            [CallerMemberName] string name = "",
            [CallerFilePath] string file = "") => throw new NotImplementedException();

        /// <summary>지금 실행 중인 시험 메서드의 <see cref="NoruSimSeedAttribute"/> 시드.</summary>
        internal static ulong? CurrentAttributeSeed() => throw new NotImplementedException();

        /// <summary>호출 파일의 절대 경로를 가장 가까운 <c>.git</c> 디렉터리 기준의 상대 경로(<c>/</c> 구분)로 바꾼다.</summary>
        internal static string RepositoryRelative(string file) => throw new NotImplementedException();
    }

    /// <summary>환경과 출력을 주입받아 속성을 돌린다. 시험에서 환경 변수와 엔트로피를 바꿔 끼운다.</summary>
    internal sealed class NoruSimHost
    {
        public NoruSimHost(Func<string, string?> environment, Func<ulong> entropy, string workingDirectory, Action<string> output, Action<string> warn) =>
            throw new NotImplementedException();

        public void Check<T>(PropertyIdentity identity, ulong? attributeSeed, Gen<T> gen, Action<T> body, PropertyOptions? options) =>
            throw new NotImplementedException();
    }
}
