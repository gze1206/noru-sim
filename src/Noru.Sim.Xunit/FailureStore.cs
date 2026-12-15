using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Noru.Sim.Xunit
{
    /// <summary>
    /// 실패 저장. 속성 신원 해시마다 <c>&lt;해시&gt;.tokens</c> 파일 하나에 토큰을 줄마다 하나씩, 최대 16줄 둔다.
    /// 갱신은 같은 디렉터리의 임시 파일에 다 쓴 뒤 대상 파일을 교체한다. 읽기·쓰기 실패는 경고로만 알리고 예외를 던지지 않는다.
    /// </summary>
    public sealed class FailureStore
    {
        /// <summary>파일당 토큰 수 상한.</summary>
        public const int MaxTokens = 16;

        private static readonly ConcurrentDictionary<string, object> Gates = new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private readonly Action<string> warn;

        /// <summary>디렉터리를 쓰는 저장소를 만든다. <c>null</c>이면 저장하지 않는다.</summary>
        public FailureStore(string? directory, Action<string> warn)
        {
            Directory = string.IsNullOrEmpty(directory) ? null : directory;
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
        }

        /// <summary>저장 디렉터리. 없으면 <c>null</c>.</summary>
        public string? Directory { get; }

        /// <summary>
        /// 저장 위치를 정한다: <c>NORU_SIM_FAILURES_DIR</c> 값 → 작업 디렉터리에서 위로 처음 만나는 <c>.git</c>이 있는 디렉터리의
        /// <c>.noru-sim/failures</c> → 없음(<c>null</c>).
        /// </summary>
        public static string? Locate(string? environmentValue, string workingDirectory)
        {
            if (!string.IsNullOrEmpty(environmentValue)) return environmentValue;
            var root = NoruSim.FindRepositoryRoot(workingDirectory);
            return root == null ? null : Path.Combine(root, ".noru-sim", "failures");
        }

        /// <summary>속성의 저장 파일 경로.</summary>
        public string? PathFor(PropertyIdentity identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            return Directory == null ? null : Path.Combine(Directory, identity.HashHex + ".tokens");
        }

        /// <summary>속성의 저장 토큰을 오래된 것부터 읽는다. 손상되었거나 신원이 다른 줄은 경고하고 건너뛴다.</summary>
        public IReadOnlyList<string> Load(PropertyIdentity identity)
        {
            var path = PathFor(identity);
            if (path == null) return Array.Empty<string>();
            lock (Gate(path))
            {
                return Read(path, identity, out _);
            }
        }

        /// <summary>토큰을 더한다. 이미 있으면 그대로 두고, 16줄을 넘으면 오래된 줄부터 지운다.</summary>
        public void Add(PropertyIdentity identity, string token)
        {
            if (token == null) throw new ArgumentNullException(nameof(token));
            var path = PathFor(identity);
            if (path == null) return;
            lock (Gate(path))
            {
                var tokens = Read(path, identity, out _);
                if (tokens.Contains(token)) return;
                tokens.Add(token);
                while (tokens.Count > MaxTokens) tokens.RemoveAt(0);
                Write(path, tokens);
            }
        }

        /// <summary>토큰을 지운다. 손상된 줄도 함께 지운다. 남은 토큰이 없으면 파일을 지운다.</summary>
        public void Remove(PropertyIdentity identity, string token)
        {
            if (token == null) throw new ArgumentNullException(nameof(token));
            var path = PathFor(identity);
            if (path == null) return;
            lock (Gate(path))
            {
                var tokens = Read(path, identity, out var dirty);
                if (!tokens.Remove(token) && !dirty) return;
                Write(path, tokens);
            }
        }

        private static object Gate(string path)
        {
            string key;
            try
            {
                key = Path.GetFullPath(path);
            }
            catch (Exception e) when (IsPathFailure(e))
            {
                key = path;
            }

            return Gates.GetOrAdd(key, _ => new object());
        }

        // 읽기·쓰기 실패와 잘못된 경로는 경고로만 알린다(시험을 실패시키지 않는다).
        private static bool IsPathFailure(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException;

        private List<string> Read(string path, PropertyIdentity identity, out bool dirty)
        {
            dirty = false;
            var tokens = new List<string>();
            string[] lines;
            try
            {
                if (!File.Exists(path)) return tokens;
                lines = File.ReadAllLines(path, Utf8);
            }
            catch (Exception e) when (IsPathFailure(e))
            {
                warn("noru-sim: 실패 저장 파일을 읽을 수 없다(" + path + "): " + e.Message);
                return tokens;
            }

            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (!ReplayToken.TryDecode(line, out var token, out var diagnostic))
                {
                    warn("noru-sim: 실패 저장 파일의 손상된 줄을 건너뛴다(" + path + ":" + (i + 1) + "): " + diagnostic);
                    dirty = true;
                    continue;
                }

                if (!token!.Identity.Equals(identity))
                {
                    warn("noru-sim: 실패 저장 파일에 다른 속성(" + token.Identity + ")의 토큰이 있어 건너뛴다(" + path + ":" + (i + 1) + ").");
                    dirty = true;
                    continue;
                }

                if (tokens.Contains(line))
                {
                    dirty = true;
                    continue;
                }

                tokens.Add(line);
            }

            return tokens;
        }

        private void Write(string path, List<string> tokens)
        {
            string? temp = null;
            try
            {
                if (tokens.Count == 0)
                {
                    if (File.Exists(path)) File.Delete(path);
                    return;
                }

                System.IO.Directory.CreateDirectory(Directory!);
                temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                var text = new StringBuilder();
                foreach (var token in tokens) text.Append(token).Append('\n');
                File.WriteAllText(temp, text.ToString(), Utf8);
                File.Move(temp, path, true);
                temp = null;
            }
            catch (Exception e) when (IsPathFailure(e))
            {
                warn("noru-sim: 실패 저장 파일을 쓸 수 없어 저장하지 않는다(" + path + "): " + e.Message);
            }
            finally
            {
                if (temp != null)
                {
                    try
                    {
                        File.Delete(temp);
                    }
                    catch (Exception e) when (IsPathFailure(e))
                    {
                    }
                }
            }
        }
    }
}
