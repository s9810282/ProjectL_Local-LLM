using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// 연구 저장소 전용(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §19 DP2): 게임이 시작할 때 계획 DLL의 자체 점검을 돌린다.
/// 실행 인자 <c>-researchPlannerSelfCheck 판폴더</c>가 있을 때만 일한다. 인자가 없으면 아무 일도 하지 않는다.
/// 출시 조건 빌드에는 전투로 바로 들어가는 개발 진입이 없어 자동 재생이 전투에 닿지 못한다. 그래서 저장된 판으로 계획 AI 쪽 점검 함수
/// (<c>PlannerNative.SelfCheck</c>)를 일 스레드에서 부른다. 점검 함수가 결과를 <c>-researchPlannerSelfCheckOut 파일</c>에 적는다
/// (없으면 판 폴더의 <c>selfcheck_result.txt</c>). 재는 스크립트가 그 파일을 기다렸다가 게임 창을 닫는다.
/// <para>
/// 이 어셈블리는 게임 어셈블리를 참조하지 않으므로 리플렉션으로 부른다(<see cref="ResearchPlannerPrestart"/>와 같은 방식).
/// 형식이나 메서드를 찾지 못하면(빌드가 걷어냈을 때) 그 까닭을 결과 파일에 적는다.
/// </para>
/// </summary>
public static class ResearchPlannerSelfCheck
{
    private const string NativeTypeName =
        "ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner.PlannerNative";
    private const string FolderArgument = "-researchPlannerSelfCheck";
    private const string OutputArgument = "-researchPlannerSelfCheckOut";

    /// <summary>무엇을 했는지 한 줄(로그에서 읽는다).</summary>
    public static string Status { get; private set; } = "self check not asked (no -researchPlannerSelfCheck)";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Init()
    {
        string folder = Argument(FolderArgument);
        if (folder == null) return;
        string output = Argument(OutputArgument) ?? Path.Combine(folder, "selfcheck_result.txt");
        try
        {
            MethodInfo method = null;
            bool typeFound = false;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(NativeTypeName, false);
                if (type == null) continue;
                typeFound = true;
                method = type.GetMethod("SelfCheck", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                break;
            }
            if (method == null)
            {
                Status = typeFound ? "self check method not found" : "planner type not found";
                WriteFailure(output, Status);
                return;
            }
            var thread = new Thread(Run) { IsBackground = true, Name = "ResearchPlannerSelfCheck" };
            thread.Start(new object[] { method, folder, output });
            Status = "self check started";
        }
        catch (Exception exception)
        {
            Status = "self check failed to start: " + exception.GetType().Name + ": " + exception.Message;
            WriteFailure(output, Status);
        }
        finally
        {
            Debug.Log("[ResearchPlannerSelfCheck] " + Status);
        }
    }

    private static void Run(object state)
    {
        var parts = (object[])state;
        string output = (string)parts[2];
        try
        {
            ((MethodInfo)parts[0]).Invoke(null, new object[] { parts[1], output });
        }
        catch (Exception exception)
        {
            // 점검 함수는 예외를 내보내지 않는다. 여기 오는 것은 부르는 일 자체가 실패한 경우다.
            WriteFailure(output, "self check call failed: " + exception);
        }
    }

    private static void WriteFailure(string output, string reason)
    {
        try
        {
            File.WriteAllText(output, "status=hook-failed boards=0 same=0 problems=1\n" + reason + "\n", new UTF8Encoding(false));
        }
        catch (Exception)
        {
            // 적지 못하면 기다리는 쪽이 시간 초과로 안다.
        }
    }

    private static string Argument(string name)
    {
        string[] arguments = Environment.GetCommandLineArgs();
        for (int index = 0; index + 1 < arguments.Length; index++)
            if (string.Equals(arguments[index], name, StringComparison.OrdinalIgnoreCase))
                return arguments[index + 1];
        return null;
    }
}
