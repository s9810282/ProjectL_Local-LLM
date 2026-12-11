using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using LLMUnity;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ProjectL.Research.Llm
{
    /// <summary>
    /// LLM for Unity 패키지로 LLM을 부르는 실행기(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU6의 가 · FU7).
    /// **이 파일의 어셈블리는 패키지(ai.undream.llm)가 설치돼 있을 때만 컴파일된다.** 패키지가 없으면 통째로 빠지고 본체는 묻는 길을 비워 둔다.
    /// 부르는 길은 측정에 쓴 확인 프로그램(<c>LLMTest/core_port/llm_probe</c>의 물음 받기 모드)과 같다:
    ///   모델은 패키지의 <c>LLM</c> 컴포넌트가 올리고(네이티브 라이브러리와 GPU 방식을 그쪽이 고른다),
    ///   그 컴포넌트가 내주는 LlamaLib의 서비스(<c>llmService</c>)에 LlamaLib의 에이전트를 하나 만들어,
    ///   요청마다 지시문 · 요청 조건(온도 0 · 씨앗 42 · 200 토큰 · 프롬프트 캐시 끔) · 답의 형식을 에이전트에 걸고
    ///   <c>Chat(화면, 기록에 남기지 않음, 답 전체를 JSON으로)</c>를 부른다. 설정과 형식은 서비스가 아니라 에이전트에 걸어야 적용된다(12-04 확인).
    /// 패키지의 컴포넌트 <c>LLMAgent.Chat</c>(설계의 나)은 쓰지 않는다: 그쪽 기본값(repeatPenalty 1.1 · topK 40 · topP 0.9)이 측정과 다르다.
    /// 2026-12-09 현재 패키지를 설치하지 않은 채 썼다. 형의 이름과 시그니처는 패키지 v3.0.3과 LlamaLib v2.0.5의 소스에서 읽은 것이고,
    /// 이 PC에서 컴파일한 적이 없다(RB-f2.3에서 설치 뒤에 확인하고 고친다).
    /// 2026-12-11 RB-f2.3: 패키지 v3.0.3을 설치한 뒤 설치된 소스와 맞대 봤다. 형과 시그니처는 그대로 맞았고,
    /// 모델을 올리는 조건 둘이 측정과 달라 맞췄다(설계 문서 §9.7): GPU 방식(패키지 기본 tinyBLAS → 측정의 cuBLAS),
    /// 배치 크기(컴포넌트 기본 512 → 확인 프로그램이 쓴 LlamaLib 기본 2048).
    /// 생각 모드는 컴포넌트가 켜질 때 끄는데, LlamaLib의 기본도 꺼짐이라 측정과 같다.
    /// </summary>
    public sealed class ResearchLlmUnityBackend : IResearchLlmBackend
    {
        /// <summary>측정에 쓴 확인 프로그램이 모델을 올린 배치 크기(LlamaLib <c>LLMService</c> 생성자의 기본값). 패키지 컴포넌트의 기본값은 512다.</summary>
        private const int MeasuredBatchSize = 2048;

        private GameObject _holder;
        private LLM _llm;
        private UndreamAI.LlamaLib.LLMAgent _agent;
        private string _failure;
        private string _model;
        private bool _wantsGpu;
        private bool _libraryChecked;
        private ResearchLlmConfig _config;
        private bool _activated;
        // 네이티브 라이브러리를 다른 스레드에서 미리 올리는 일(2026-12-11, 설계 §9.11). 컴포넌트가 제 것을 만든 뒤에 닫는다.
        private Task<UndreamAI.LlamaLib.LlamaLib> _warm;

        /// <summary>게임이 시작할 때 이 실행기를 본체의 목록에 올린다(본체가 묻는 길을 채우기 전).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => ResearchLlmBackends.Register(ResearchLlmBackends.Package, () => new ResearchLlmUnityBackend());

        public string Name => ResearchLlmBackends.Package;

        /// <summary>실행기를 한 줄로. 모델이 올라온 뒤에는 올라온 네이티브 라이브러리의 이름(GPU 방식)도 적는다.</summary>
        public string Describe()
        {
            string library = _llm != null ? _llm.architecture : null;
            return "LLM for Unity(LlamaLib " + LLMUnitySetup.LlamaLibVersion + (string.IsNullOrEmpty(library) ? "" : ", " + library) + ")"
                + (_model == null ? "" : ", 모델 " + Path.GetFileName(_model));
        }

        /// <summary>
        /// 모델이 올라왔나. 본체가 올리는 동안 프레임마다 묻는다(메인 스레드).
        /// 네이티브 라이브러리를 미리 올리는 일이 끝난 프레임에 여기서 컴포넌트를 켠다(<see cref="Activate"/>).
        /// </summary>
        public bool IsReady
        {
            get
            {
                if (_failure != null || _config == null) return false;
                if (!_activated)
                {
                    // 미리 올리는 일이 끝나기를 기다린다. 실패로 끝났어도 컴포넌트를 켠다(컴포넌트가 제 힘으로 올려 보고, 안 되면 failed로 알린다).
                    if (_warm != null && !_warm.IsCompleted) return false;
                    Activate();
                    return false;
                }
                bool ready = _llm != null && _llm.started;
                if (ready && !_libraryChecked)
                {
                    // cuBLAS를 올리지 못하면 LlamaLib이 다음 후보(Vulkan · CPU)로 넘어간다. 답은 나오지만 측정한 것과 같은 답이 아닐 수 있어 알린다.
                    _libraryChecked = true;
                    string library = _llm.architecture ?? "";
                    if (_wantsGpu && library.IndexOf("cublas", StringComparison.OrdinalIgnoreCase) < 0)
                        Debug.LogWarning("[새 룰 LLM] 올라온 라이브러리가 측정에 쓴 cuBLAS가 아니다: " + library + ". 같은 화면에 다른 답이 나올 수 있다.");
                    ReleaseWarm();
                }
                return ready;
            }
        }

        public string Failure => _failure ?? (_llm != null && _llm.failed ? "패키지가 모델을 올리지 못했다(콘솔의 LLMUnity 줄을 본다)" : null);

        /// <summary>
        /// 모델을 올리기 시작한다. 메인 스레드를 잡지 않게 두 걸음으로 나눈다(2026-12-11, 설계 §9.11):
        ///   ① 여기서는 네이티브 라이브러리(cuBLAS와 CUDA 런타임, 1.3GB쯤)를 다른 스레드에서 미리 올리기만 시작한다.
        ///   ② 그 일이 끝나면 <see cref="IsReady"/>가 컴포넌트를 켠다(<see cref="Activate"/>). 라이브러리가 이미 프로세스에 올라와 있어 금방 끝난다.
        /// 12-11의 재생에서, 한 걸음으로 하던 때는 이 호출이 메인 스레드를 5.9초 잡았다(화면이 그만큼 멈췄다).
        /// </summary>
        public void Load(ResearchLlmConfig config)
        {
            _config = config;
            _model = config.ModelPath;
            _wantsGpu = config.GpuLayers > 0;
            try
            {
#if UNITY_EDITOR || UNITY_STANDALONE
                UndreamAI.LlamaLib.LlamaLib.baseLibraryPath = NativeSafePath(UndreamAI.LlamaLib.LlamaLib.baseLibraryPath);
#endif
                PreferCublas();
#if UNITY_EDITOR || UNITY_STANDALONE
                bool gpu = _wantsGpu;
                _warm = Task.Run(() => new UndreamAI.LlamaLib.LlamaLib(gpu));
#endif
            }
            catch (Exception)
            {
                // 미리 올리지 못해도 컴포넌트가 직접 올린다(그때는 메인 스레드가 그만큼 멈춘다).
                _warm = null;
            }
        }

        /// <summary>
        /// 패키지의 컴포넌트를 만들어 켠다(메인 스레드). 컴포넌트는 켜질 때(Awake) 모델을 올리므로, 꺼 둔 게임 오브젝트에 붙여 값을 정한 뒤에 켠다.
        /// 모델을 올리는 일은 패키지가 다른 스레드에서 한다(끝나면 <c>started</c>, 실패하면 <c>failed</c>).
        /// </summary>
        private void Activate()
        {
            _activated = true;
            try
            {
                _holder = new GameObject("ResearchLlm.Model");
                _holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_holder);
                _llm = _holder.AddComponent<LLM>();
                _llm.dontDestroyOnLoad = false;
                SetModelPath(_llm, NativeSafePath(_config.ModelPath));
                _llm.numGPULayers = _config.GpuLayers;
                _llm.contextSize = _config.ContextSize;
                _llm.batchSize = MeasuredBatchSize;
                _holder.SetActive(true);
            }
            catch (Exception exception)
            {
                _failure = exception.GetType().Name + ": " + exception.Message;
                ReleaseWarm();
            }
        }

        /// <summary>
        /// 패키지의 네이티브 쪽에 넘겨도 되는 경로로 바꾼다(2026-12-11, LLMTest/docs/2026-12-11-tac-llm-build-measure.md §10.5).
        /// 패키지는 라이브러리를 Windows의 LoadLibraryA로 여는데 Unity는 그 글자를 UTF-8로 넘긴다. 그래서 경로에 한글이 있으면
        /// (폴더 이름, 한글 윈도우 사용자 이름) 라이브러리가 열리지 않는다. 빌드에서 경로에 영문(ASCII)이 아닌 글자가 있고 그 파일이 게임 폴더
        /// 안에 있으면, 게임 폴더를 뗀 상대 경로(모두 영문)를 돌려준다. Windows는 그런 경로를 exe가 있는 폴더에서 찾고, C# 쪽은 작업 폴더에서
        /// 찾으므로 작업 폴더를 게임 폴더로 맞춘다(exe를 더블클릭하면 이미 그렇다). 그 밖에는 받은 경로 그대로다. 메인 스레드에서 부른다.
        /// </summary>
        private static string NativeSafePath(string path)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (string.IsNullOrEmpty(path) || IsAscii(path)) return path;
            try
            {
                string game = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath)).TrimEnd('\\') + "\\";
                string full = Path.GetFullPath(path);
                if (!full.StartsWith(game, StringComparison.OrdinalIgnoreCase)) return path;
                string relative = full.Substring(game.Length);
                if (relative.Length == 0 || !IsAscii(relative)) return path;
                Directory.SetCurrentDirectory(game);
                return relative;
            }
            catch (Exception)
            {
                // 바꾸지 못하면 받은 경로로 해 본다(열리지 않으면 룰의 선택으로 둔다).
                return path;
            }
#else
            return path;
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static bool IsAscii(string text)
        {
            foreach (char letter in text)
                if (letter > 127) return false;
            return true;
        }
#endif

        /// <summary>
        /// 모델 파일의 경로를 컴포넌트에 넣는다. 패키지의 <c>model</c> 속성은 넣을 때 모델 파일의 머리(GGUF)를 통째로 읽는다
        /// (어휘 수십만 줄을 하나씩 읽는다. .NET 8에서 0.7~0.9초, 에디터의 Mono에서는 더 걸린다). 그 일이 메인 스레드에서 돌아 화면이 멈춘다.
        /// 읽어서 얻는 것(문맥 크기의 상한, 임베딩 전용 모델인지)은 우리가 쓰지 않는다: 문맥은 8192로 정해 두었고(모델의 상한 262144 아래),
        /// 임베딩 전용이 아닌 것이 기본값이다. 그래서 직렬화 칸 <c>_model</c>에 경로를 바로 넣는다. 올릴 때 패키지가 그 경로의 파일이 있는지 다시 본다.
        /// 칸을 찾지 못하면(패키지의 판이 바뀜) 속성으로 넣는다(화면은 멈추지만 동작은 같다).
        /// </summary>
        private static void SetModelPath(LLM llm, string path)
        {
            FieldInfo field = typeof(LLM).GetField("_model", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null && field.FieldType == typeof(string)) field.SetValue(llm, path);
            else llm.model = path;
        }

        /// <summary>
        /// 미리 올린 네이티브 라이브러리를 닫는다. 컴포넌트가 제 것을 만든 뒤에 부르므로 DLL은 프로세스에 그대로 남는다(Windows가 올린 횟수를 센다).
        /// 아직 올리는 중이면(재생을 일찍 멈춤) 끝난 뒤에 닫는다.
        /// </summary>
        private void ReleaseWarm()
        {
            var warm = _warm;
            _warm = null;
            if (warm == null) return;
            warm.ContinueWith(task =>
            {
                if (task.Status == TaskStatus.RanToCompletion)
                {
                    try
                    {
                        var library = task.Result;
                        if (library != null)
                        {
                            library.Dispose();
                            // 패키지의 마무리 함수(~LlamaLib)가 닫기를 한 번 더 부르지 않게 한다.
                            GC.SuppressFinalize(library);
                        }
                    }
                    catch (Exception)
                    {
                        // 닫다가 난 오류는 버린다.
                    }
                }
                else
                {
                    // 올리지 못했다: 예외를 읽어 둔다(읽지 않은 예외로 남지 않게).
                    _ = task.Exception;
                }
            });
        }

        /// <summary>
        /// 측정에 쓴 GPU 방식(cuBLAS)으로 올리게 한다(2026-12-04 사용자 결정 Q-F4. 방식이 다르면 같은 화면에 다른 답이 나온다).
        /// 패키지는 에디터가 뜰 때 cuBLAS를 후보에서 빼 둔다(기본이 tinyBLAS다. 인스펙터의 "Light build for Nvidia GPUs").
        /// 후보 목록은 컴포넌트가 켜질 때(LlamaLib을 만들 때) 한 번 읽히므로, 켜기 직전에 tinyBLAS를 빼는 쪽으로 뒤집는다.
        /// cuBLAS 라이브러리 파일이 없으면(패키지의 빌드 기본값은 cuBLAS를 싣지 않는다) 패키지가 정한 대로 둔다.
        /// </summary>
        private static void PreferCublas()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            string folder = UndreamAI.LlamaLib.LlamaLib.baseLibraryPath;
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            if (Directory.GetFiles(folder, "llamalib_*cublas*").Length == 0) return;
            UndreamAI.LlamaLib.LlamaLib.libraryExclusion = new List<string> { "tinyblas" };
#endif
        }

        public void Ask(string system, string user, string schema, ResearchLlmConfig config, Action<ResearchLlmReply> done)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                if (_agent == null) _agent = new UndreamAI.LlamaLib.LLMAgent(_llm.llmService, "");
                _agent.SystemPrompt = system;
                // 온도는 측정에서 정수 0으로 보냈다. 같은 글자가 가게 정수로 떨어지는 값은 정수로 넣는다.
                JToken temperature = config.Temperature == Math.Floor(config.Temperature)
                    ? new JValue((long)config.Temperature) : new JValue(config.Temperature);
                _agent.SetCompletionParameters(new JObject
                {
                    { "temperature", temperature },
                    { "seed", config.Seed },
                    { "n_predict", config.NumPredict },
                    { "cache_prompt", config.CachePrompt },
                });
                _agent.SetGrammar(schema);
            }
            catch (Exception exception)
            {
                done(ResearchLlmReply.Failure("request", exception.GetType().Name + ": " + exception.Message, watch.ElapsedMilliseconds));
                return;
            }
            var agent = _agent;
            // 답을 쓰는 동안(1.5~2.3초) 게임의 프레임을 막지 않게 다른 스레드에서 부른다. 요청은 한 번에 하나뿐이다.
            Task.Run(() =>
            {
                try
                {
                    string raw = agent.Chat(user, false, null, true);
                    long milliseconds = watch.ElapsedMilliseconds;
                    string content = (string)JObject.Parse(raw)["content"];
                    done(content == null
                        ? ResearchLlmReply.Failure("request", "답에 content가 없다: " + raw, milliseconds)
                        : ResearchLlmReply.Answer(content, milliseconds, raw));
                }
                catch (Exception exception)
                {
                    done(ResearchLlmReply.Failure("request", exception.GetType().Name + ": " + exception.Message, watch.ElapsedMilliseconds));
                }
            });
        }

        public void Dispose()
        {
            _agent = null;
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            _holder = null;
            _llm = null;
            ReleaseWarm();
        }
    }
}
