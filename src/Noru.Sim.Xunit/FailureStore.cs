using System;
using System.Collections.Generic;

namespace Noru.Sim.Xunit
{
    /// <summary>
    /// 실패 저장. 속성 신원 해시마다 <c>&lt;해시&gt;.tokens</c> 파일 하나에 토큰을 줄마다 하나씩, 최대 16줄 둔다.
    /// 읽기·쓰기 실패는 경고로만 알리고 예외를 던지지 않는다.
    /// </summary>
    public sealed class FailureStore
    {
        /// <summary>파일당 토큰 수 상한.</summary>
        public const int MaxTokens = 16;

        /// <summary>디렉터리를 쓰는 저장소를 만든다. <c>null</c>이면 저장하지 않는다.</summary>
        public FailureStore(string? directory, Action<string> warn) => throw new NotImplementedException();

        /// <summary>
        /// 저장 위치를 정한다: <c>NORU_SIM_FAILURES_DIR</c> 값 → 작업 디렉터리에서 위로 처음 만나는 <c>.git</c>이 있는 디렉터리의
        /// <c>.noru-sim/failures</c> → 없음(<c>null</c>).
        /// </summary>
        public static string? Locate(string? environmentValue, string workingDirectory) => throw new NotImplementedException();

        /// <summary>저장 디렉터리. 없으면 <c>null</c>.</summary>
        public string? Directory => throw new NotImplementedException();

        /// <summary>속성의 저장 파일 경로.</summary>
        public string? PathFor(PropertyIdentity identity) => throw new NotImplementedException();

        /// <summary>속성의 저장 토큰을 오래된 것부터 읽는다. 손상되었거나 신원이 다른 줄은 경고하고 건너뛴다.</summary>
        public IReadOnlyList<string> Load(PropertyIdentity identity) => throw new NotImplementedException();

        /// <summary>토큰을 더한다. 이미 있으면 그대로 두고, 16줄을 넘으면 오래된 줄부터 지운다.</summary>
        public void Add(PropertyIdentity identity, string token) => throw new NotImplementedException();

        /// <summary>토큰을 지운다. 남은 토큰이 없으면 파일을 지운다.</summary>
        public void Remove(PropertyIdentity identity, string token) => throw new NotImplementedException();
    }
}
