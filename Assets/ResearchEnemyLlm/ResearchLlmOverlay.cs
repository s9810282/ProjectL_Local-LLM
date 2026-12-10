using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectL.Research.Llm
{
    /// <summary>
    /// 연구용 겹쳐 그리기(설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU5). 화면 왼쪽 위에 LLM 연결의 상태 한 줄,
    /// 지금까지의 수 한 줄, 최근 결정 몇 줄(유닛 · 둔 행동 · 채택 / 갈림 / 오류 · 걸린 시간, 이유 문장이 있으면 그 문장)을 그린다.
    /// 게임의 View는 고치지 않는다(IMGUI로 그 위에 그린다). 요청이나 알릴 결정이 한 번도 없었으면 아무것도 그리지 않는다.
    /// F9로 끄고 켠다. 실행 인자 <c>-researchLlmOverlay off</c>면 만들지 않는다.
    /// </summary>
    public sealed class ResearchLlmOverlay : MonoBehaviour
    {
        private GUIStyle _style;
        private bool _visible = true;

        /// <summary>읽을 본체.</summary>
        public ResearchLlmHost Host { get; set; }

        private void Update()
        {
            // 이 프로젝트는 새 입력 시스템만 쓴다(IMGUI의 키 이벤트는 오지 않는다). 키보드가 없으면 그대로 둔다.
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f9Key.wasPressedThisFrame) _visible = !_visible;
        }

        private void OnGUI()
        {
            if (!_visible || Host == null || !Host.Seen) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = false, alignment = TextAnchor.UpperLeft };
            // 1080 줄 화면을 기준으로 글자 크기를 맞춘다.
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            var before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Mathf.Min(620f, Screen.width / scale - 20f);
            string text = "새 룰 LLM · " + Host.StateLine() + "\n" + Host.CountLine();
            foreach (string line in Host.Recent) text += "\n" + line;
            float height = _style.CalcHeight(new GUIContent(text), width - 16f) + 12f;
            var area = new Rect(10f, 10f, width, height);
            var color = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(area.x + 8f, area.y + 6f, area.width - 16f, area.height - 12f), text, _style);
            GUI.color = color;
            GUI.matrix = before;
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// 에디터 재생에서 LLM 연결을 어떻게 돌릴지 고르는 메뉴(ProjectL/Research/LLM 묻는 길). 값은 이 PC의 에디터 설정에 남고 재생을 누를 때 읽는다.
    /// 실행 인자 <c>-researchLlm</c>이 있으면 그 값이 먼저다. 가짜는 LLM 없이 기다림 · 겹쳐 그리기 · 기록의 흐름을 볼 때 쓴다.
    /// </summary>
    internal static class ResearchLlmMenu
    {
        private const string Root = "ProjectL/Research/LLM 묻는 길/";
        private const string AutoItem = Root + "패키지로 묻기 (기본)";
        private const string SameItem = Root + "가짜: 늘 같은 후보 → 채택 (1.5초 뒤 답)";
        private const string FirstItem = Root + "가짜: 늘 첫 후보 → 두 순서가 갈림";
        private const string GarbageItem = Root + "가짜: 못 읽을 답 → 오류";
        private const string OffItem = Root + "끔 (룰의 선택)";

        private static string Current => UnityEditor.EditorPrefs.GetString(ResearchLlmConfig.EditorModeKey, ResearchLlmConfig.ModeAuto);

        private static void Set(string mode)
        {
            UnityEditor.EditorPrefs.SetString(ResearchLlmConfig.EditorModeKey, mode);
            Debug.Log("[새 룰 LLM] 다음 재생부터 '" + mode + "'로 돈다. 적 AI 종류(조정 에셋의 Decision Model)가 TacticalLlm…일 때만 묻는다.");
        }

        private static bool Check(string item, string mode)
        {
            UnityEditor.Menu.SetChecked(item, Current == mode);
            return true;
        }

        [UnityEditor.MenuItem(AutoItem, false, 0)]
        private static void Auto() => Set(ResearchLlmConfig.ModeAuto);

        [UnityEditor.MenuItem(AutoItem, true)]
        private static bool AutoCheck() => Check(AutoItem, ResearchLlmConfig.ModeAuto);

        [UnityEditor.MenuItem(SameItem, false, 20)]
        private static void Same() => Set("fake:same:1500");

        [UnityEditor.MenuItem(SameItem, true)]
        private static bool SameCheck() => Check(SameItem, "fake:same:1500");

        [UnityEditor.MenuItem(FirstItem, false, 21)]
        private static void First() => Set("fake:first:1500");

        [UnityEditor.MenuItem(FirstItem, true)]
        private static bool FirstCheck() => Check(FirstItem, "fake:first:1500");

        [UnityEditor.MenuItem(GarbageItem, false, 22)]
        private static void Garbage() => Set("fake:garbage:300");

        [UnityEditor.MenuItem(GarbageItem, true)]
        private static bool GarbageCheck() => Check(GarbageItem, "fake:garbage:300");

        [UnityEditor.MenuItem(OffItem, false, 40)]
        private static void Off() => Set(ResearchLlmConfig.ModeOff);

        [UnityEditor.MenuItem(OffItem, true)]
        private static bool OffCheck() => Check(OffItem, ResearchLlmConfig.ModeOff);
    }

    /// <summary>
    /// 에디터 재생에서 LLM을 쓰는 동안의 프레임 상한과, 모델을 미리 올릴지를 고르는 메뉴(2026-12-11, 설계 §9.8 Q-G6).
    /// 값은 이 PC의 에디터 설정에 남고 재생을 누를 때 읽는다. 실행 인자 <c>-researchLlmFrameCap</c> · <c>-researchLlmPreload</c>가 있으면 그 값이 먼저다.
    /// 둘 다 답을 바꾸지 않는다. 프레임 상한은 패키지의 실행기로 모델을 올린 재생에서만 걸리고 재생이 끝나면 되돌아간다.
    /// </summary>
    internal static class ResearchLlmPaceMenu
    {
        private const string CapRoot = "ProjectL/Research/LLM 프레임 상한/";
        private const string Cap60Item = CapRoot + "60장 (기본)";
        private const string Cap82Item = CapRoot + "82장";
        private const string Cap120Item = CapRoot + "120장";
        private const string CapOffItem = CapRoot + "걸지 않음";
        private const string WaitNoneItem = CapRoot + "답을 기다리는 동안: 따로 두지 않음 (기본)";
        private const string Wait30Item = CapRoot + "답을 기다리는 동안(화면이 멈춰 있을 때만): 30장";
        private const string Wait20Item = CapRoot + "답을 기다리는 동안(화면이 멈춰 있을 때만): 20장";
        private const string PreloadRoot = "ProjectL/Research/LLM 모델 미리 올리기/";
        private const string PreloadAutoItem = PreloadRoot + "자동: Decision Model이 LLM 종류일 때 (기본)";
        private const string PreloadOnItem = PreloadRoot + "늘";
        private const string PreloadOffItem = PreloadRoot + "끔 (첫 요청 때 올린다)";

        private static int Cap => UnityEditor.EditorPrefs.GetInt(ResearchLlmConfig.EditorFrameCapKey, ResearchLlmConfig.DefaultFrameCap);

        private static string Preload => UnityEditor.EditorPrefs.GetString(ResearchLlmConfig.EditorPreloadKey, ResearchLlmConfig.PreloadAuto);

        private static void SetCap(int frames)
        {
            UnityEditor.EditorPrefs.SetInt(ResearchLlmConfig.EditorFrameCapKey, frames);
            Debug.Log("[새 룰 LLM] 다음 재생부터 LLM을 쓰는 동안의 프레임 상한: " + (frames > 0 ? frames + "장" : "걸지 않음") + ".");
        }

        private static void SetPreload(string choice)
        {
            UnityEditor.EditorPrefs.SetString(ResearchLlmConfig.EditorPreloadKey, choice);
            Debug.Log("[새 룰 LLM] 다음 재생부터 모델 미리 올리기: " + choice + ".");
        }

        private static bool CheckCap(string item, int frames)
        {
            UnityEditor.Menu.SetChecked(item, Cap == frames);
            return true;
        }

        private static bool CheckPreload(string item, string choice)
        {
            UnityEditor.Menu.SetChecked(item, Preload == choice);
            return true;
        }

        [UnityEditor.MenuItem(Cap60Item, false, 100)]
        private static void Cap60() => SetCap(60);

        [UnityEditor.MenuItem(Cap60Item, true)]
        private static bool Cap60Check() => CheckCap(Cap60Item, 60);

        [UnityEditor.MenuItem(Cap82Item, false, 101)]
        private static void Cap82() => SetCap(82);

        [UnityEditor.MenuItem(Cap82Item, true)]
        private static bool Cap82Check() => CheckCap(Cap82Item, 82);

        [UnityEditor.MenuItem(Cap120Item, false, 102)]
        private static void Cap120() => SetCap(120);

        [UnityEditor.MenuItem(Cap120Item, true)]
        private static bool Cap120Check() => CheckCap(Cap120Item, 120);

        [UnityEditor.MenuItem(CapOffItem, false, 120)]
        private static void CapOff() => SetCap(0);

        [UnityEditor.MenuItem(CapOffItem, true)]
        private static bool CapOffCheck() => CheckCap(CapOffItem, 0);

        // 답을 기다리는 동안에만 더 낮추는 상한(2026-12-11, 설계 §9.11). 위의 상한이 걸린 재생에서만 듣는다.
        private static int WaitCap => UnityEditor.EditorPrefs.GetInt(ResearchLlmConfig.EditorWaitFrameCapKey, 0);

        private static void SetWaitCap(int frames)
        {
            UnityEditor.EditorPrefs.SetInt(ResearchLlmConfig.EditorWaitFrameCapKey, frames);
            Debug.Log("[새 룰 LLM] 다음 재생부터 답을 기다리는 동안의 프레임 상한: " + (frames > 0 ? frames + "장" : "따로 두지 않음") + ".");
        }

        private static bool CheckWaitCap(string item, int frames)
        {
            UnityEditor.Menu.SetChecked(item, WaitCap == frames);
            return true;
        }

        [UnityEditor.MenuItem(WaitNoneItem, false, 140)]
        private static void WaitNone() => SetWaitCap(0);

        [UnityEditor.MenuItem(WaitNoneItem, true)]
        private static bool WaitNoneCheck() => CheckWaitCap(WaitNoneItem, 0);

        [UnityEditor.MenuItem(Wait30Item, false, 141)]
        private static void Wait30() => SetWaitCap(30);

        [UnityEditor.MenuItem(Wait30Item, true)]
        private static bool Wait30Check() => CheckWaitCap(Wait30Item, 30);

        [UnityEditor.MenuItem(Wait20Item, false, 142)]
        private static void Wait20() => SetWaitCap(20);

        [UnityEditor.MenuItem(Wait20Item, true)]
        private static bool Wait20Check() => CheckWaitCap(Wait20Item, 20);

        [UnityEditor.MenuItem(PreloadAutoItem, false, 200)]
        private static void PreloadAuto() => SetPreload(ResearchLlmConfig.PreloadAuto);

        [UnityEditor.MenuItem(PreloadAutoItem, true)]
        private static bool PreloadAutoCheck() => CheckPreload(PreloadAutoItem, ResearchLlmConfig.PreloadAuto);

        [UnityEditor.MenuItem(PreloadOnItem, false, 201)]
        private static void PreloadOn() => SetPreload(ResearchLlmConfig.PreloadOn);

        [UnityEditor.MenuItem(PreloadOnItem, true)]
        private static bool PreloadOnCheck() => CheckPreload(PreloadOnItem, ResearchLlmConfig.PreloadOn);

        [UnityEditor.MenuItem(PreloadOffItem, false, 220)]
        private static void PreloadOff() => SetPreload(ResearchLlmConfig.PreloadOff);

        [UnityEditor.MenuItem(PreloadOffItem, true)]
        private static bool PreloadOffCheck() => CheckPreload(PreloadOffItem, ResearchLlmConfig.PreloadOff);
    }
#endif
}
