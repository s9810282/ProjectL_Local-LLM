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
    ///   모델 파일      실행 인자 <c>-researchLlmModel 경로</c> → 환경 변수 <c>RESEARCH_LLM_MODEL</c> → 에디터에서만 <c>LLMTest/config/llm_runner.json</c>의 model
    ///   기록 폴더      실행 인자 <c>-researchLlmLog 폴더|off</c> → 에디터는 <c>LLMTest/results/unity_llm/날짜_시각</c>, 빌드는 저장 폴더 아래
    /// </summary>
    public sealed class ResearchLlmConfig
    {
        /// <summary>패키지의 실행기가 있으면 그것으로 묻고, 없으면 묻는 길을 비운다(룰의 선택).</summary>
        public const string ModeAuto = "auto";
        /// <summary>묻는 길을 비운다(룰의 선택. 복귀 확인 U6).</summary>
        public const string ModeOff = "off";
        /// <summary>에디터의 메뉴가 고른 값을 두는 곳(EditorPrefs의 열쇠).</summary>
        public const string EditorModeKey = "ProjectL.Research.Llm.Mode";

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
#endif
            config.ModelPath = string.IsNullOrEmpty(model) ? null : model;

            if (int.TryParse(Argument(args, "-researchLlmGpuLayers"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int layers) &&
                layers >= 0) config.GpuLayers = layers;
            config.Overlay = Argument(args, "-researchLlmOverlay") != "off";
            config.WantReason = Argument(args, "-researchLlmReason") == "on";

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

        /// <summary>프로젝트 폴더(Assets의 위). 에디터에서만 뜻이 있다.</summary>
        public static string ProjectRoot() => Path.GetDirectoryName(Application.dataPath);

        private static string Argument(string[] args, string name)
        {
            int at = Array.FindIndex(args, arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
