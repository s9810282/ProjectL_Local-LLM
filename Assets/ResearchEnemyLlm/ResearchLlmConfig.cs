using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ProjectL.Research.Llm
{
    /// <summary>
    /// LLM 연결의 설정(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU5 · FU7). 게임이 시작할 때 한 번 읽는다.
    /// 요청 조건(온도 0 · 씨앗 42 · 200 토큰 · 프롬프트 캐시 끔)과 모델을 올리는 값(GPU 층 99 · 문맥 8192)은 측정에 쓴 값 그대로다
    /// (시뮬레이터의 실행기 설정 <c>LLMTest/config/llm_runner.json</c>과 확인 프로그램 <c>core_port/llm_probe</c>). 바꾸면 잰 AI가 아니다.
    /// 읽는 곳(앞이 먼저다)
    ///   어떻게 돌릴지   실행 인자 <c>-researchLlm 값</c> → 에디터의 메뉴(ProjectL/Research/LLM 묻는 길) → auto
    ///   모델 파일      실행 인자 <c>-researchLlmModel 경로</c> → 환경 변수 <c>RESEARCH_LLM_MODEL</c> → 에디터는 <c>LLMTest/config/llm_runner.json</c>의 model,
    ///                빌드는 빌드에 든 모델(<c>StreamingAssets/ResearchLlm/*.gguf</c>. 배포용 빌드 <c>build_player.ps1 -Llm -ShipModel</c>이 넣는다)
    ///   기록 폴더      실행 인자 <c>-researchLlmLog 폴더|off</c> → 에디터는 <c>LLMTest/results/unity_llm/날짜_시각</c>, 빌드는 저장 폴더 아래
    ///   프레임 상한    실행 인자 <c>-researchLlmFrameCap 장수|off</c> → 에디터의 메뉴(ProjectL/Research/LLM 프레임 상한) → 60
    ///   기다리는 동안  실행 인자 <c>-researchLlmWaitFrameCap 장수|off</c> → 같은 메뉴의 "답을 기다리는 동안" → 따로 두지 않음
    ///   미리 올리기    실행 인자 <c>-researchLlmPreload on|off</c> → 에디터의 메뉴(ProjectL/Research/LLM 모델 미리 올리기) → 에디터는 자동, 빌드는 빌드에 든 모델을 쓸 때만 켬
    /// 프레임 상한과 미리 올리기는 답을 바꾸지 않는다(2026-12-11, 설계 §9.8 Q-G6: 첫 재생에서 요청이 게임 밖의 2.2배로 느리고 화면이 끊겼다).
    /// </summary>
    public sealed class ResearchLlmConfig
    {
        /// <summary>패키지의 실행기가 있으면 그것으로 묻고, 없으면 묻는 길을 비운다(룰의 선택).</summary>
        public const string ModeAuto = "auto";
        /// <summary>묻는 길을 비운다(룰의 선택. 복귀 확인 U6).</summary>
        public const string ModeOff = "off";
        /// <summary>에디터의 메뉴가 고른 값을 두는 곳(EditorPrefs의 열쇠).</summary>
        public const string EditorModeKey = "ProjectL.Research.Llm.Mode";
        /// <summary>에디터의 메뉴가 고른 프레임 상한을 두는 곳(EditorPrefs의 열쇠. 초당 장수, 0 = 걸지 않음).</summary>
        public const string EditorFrameCapKey = "ProjectL.Research.Llm.FrameCap";
        /// <summary>에디터의 메뉴가 고른 미리 올리기를 두는 곳(EditorPrefs의 열쇠. auto · on · off).</summary>
        public const string EditorPreloadKey = "ProjectL.Research.Llm.Preload";
        /// <summary>에디터의 메뉴가 고른, 답을 기다리는 동안의 프레임 상한을 두는 곳(EditorPrefs의 열쇠. 초당 장수, 0 = 따로 두지 않음).</summary>
        public const string EditorWaitFrameCapKey = "ProjectL.Research.Llm.WaitFrameCap";
        /// <summary>프레임 상한의 기본값(초당 장수).</summary>
        public const int DefaultFrameCap = 60;
        /// <summary>미리 올리기의 에디터 기본값: 조정 에셋의 Decision Model이 LLM 종류일 때만 미리 올린다.</summary>
        public const string PreloadAuto = "auto";
        public const string PreloadOn = "on";
        public const string PreloadOff = "off";
        /// <summary>배포용 빌드가 모델 파일을 두는 폴더(StreamingAssets 아래).</summary>
        public const string BundledFolder = "ResearchLlm";

        /// <summary>auto · off · fake:규칙[:ms](규칙 = same · first · garbage, ms = 답이 오기까지의 시간. 기본 1500).</summary>
        public string Mode { get; private set; } = ModeAuto;
        /// <summary><see cref="Mode"/>를 어디서 읽었나(기록용).</summary>
        public string ModeSource { get; private set; } = "기본값";
        /// <summary>모델 파일의 경로. 못 찾았으면 null.</summary>
        public string ModelPath { get; private set; }
        public string ModelSource { get; private set; } = "없음";
        /// <summary>GPU에 올리는 층 수(측정: 99 = 모두).</summary>
        public int GpuLayers { get; private set; } = 99;
        /// <summary>문맥 크기(측정: 8192).</summary>
        public int ContextSize { get; private set; } = 8192;
        public double Temperature => 0;
        public int Seed => 42;
        public int NumPredict => 200;
        public bool CachePrompt => false;
        /// <summary>기록 폴더. null이면 기록하지 않는다.</summary>
        public string LogFolder { get; private set; }
        public bool Overlay { get; private set; } = true;
        /// <summary>이유 문장을 받나(설계 FU8). 기본은 끈다: 측정한 형식과 같다.</summary>
        public bool WantReason { get; private set; }
        /// <summary>
        /// 패키지의 실행기로 LLM을 쓰는 동안의 프레임 상한(초당 장수, 0 = 걸지 않음. 설계 §9.8 Q-G6 가).
        /// 이 프로젝트는 수직 동기가 꺼져 있고 프레임 상한이 없어 게임이 프레임을 제한 없이 그린다. 그리기와 LLM의 계산이 GPU 하나를 번갈아 쓰므로,
        /// 상한이 없던 첫 재생에서는 요청이 게임 밖의 2.2배로 느렸고 화면이 끊겼다.
        /// </summary>
        public int FrameCap { get; private set; } = DefaultFrameCap;
        public string FrameCapSource { get; private set; } = "기본값";
        /// <summary>
        /// 답을 기다리는 동안에만 더 낮게 거는 프레임 상한(초당 장수, 0 = 따로 두지 않음. 기본은 0이다. 설계 §9.11).
        /// 12-11의 재생에서 에디터의 그리기가 상한 60에서도 GPU의 절반 가까이를 썼다(그만큼 LLM이 느리다). 적이 고르는 동안은 화면이 거의 그대로라
        /// 그동안만 장수를 낮추면 LLM의 몫이 는다. <see cref="FrameCap"/>이 걸린 재생에서만 듣고, 그보다 낮을 때만 뜻이 있다.
        /// 화면이 움직이는 동안(카메라가 움직이거나 마우스 · 키를 쓰는 동안과 그 뒤 0.5초)에는 낮추지 않는다(12-11 사용자: 30장이면 카메라 이동에서 티가 많이 난다).
        /// </summary>
        public int WaitFrameCap { get; private set; }
        public string WaitFrameCapSource { get; private set; } = "기본값";
        /// <summary>모델을 게임이 시작할 때 미리 올리나(설계 §9.8 Q-G6 나). 아니면 첫 요청이 올 때 올린다(첫 적 턴이 10초쯤 더 기다린다).</summary>
        public bool Preload { get; private set; }
        public string PreloadSource { get; private set; } = "기본값";

        /// <summary>가짜 실행기를 쓰는 값인가.</summary>
        public bool IsFake => Mode.StartsWith("fake:", StringComparison.Ordinal);

        // 칸은 JsonUtility가 채운다(코드에서 넣지 않는다는 경고를 끈다).
#pragma warning disable 0649
        [Serializable]
        private sealed class RunnerFile
        {
            public string model;
        }
#pragma warning restore 0649

        public static ResearchLlmConfig Read()
        {
            var config = new ResearchLlmConfig();
            string[] args = Environment.GetCommandLineArgs();
            string mode = Argument(args, "-researchLlm");
            if (!string.IsNullOrEmpty(mode))
            {
                config.Mode = mode;
                config.ModeSource = "실행 인자";
            }
#if UNITY_EDITOR
            else if (UnityEditor.EditorPrefs.HasKey(EditorModeKey))
            {
                config.Mode = UnityEditor.EditorPrefs.GetString(EditorModeKey, ModeAuto);
                config.ModeSource = "에디터 메뉴";
            }
#endif
            if (string.IsNullOrEmpty(config.Mode)) config.Mode = ModeAuto;

            string model = Argument(args, "-researchLlmModel");
            if (!string.IsNullOrEmpty(model)) config.ModelSource = "실행 인자";
            else
            {
                model = Environment.GetEnvironmentVariable("RESEARCH_LLM_MODEL");
                if (!string.IsNullOrEmpty(model)) config.ModelSource = "환경 변수";
            }
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(model))
            {
                // 에디터 재생에서는 측정에 쓴 실행기 설정의 모델 파일을 그대로 가리킨다(설계 Q-G5 가).
                string file = Path.Combine(ProjectRoot(), "LLMTest", "config", "llm_runner.json");
                try
                {
                    if (File.Exists(file))
                    {
                        model = JsonUtility.FromJson<RunnerFile>(File.ReadAllText(file))?.model;
                        if (!string.IsNullOrEmpty(model)) config.ModelSource = "LLMTest/config/llm_runner.json";
                    }
                }
                catch (Exception)
                {
                    model = null;
                }
            }
#else
            // 배포용 빌드: 실행 인자도 환경 변수도 없으면 빌드에 든 모델을 쓴다(exe를 그냥 띄워도 LLM이 돈다). 모델이 없는 빌드는 전과 같다.
            bool bundled = false;
            if (string.IsNullOrEmpty(model))
            {
                model = BundledModel();
                bundled = !string.IsNullOrEmpty(model);
                if (bundled) config.ModelSource = "빌드에 든 모델";
            }
#endif
            config.ModelPath = string.IsNullOrEmpty(model) ? null : model;

            if (int.TryParse(Argument(args, "-researchLlmGpuLayers"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int layers) &&
                layers >= 0) config.GpuLayers = layers;
            config.Overlay = Argument(args, "-researchLlmOverlay") != "off";
            config.WantReason = Argument(args, "-researchLlmReason") == "on";

            string cap = Argument(args, "-researchLlmFrameCap");
            if (cap == "off")
            {
                config.FrameCap = 0;
                config.FrameCapSource = "실행 인자";
            }
            else if (int.TryParse(cap, NumberStyles.Integer, CultureInfo.InvariantCulture, out int frames) && frames > 0)
            {
                config.FrameCap = frames;
                config.FrameCapSource = "실행 인자";
            }
#if UNITY_EDITOR
            else if (UnityEditor.EditorPrefs.HasKey(EditorFrameCapKey))
            {
                config.FrameCap = Math.Max(0, UnityEditor.EditorPrefs.GetInt(EditorFrameCapKey, DefaultFrameCap));
                config.FrameCapSource = "에디터 메뉴";
            }
#endif

            string waitCap = Argument(args, "-researchLlmWaitFrameCap");
            if (waitCap == "off")
            {
                config.WaitFrameCap = 0;
                config.WaitFrameCapSource = "실행 인자";
            }
            else if (int.TryParse(waitCap, NumberStyles.Integer, CultureInfo.InvariantCulture, out int waitFrames) && waitFrames > 0)
            {
                config.WaitFrameCap = waitFrames;
                config.WaitFrameCapSource = "실행 인자";
            }
#if UNITY_EDITOR
            else if (UnityEditor.EditorPrefs.HasKey(EditorWaitFrameCapKey))
            {
                config.WaitFrameCap = Math.Max(0, UnityEditor.EditorPrefs.GetInt(EditorWaitFrameCapKey, 0));
                config.WaitFrameCapSource = "에디터 메뉴";
            }
#endif

            string preload = Argument(args, "-researchLlmPreload");
            if (preload == PreloadOn || preload == PreloadOff)
            {
                config.Preload = preload == PreloadOn;
                config.PreloadSource = "실행 인자";
            }
#if UNITY_EDITOR
            else
            {
                string choice = UnityEditor.EditorPrefs.GetString(EditorPreloadKey, PreloadAuto);
                if (choice == PreloadOn || choice == PreloadOff)
                {
                    config.Preload = choice == PreloadOn;
                    config.PreloadSource = "에디터 메뉴";
                }
                else
                {
                    config.Preload = EditorTuningAsksLlm();
                    config.PreloadSource = "자동(조정 에셋의 Decision Model)";
                }
            }
#else
            else if (bundled)
            {
                // 모델을 실은 빌드는 LLM으로 두려고 만든 것이다. 타이틀에서 미리 올려 첫 적 턴이 모델을 기다리지 않게 한다.
                config.Preload = true;
                config.PreloadSource = "자동(빌드에 든 모델)";
            }
#endif

            string log = Argument(args, "-researchLlmLog");
            if (log == "off") config.LogFolder = null;
            else if (!string.IsNullOrEmpty(log)) config.LogFolder = log;
            else
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
#if UNITY_EDITOR
                config.LogFolder = Path.Combine(ProjectRoot(), "LLMTest", "results", "unity_llm", stamp);
#else
                config.LogFolder = Path.Combine(Application.persistentDataPath, "research_llm", stamp);
#endif
            }
            return config;
        }

        /// <summary>가짜 실행기의 규칙과 답까지의 시간. <see cref="Mode"/>가 fake:규칙[:ms]일 때만 뜻이 있다.</summary>
        public (string rule, int delay) Fake()
        {
            string[] parts = Mode.Split(':');
            string rule = parts.Length > 1 ? parts[1] : "same";
            int delay = parts.Length > 2 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                ? parsed : 1500;
            return (rule, delay);
        }

#if UNITY_EDITOR
        /// <summary>
        /// 조정 에셋의 Decision Model이 LLM 종류(TacticalLlmReckless = 5 · TacticalLlmCautious = 6)인가. 에셋은 읽기만 한다.
        /// 이 어셈블리는 그 열거형이 있는 어셈블리를 참조하지 않아 값을 수로 본다(값은 연결 줄 <c>EnemyDecisionSettings.cs</c>에 있다).
        /// 에셋을 찾지 못하거나 칸이 없으면 거짓이다(그러면 첫 요청 때 올린다).
        /// </summary>
        private static bool EditorTuningAsksLlm()
        {
            const string asset = "Assets/ProjectL/DataBaseSO/InGameGroup/EnemyAi/Item/EnemyAiTuning_Default.asset";
            try
            {
                var tuning = UnityEditor.AssetDatabase.LoadMainAssetAtPath(asset);
                if (tuning == null) return false;
                var model = new UnityEditor.SerializedObject(tuning).FindProperty("decisionModel");
                return model != null && (model.intValue == 5 || model.intValue == 6);
            }
            catch (Exception)
            {
                return false;
            }
        }
#endif

#if !UNITY_EDITOR
        /// <summary>빌드에 든 모델 파일의 경로. 폴더가 없거나 비어 있으면 null이다. 여럿이면 이름이 앞선 것을 쓴다.</summary>
        private static string BundledModel()
        {
            try
            {
                string folder = Path.Combine(Application.streamingAssetsPath, BundledFolder);
                if (!Directory.Exists(folder)) return null;
                string[] files = Directory.GetFiles(folder, "*.gguf");
                if (files.Length == 0) return null;
                Array.Sort(files, StringComparer.Ordinal);
                return files[0].Replace('\\', '/');
            }
            catch (Exception)
            {
                // 폴더를 읽지 못하면 모델이 없는 것으로 본다(룰의 선택).
                return null;
            }
        }
#endif

        /// <summary>프로젝트 폴더(Assets의 위). 에디터에서만 뜻이 있다.</summary>
        public static string ProjectRoot() => Path.GetDirectoryName(Application.dataPath);

        private static string Argument(string[] args, string name)
        {
            int at = Array.FindIndex(args, arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
