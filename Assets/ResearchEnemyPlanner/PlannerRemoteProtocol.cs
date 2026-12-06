using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Artifact;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>게임과 계획 프로그램이 주고받는 틀의 종류(LLMTest/docs/2026-12-03-planner-out-of-process-design.md OP3).</summary>
    internal enum PlannerRemoteKind : byte
    {
        /// <summary>프로그램 → 게임: 떴다. 본문은 소스 지문, 일꾼 수, 실행기 이름.</summary>
        Hello = 1,
        /// <summary>게임 → 프로그램: 이 판으로 계획을 세워 달라. 본문은 판·규칙·성향 바이트(<see cref="PlannerBoardCodec"/>).</summary>
        Plan = 2,
        /// <summary>프로그램 → 게임: 계획. 본문은 프로그램이 잰 시간 셋(되살리기·계획·바꾸기)과 계획 바이트.</summary>
        PlanReply = 3,
        /// <summary>프로그램 → 게임: 이 요청은 못 했다. 본문은 문구.</summary>
        Error = 4,
        /// <summary>게임 → 프로그램: 이 번호의 계획은 버려라. 본문 없음.</summary>
        Cancel = 5,
        /// <summary>
        /// 프로그램 → 게임: 데우기가 끝났다(또는 그만뒀다). 본문은 계획한 판 수, 받은 판 수, 도중에 그만뒀는지, 걸린 시간, 문제 문구.
        /// 요청의 답이 아니므로 번호는 <see cref="PlannerRemoteProtocol.WarmedId"/>다(설계 §14 PW4).
        /// </summary>
        Warmed = 6
    }

    /// <summary>
    /// 연구용(설계 C-1a): 게임과 계획 프로그램 사이의 틀 읽기·쓰기와 소스 지문. 두 쪽이 같은 소스를 쓴다.
    /// 틀 하나 = 길이 4바이트(종류 + 번호 + 본문의 바이트 수) + 종류 1바이트 + 요청 번호 4바이트 + 본문. 수는 작은 쪽 바이트부터 적는다.
    /// 통로가 무엇인지는 모른다. 바이트가 오가는 줄(<see cref="Stream"/>)만 받는다.
    /// </summary>
    internal static class PlannerRemoteProtocol
    {
        /// <summary>본문 크기의 위쪽 끝. 판은 약 40KB라 이보다 한참 작다. 넘으면 틀이 깨진 것으로 본다.</summary>
        internal const int MaxBody = 64 * 1024 * 1024;

        /// <summary>"데움" 틀의 번호. 요청 번호(1부터)나 인사의 번호(0)와 겹치지 않는다.</summary>
        internal const int WarmedId = -1;

        private static readonly Lazy<string> FingerprintValue = new Lazy<string>(ComputeFingerprint);

        /// <summary>틀 하나를 쓰고 밀어낸다. 한 줄에 쓰는 쪽은 한 번에 하나여야 한다(부르는 쪽이 잠근다).</summary>
        internal static void Write(Stream stream, PlannerRemoteKind kind, int id, byte[] body)
        {
            int count = body?.Length ?? 0;
            var frame = new byte[9 + count];
            PutInt(frame, 0, 5 + count);
            frame[4] = (byte)kind;
            PutInt(frame, 5, id);
            if (count > 0) Buffer.BlockCopy(body, 0, frame, 9, count);
            stream.Write(frame, 0, frame.Length);
            stream.Flush();
        }

        /// <summary>틀 하나를 읽는다. 줄이 닫혔으면 false다. 길이가 말이 안 되면 예외를 던진다.</summary>
        internal static bool Read(Stream stream, out PlannerRemoteKind kind, out int id, out byte[] body)
        {
            kind = 0;
            id = 0;
            body = null;
            var head = new byte[9];
            if (!Fill(stream, head)) return false;
            int length = GetInt(head, 0);
            if (length < 5 || length - 5 > MaxBody) throw new InvalidDataException("틀 길이가 이상합니다: " + length.ToString(CultureInfo.InvariantCulture));
            kind = (PlannerRemoteKind)head[4];
            id = GetInt(head, 5);
            body = new byte[length - 5];
            return body.Length == 0 || Fill(stream, body);
        }

        internal static byte[] HelloBody(string fingerprint, int workers, string runtime)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(fingerprint);
                writer.Write(workers);
                writer.Write(runtime ?? "");
            }
            return stream.ToArray();
        }

        internal static void ParseHello(byte[] body, out string fingerprint, out int workers, out string runtime)
        {
            using var reader = new BinaryReader(new MemoryStream(body, false), Encoding.UTF8);
            fingerprint = reader.ReadString();
            workers = reader.ReadInt32();
            runtime = reader.ReadString();
        }

        internal static byte[] ReplyBody(double readMs, double planMs, double writeMs, byte[] plan)
        {
            var body = new byte[24 + plan.Length];
            Buffer.BlockCopy(BitConverter.GetBytes(BitConverter.DoubleToInt64Bits(readMs)), 0, body, 0, 8);
            Buffer.BlockCopy(BitConverter.GetBytes(BitConverter.DoubleToInt64Bits(planMs)), 0, body, 8, 8);
            Buffer.BlockCopy(BitConverter.GetBytes(BitConverter.DoubleToInt64Bits(writeMs)), 0, body, 16, 8);
            Buffer.BlockCopy(plan, 0, body, 24, plan.Length);
            return body;
        }

        internal static void ParseReply(byte[] body, out double readMs, out double planMs, out double writeMs, out byte[] plan)
        {
            if (body.Length < 24) throw new InvalidDataException("계획 답이 너무 짧습니다.");
            readMs = BitConverter.Int64BitsToDouble(BitConverter.ToInt64(body, 0));
            planMs = BitConverter.Int64BitsToDouble(BitConverter.ToInt64(body, 8));
            writeMs = BitConverter.Int64BitsToDouble(BitConverter.ToInt64(body, 16));
            plan = new byte[body.Length - 24];
            Buffer.BlockCopy(body, 24, plan, 0, plan.Length);
        }

        internal static byte[] WarmedBody(int planned, int total, bool interrupted, double milliseconds, string problem)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(planned);
                writer.Write(total);
                writer.Write(interrupted);
                writer.Write(milliseconds);
                writer.Write(problem ?? "");
            }
            return stream.ToArray();
        }

        internal static void ParseWarmed(byte[] body, out int planned, out int total, out bool interrupted, out double milliseconds,
            out string problem)
        {
            using var reader = new BinaryReader(new MemoryStream(body, false), Encoding.UTF8);
            planned = reader.ReadInt32();
            total = reader.ReadInt32();
            interrupted = reader.ReadBoolean();
            milliseconds = reader.ReadDouble();
            problem = reader.ReadString();
        }

        internal static byte[] ErrorBody(string text) => Encoding.UTF8.GetBytes(text ?? "");

        internal static string ParseError(byte[] body) => Encoding.UTF8.GetString(body ?? Array.Empty<byte>());

        /// <summary>
        /// 소스 지문(설계 OP7): Core 어셈블리 셋(이 어셈블리와 그것이 기대는 ProjectL 어셈블리 둘, Contracts와 Domain)의 형식 이름과 인스턴스 필드 이름을
        /// 이름순으로 모아 해시한 값. "형식 수:해시" 꼴이다. 게임과 계획 프로그램의 값이 다르면 두 쪽의 소스가 어긋난 것이다.
        /// 컴파일러가 만든 형식은 뺀다(이름이 컴파일러마다 다르다). 필드는 같고 계산 코드만 다른 경우는 잡지 못한다.
        /// </summary>
        internal static string Fingerprint() => FingerprintValue.Value;

        private static string ComputeFingerprint()
        {
            // 이 어셈블리(Application)가 기대는 ProjectL 어셈블리는 Contracts와 Domain 둘이다(어셈블리 정의). 형식 하나씩으로 가리킨다.
            // "기대는 어셈블리 목록"을 실행 중에 묻는 길(GetReferencedAssemblies)은 NativeAOT가 지원하지 않아, 그렇게 빌드한 쪽이 뜨자마자 죽는다
            // (LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §11). 세는 대상은 전과 같아서 지문 값도 같다.
            Assembly home = typeof(PlannerRemoteProtocol).Assembly;
            var assemblies = new List<Assembly> { home };
            foreach (Assembly other in new[] { typeof(CombatCommandInput).Assembly, typeof(ArtifactPlacementRules).Assembly })
                if (!assemblies.Contains(other)) assemblies.Add(other);
            ulong hash = 14695981039346656037UL;
            int count = 0;
            foreach (Assembly assembly in assemblies.OrderBy(a => a.GetName().Name, StringComparer.Ordinal))
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = exception.Types.Where(t => t != null).ToArray();
                }
                foreach (Type type in types
                             .Where(t => t.FullName != null && t.FullName.StartsWith("ProjectL.", StringComparison.Ordinal) && t.FullName.IndexOf('<') < 0)
                             .OrderBy(t => t.FullName, StringComparer.Ordinal))
                {
                    count++;
                    Mix(ref hash, type.FullName);
                    foreach (FieldInfo field in type
                                 .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                                 .OrderBy(f => f.Name, StringComparer.Ordinal))
                        Mix(ref hash, field.Name);
                    Mix(ref hash, "|");
                }
            }
            return count.ToString(CultureInfo.InvariantCulture) + ":" + hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static void Mix(ref ulong hash, string text)
        {
            foreach (char letter in text)
            {
                hash ^= letter;
                hash *= 1099511628211UL;
            }
            hash ^= 0xFF;
            hash *= 1099511628211UL;
        }

        private static bool Fill(Stream stream, byte[] buffer)
        {
            int done = 0;
            while (done < buffer.Length)
            {
                int read = stream.Read(buffer, done, buffer.Length - done);
                if (read <= 0) return false;
                done += read;
            }
            return true;
        }

        private static void PutInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        private static int GetInt(byte[] buffer, int offset) =>
            buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);
    }
}
