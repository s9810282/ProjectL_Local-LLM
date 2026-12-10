using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ProjectL.Research.Llm
{
    /// <summary>
    /// 요청과 답, 고르는 층의 결정을 파일에 남긴다(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU5).
    /// 게임이 실제로 LLM에 보낸 글자와 받은 글자를 시뮬레이터의 저장한 답과 맞대 보고(U5), 지연을 재는 데(U7) 쓴다.
    /// 폴더는 재생마다 새로 만들고(있는 폴더에 덮어쓰지 않는다), 첫 요청이 올 때 만든다(LLM 종류로 돌지 않은 재생은 폴더를 남기지 않는다).
    ///   meta.json        한 번: 실행기, 모델 파일, 요청 조건, 프레임 상한과 미리 올리기의 설정
    ///   load.json        한 번: 모델을 올린 시간, 올라온 네이티브 라이브러리, 올리는 동안의 프레임(2026-12-11)
    ///   requests.jsonl   요청마다 한 줄: 지시문의 SHA256, 화면, 답의 형식, 답 글자, 오류, 걸린 시간, 기다리는 동안의 프레임
    ///   decisions.jsonl  고르는 층을 지난 결정마다 한 줄(Core가 알려 준 글자 그대로)
    /// 줄 끝은 LF, UTF-8이다.
    /// </summary>
    public sealed class ResearchLlmLog : IDisposable
    {
        private readonly string _folder;
        private StreamWriter _requests;
        private StreamWriter _decisions;
        private bool _failed;
        private string _lastSystem;
        private string _lastDigest;

        /// <summary>기록 폴더. 기록하지 않으면 null.</summary>
        public string Folder => _failed ? null : _folder;
        /// <summary>기록하지 못한 까닭(폴더를 만들지 못함 등). 없으면 null.</summary>
        public string Failure { get; private set; }

        public ResearchLlmLog(string folder)
        {
            _folder = folder;
        }

        /// <summary>처음 쓸 때 폴더와 파일을 만든다. 만들지 못하면 그 재생에서는 기록하지 않는다(게임은 그대로 돈다).</summary>
        public void Open(ResearchLlmConfig config, IResearchLlmBackend backend)
        {
            if (_folder == null || _requests != null || _failed) return;
            try
            {
                if (Directory.Exists(_folder) && Directory.GetFileSystemEntries(_folder).Length > 0)
                    throw new IOException("기록 폴더가 비어 있지 않습니다: " + _folder);
                Directory.CreateDirectory(_folder);
                var meta = new StringBuilder(512);
                meta.Append("{\"started\":").Append(Quote(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
                meta.Append(",\"backend\":").Append(Quote(backend?.Name));
                meta.Append(",\"backendNote\":").Append(Quote(backend?.Describe()));
                meta.Append(",\"mode\":").Append(Quote(config.Mode)).Append(",\"modeSource\":").Append(Quote(config.ModeSource));
                meta.Append(",\"model\":").Append(Quote(config.ModelPath)).Append(",\"modelSource\":").Append(Quote(config.ModelSource));
                meta.Append(",\"gpuLayers\":").Append(Number(config.GpuLayers)).Append(",\"contextSize\":").Append(Number(config.ContextSize));
                meta.Append(",\"options\":{\"temperature\":").Append(config.Temperature.ToString("R", CultureInfo.InvariantCulture));
                meta.Append(",\"seed\":").Append(Number(config.Seed)).Append(",\"n_predict\":").Append(Number(config.NumPredict));
                meta.Append(",\"cache_prompt\":").Append(config.CachePrompt ? "true" : "false");
                meta.Append("},\"wantReason\":").Append(config.WantReason ? "true" : "false");
                meta.Append(",\"frameCap\":").Append(Number(config.FrameCap)).Append(",\"frameCapSource\":").Append(Quote(config.FrameCapSource));
                meta.Append(",\"waitFrameCap\":").Append(Number(config.WaitFrameCap));
                meta.Append(",\"waitFrameCapSource\":").Append(Quote(config.WaitFrameCapSource));
                meta.Append(",\"preload\":").Append(config.Preload ? "true" : "false");
                meta.Append(",\"preloadSource\":").Append(Quote(config.PreloadSource)).Append("}\n");
                File.WriteAllText(Path.Combine(_folder, "meta.json"), meta.ToString(), new UTF8Encoding(false));
                _requests = Writer("requests.jsonl");
                _decisions = Writer("decisions.jsonl");
            }
            catch (Exception exception)
            {
                _failed = true;
                Failure = exception.GetType().Name + ": " + exception.Message;
                Dispose();
            }
        }

        private StreamWriter Writer(string name) =>
            new StreamWriter(Path.Combine(_folder, name), false, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };

        /// <summary>
        /// 요청 하나. queuedMs = 줄에서 기다린 시간(앞 요청과 모델 올리기), totalMs = Core가 물은 때부터 표를 채운 때까지.
        /// 지시문은 글자 대신 SHA256을 적는다(지시문은 둘뿐이고 저장소의 파일과 같다).
        /// frames · maxFrameMs = 답을 기다리는 동안 게임이 그린 프레임 수와 가장 긴 프레임(화면이 끊겼는지 본다. 보내지 않은 요청은 0).
        /// </summary>
        public void Request(int number, string system, string user, string schema, ResearchLlmReply reply, long queuedMs, long totalMs,
            bool abandoned, int frames = 0, long maxFrameMs = 0)
        {
            if (_requests == null) return;
            var text = new StringBuilder(user.Length + 512);
            text.Append("{\"n\":").Append(Number(number));
            text.Append(",\"time\":").Append(Quote(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)));
            text.Append(",\"promptSha256\":").Append(Quote(Digest(system)));
            text.Append(",\"user\":").Append(Quote(user)).Append(",\"schema\":").Append(Quote(schema));
            text.Append(",\"ok\":").Append(reply.Ok ? "true" : "false");
            text.Append(",\"content\":").Append(Quote(reply.Ok ? reply.Content : null));
            text.Append(",\"error\":").Append(Quote(reply.ErrorKind)).Append(",\"detail\":").Append(Quote(reply.Ok ? null : reply.ErrorDetail));
            text.Append(",\"ms\":").Append(Number(reply.Milliseconds)).Append(",\"queuedMs\":").Append(Number(queuedMs));
            text.Append(",\"totalMs\":").Append(Number(totalMs)).Append(",\"abandoned\":").Append(abandoned ? "true" : "false");
            text.Append(",\"frames\":").Append(Number(frames)).Append(",\"maxFrameMs\":").Append(Number(maxFrameMs));
            text.Append(",\"raw\":").Append(Quote(reply.Raw)).Append('}');
            Write(_requests, text.ToString());
        }

        /// <summary>
        /// 모델을 올린 기록 하나(load.json): 걸린 시간, 올라온 실행기의 한 줄(네이티브 라이브러리의 이름이 들어 있다),
        /// 미리 올렸나, 올리는 동안의 프레임 수와 가장 긴 프레임, 건 프레임 상한(0 = 걸지 않음).
        /// 기록 폴더가 열려 있을 때만 쓴다. 쓰지 못해도 요청의 기록은 이어 간다.
        /// </summary>
        public void Load(long loadMs, string backendNote, bool preload, int frames, long maxFrameMs, int frameCap, long loadCallMs,
            long loadCallLongestMs)
        {
            if (_requests == null) return;
            try
            {
                var text = new StringBuilder(256);
                text.Append("{\"loadMs\":").Append(Number(loadMs)).Append(",\"backendNote\":").Append(Quote(backendNote));
                text.Append(",\"preload\":").Append(preload ? "true" : "false");
                text.Append(",\"frames\":").Append(Number(frames)).Append(",\"maxFrameMs\":").Append(Number(maxFrameMs));
                text.Append(",\"frameCap\":").Append(Number(frameCap));
                // loadCallMs = 올리는 동안 실행기를 부르는 데 메인 스레드가 쓴 시간의 합, loadCallLongestMs = 그 가운데 가장 긴 한 번
                // (가장 긴 프레임이 실행기 때문인지 본다. 12-11 05:22의 재생까지는 올리기를 시작하는 호출 하나의 시간이었다).
                text.Append(",\"loadCallMs\":").Append(Number(loadCallMs));
                text.Append(",\"loadCallLongestMs\":").Append(Number(loadCallLongestMs)).Append("}\n");
                File.WriteAllText(Path.Combine(_folder, "load.json"), text.ToString(), new UTF8Encoding(false));
            }
            catch (Exception)
            {
                // 이 파일 하나를 남기지 못한 것이다. 요청과 결정의 기록은 그대로 이어 간다.
            }
        }

        /// <summary>고르는 층을 지난 결정 하나(Core가 알려 준 JSON 글자 그대로 한 줄).</summary>
        public void Decision(string json)
        {
            if (_decisions != null && json != null) Write(_decisions, json.Replace("\r", "").Replace("\n", " "));
        }

        private void Write(StreamWriter writer, string line)
        {
            try
            {
                writer.WriteLine(line);
            }
            catch (Exception exception)
            {
                _failed = true;
                Failure = exception.GetType().Name + ": " + exception.Message;
                Dispose();
            }
        }

        public void Dispose()
        {
            try
            {
                _requests?.Dispose();
                _decisions?.Dispose();
            }
            catch (Exception)
            {
                // 닫다가 난 오류는 버린다. 이미 쓴 줄은 남아 있다.
            }
            _requests = null;
            _decisions = null;
        }

        /// <summary>글자의 UTF-8 바이트의 SHA256(소문자 16진수). 같은 지시문이 이어지면 다시 계산하지 않는다.</summary>
        private string Digest(string text)
        {
            if (ReferenceEquals(text, _lastSystem) || text == _lastSystem) return _lastDigest;
            using (var sha = SHA256.Create())
            {
                var hex = new StringBuilder(64);
                foreach (byte value in sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty)))
                    hex.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                _lastSystem = text;
                _lastDigest = hex.ToString();
            }
            return _lastDigest;
        }

        private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>JSON 글자 하나(따옴표 포함). null이면 null이라고 적는다. 따옴표 · 역슬래시 · 제어 문자만 바꾼다.</summary>
        internal static string Quote(string value)
        {
            if (value == null) return "null";
            var text = new StringBuilder(value.Length + 2);
            text.Append('"');
            foreach (char ch in value)
            {
                switch (ch)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\t': text.Append("\\t"); break;
                    default:
                        if (ch < ' ') text.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else text.Append(ch);
                        break;
                }
            }
            return text.Append('"').ToString();
        }
    }
}
