using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// 연구 저장소 전용(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §22): 게임의 프레임 수를 적고, 원하면 상한을 둔다.
/// 실행 인자가 있을 때만 일한다. 인자가 없으면 아무 일도 하지 않는다. 게임 파일은 바꾸지 않는다.
/// <para>
/// <c>-researchFrameInfo</c>: 시작할 때 게임의 프레임 설정(수직 동기, 프레임 상한, 화면 주사율)을 로그에 적고, 5초마다 그동안의
/// 초당 프레임 수를 적는다.
/// <c>-researchFrameCap N</c>: 프레임 상한을 초당 N장으로 둔다(<c>Application.targetFrameRate</c>). 위 기록도 함께 한다.
/// </para>
/// <para>
/// 왜 만들었나: 이 프로젝트의 품질 설정은 수직 동기가 꺼져 있고 게임 코드에 프레임 상한이 없다. 그러면 게임이 낼 수 있는 만큼
/// 프레임을 내고 CPU를 그만큼 쓴다. 실제 플레이에서 얼마나 내는지, 상한을 두면 CPU 사용률이 얼마나 달라지는지를 같은 빌드에서 보려는 것이다.
/// </para>
/// </summary>
public sealed class ResearchFrameCap : MonoBehaviour
{
    private const double ReportSeconds = 5.0;

    private double _windowStart;
    private int _frames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        string[] args = Environment.GetCommandLineArgs();
        int capAt = Array.IndexOf(args, "-researchFrameCap");
        bool info = Array.IndexOf(args, "-researchFrameInfo") >= 0;
        if (capAt < 0 && !info) return;

        var culture = CultureInfo.InvariantCulture;
        Debug.Log("[ResearchFrameCap] game settings at start: vSyncCount " + QualitySettings.vSyncCount.ToString(culture) +
                  ", targetFrameRate " + Application.targetFrameRate.ToString(culture) +
                  ", quality level " + QualitySettings.GetQualityLevel().ToString(culture) +
                  ", screen refresh " + Screen.currentResolution.refreshRateRatio.value.ToString("F0", culture) + " Hz");
        if (capAt >= 0)
        {
            if (capAt + 1 < args.Length && int.TryParse(args[capAt + 1], NumberStyles.Integer, culture, out int cap) && cap >= 10 && cap <= 1000)
            {
                // 수직 동기가 켜져 있으면 프레임 상한이 무시되므로 끈다(이 프로젝트의 설정은 이미 꺼져 있다).
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = cap;
                Debug.Log("[ResearchFrameCap] frame cap set to " + cap.ToString(culture) + " per second");
            }
            else
            {
                Debug.Log("[ResearchFrameCap] frame cap value not usable (10..1000): " + (capAt + 1 < args.Length ? args[capAt + 1] : "(none)"));
            }
        }
        var host = new GameObject("ResearchFrameCap");
        DontDestroyOnLoad(host);
        host.AddComponent<ResearchFrameCap>();
    }

    private void Start()
    {
        _windowStart = Time.realtimeSinceStartupAsDouble;
    }

    private void Update()
    {
        _frames++;
        double now = Time.realtimeSinceStartupAsDouble;
        double elapsed = now - _windowStart;
        if (elapsed < ReportSeconds) return;
        var culture = CultureInfo.InvariantCulture;
        Debug.Log("[ResearchFrameCap] fps " + (_frames / elapsed).ToString("F0", culture) + " over " + elapsed.ToString("F1", culture) +
                  " s (vSyncCount " + QualitySettings.vSyncCount.ToString(culture) + ", targetFrameRate " + Application.targetFrameRate.ToString(culture) + ")");
        _frames = 0;
        _windowStart = now;
    }
}
