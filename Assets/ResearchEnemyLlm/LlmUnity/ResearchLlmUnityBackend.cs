using System;
using System.Diagnostics;
using System.IO;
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
    /// </summary>
    public sealed class ResearchLlmUnityBackend : IResearchLlmBackend
    {
        private GameObject _holder;
        private LLM _llm;
        private UndreamAI.LlamaLib.LLMAgent _agent;
        private string _failure;
        private string _model;

        /// <summary>게임이 시작할 때 이 실행기를 본체의 목록에 올린다(본체가 묻는 길을 채우기 전).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => ResearchLlmBackends.Register(ResearchLlmBackends.Package, () => new ResearchLlmUnityBackend());

        public string Name => ResearchLlmBackends.Package;

        public string Describe() =>
            "LLM for Unity(LlamaLib " + LLMUnitySetup.LlamaLibVersion + ")" + (_model == null ? "" : ", 모델 " + Path.GetFileName(_model));

        public bool IsReady => _failure == null && _llm != null && _llm.started;

        public string Failure => _failure ?? (_llm != null && _llm.failed ? "패키지가 모델을 올리지 못했다(콘솔의 LLMUnity 줄을 본다)" : null);

        /// <summary>
        /// 모델을 올리기 시작한다. 컴포넌트는 켜질 때(Awake) 모델을 올리므로, 꺼 둔 게임 오브젝트에 붙여 값을 정한 뒤에 켠다.
        /// 올리는 일은 패키지가 다른 스레드에서 한다(끝나면 <c>started</c>, 실패하면 <c>failed</c>).
        /// </summary>
        public void Load(ResearchLlmConfig config)
        {
            try
            {
                _model = config.ModelPath;
                _holder = new GameObject("ResearchLlm.Model");
                _holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_holder);
                _llm = _holder.AddComponent<LLM>();
                _llm.dontDestroyOnLoad = false;
                _llm.model = config.ModelPath;
                _llm.numGPULayers = config.GpuLayers;
                _llm.contextSize = config.ContextSize;
                _holder.SetActive(true);
            }
            catch (Exception exception)
            {
                _failure = exception.GetType().Name + ": " + exception.Message;
            }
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
        }
    }
}
