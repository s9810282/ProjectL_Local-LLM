using System;
using System.Reflection;
using UnityEngine;

/// <summary>
/// 연구 저장소 전용(LLMTest/docs/2026-12-03-planner-out-of-process-design.md §14 C-2b): 게임이 시작할 때 계획 프로그램을 미리 띄운다.
/// 실행 인자 <c>-researchPlannerHost 경로</c>가 있을 때만 일한다. 인자가 없으면 아무 일도 하지 않는다.
/// 계획 프로그램은 막 떴을 때의 첫 계획이 몇 배 느리다(.NET이 메서드를 처음에는 대충 컴파일한다). 그래서 첫 적 턴이 오기 전에
/// 띄워 두고, 프로그램이 제 옆에 저장된 판으로 계획을 돌려 데우게 한다. 띄우고 데우는 일은 계획 AI 쪽 연결 코드
/// (<c>PlannerRemote.Prestart</c>)가 일 스레드에서 한다. 이 파일은 "게임이 시작됐다"는 때만 알려 준다.
/// <para>
/// 이 어셈블리는 게임 어셈블리를 참조하지 않으므로 리플렉션으로 부른다(자동 재생 <see cref="ResearchRuntimeAutoPlay"/>와 같은 방식).
/// 그래서 게임 파일에 연결 줄이 필요 없다. <c>-researchPlannerPrestart off</c>를 주면 연결 코드가 미리 띄우지 않는다(전처럼 첫 계획 요청 때 띄운다).
/// </para>
/// </summary>
public static class ResearchPlannerPrestart
{
    private const string RemoteTypeName =
        "ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner.PlannerRemote";

    /// <summary>무엇을 했는지 한 줄(자동 재생 도구나 로그에서 읽는다).</summary>
    public static string Status { get; private set; } = "prestart not asked (no -researchPlannerHost)";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Init()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-researchPlannerHost") < 0) return;
        try
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(RemoteTypeName, false);
                if (type == null) continue;
                MethodInfo method = type.GetMethod("Prestart", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (method == null)
                {
                    Status = "prestart method not found";
                    return;
                }
                method.Invoke(null, null);
                Status = "prestart asked at " + Time.realtimeSinceStartupAsDouble.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "s";
                return;
            }
            Status = "planner type not found";
        }
        catch (Exception exception)
        {
            // 미리 띄우지 못해도 게임은 그대로 돈다. 계획 프로그램은 첫 계획 요청 때 뜬다.
            Status = "prestart failed: " + exception.GetType().Name + ": " + exception.Message;
        }
        finally
        {
            Debug.Log("[ResearchPlannerPrestart] " + Status);
        }
    }
}
