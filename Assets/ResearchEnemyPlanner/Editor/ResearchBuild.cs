using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 연구 저장소 전용: 열려 있는 에디터에서 개발 빌드(플레이어)를 만든다(병렬 설계 §26).
/// 자동 재생 트리거 내용이 <c>build</c>이면 <see cref="ResearchAutoPlay"/>가 부른다.
/// 출력은 저장소 밖 임시 폴더(<c>%TEMP%/ProjectL_ResearchBuild</c>)다.
/// <para>
/// 실행 인자(2026-12-06, IL2CPP·배포 설계 §19): <c>-researchRelease</c>가 있으면 개발 빌드가 아닌 출시 조건으로 만든다
/// (게임의 개발 진입이 빠지므로 자동 재생은 전투에 닿지 못한다. 계획 DLL의 자체 점검용이다).
/// <c>-researchStripping project|minimal|low|medium|high</c>는 IL2CPP 빌드의 코드 걷기 수준이다(없으면 전처럼 minimal,
/// project는 프로젝트 설정 그대로).
/// <c>-researchBoot scene</c>(2026-12-06, 같은 설계 §22)은 이 PC의 Play From Boot 설정을 빌드에 굽지 않는다. Boot 씬에 저장된 값
/// 그대로(로비 시작) 빌드한다. 사람이 실제 플레이처럼 돌려 볼 빌드에 쓴다. 출시 조건 빌드에는 개발 진입이 없으므로, 이 인자 없이
/// "전투로 바로" 설정을 구우면 게임이 시작 직후 오류로 멈춘다.
/// </para>
/// <para>
/// <c>-researchLlmLibrary cublas</c>(2026-12-11, LLMTest/docs/2026-12-11-tac-llm-build-measure.md T1)는 LLM for Unity 패키지가
/// 측정에 쓴 cuBLAS 라이브러리를 빌드에 싣게 한다(패키지의 기본은 cuBLAS를 빼고 tinyBLAS를 싣는다). 이 빌드 동안 메모리의 스위치만
/// 켜고 되돌린다(PC에 남는 설정은 바꾸지 않는다). 패키지가 없으면 빌드를 멈춘다.
/// </para>
/// </summary>
internal static class ResearchBuild
{
    /// <summary>이 빌드가 도는 동안만 true. 아래 씬 처리기가 다른 빌드·재생에는 손대지 않게 한다.</summary>
    internal static bool Active;

    /// <summary>이 빌드에 이 PC의 Play From Boot 설정을 구울지. 실행 인자 <c>-researchBoot scene</c>이면 false다(Boot 씬 그대로).</summary>
    internal static bool ApplyBootOverrides = true;

    internal static string OutputFolder => Path.Combine(Path.GetTempPath(), "ProjectL_ResearchBuild");
    internal static string OutputPath => Path.Combine(OutputFolder, "ProjectL_Research.exe");

    internal static string Run()
    {
        var text = new StringBuilder();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            return "status=wrong-target target=" + EditorUserBuildSettings.activeBuildTarget;
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            // 개발 빌드: 개발 진입(전투로 바로)과 계획 AI 진단 줄이 들어간다. -researchRelease면 출시 조건이다.
            options = HasArgument("-researchRelease") ? BuildOptions.None : BuildOptions.Development
        };
        // 실행 인자 -researchBackend il2cpp가 있으면 이 빌드 동안만 스크립팅 뒷단을 IL2CPP로 바꾸고, 끝나면 되돌린다
        // (할당 줄이기 설계 Q-AR1 B: 같은 코드를 IL2CPP로 빌드해 계획 시간을 재는 측정). 인자가 없으면 프로젝트 설정 그대로다.
        // 코드 걷기(스트리핑)는 가장 약한 단계로 둔다: 자동 재생이 게임의 비공개 멤버를 이름으로 찾는다.
        var standalone = NamedBuildTarget.Standalone;
        var previousBackend = PlayerSettings.GetScriptingBackend(standalone);
        var previousStripping = PlayerSettings.GetManagedStrippingLevel(standalone);
        bool il2cpp = WantsIl2Cpp();
        var projectStripping = previousStripping;
        if (il2cpp)
        {
            PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.IL2CPP);
            // 뒷단을 IL2CPP로 바꾼 뒤에 읽은 값이 "이 프로젝트를 IL2CPP로 빌드할 때의 수준"이다(설정에 값이 없으면 Unity의 기본값).
            projectStripping = PlayerSettings.GetManagedStrippingLevel(standalone);
            PlayerSettings.SetManagedStrippingLevel(standalone, WantedStripping(projectStripping));
        }
        var usedBackend = PlayerSettings.GetScriptingBackend(standalone);
        var usedStripping = PlayerSettings.GetManagedStrippingLevel(standalone);
        ApplyBootOverrides = !string.Equals(ArgumentValue("-researchBoot"), "scene", StringComparison.OrdinalIgnoreCase);
        string llmLibrary = ArgumentValue("-researchLlmLibrary");
        Active = true;
        BuildReport report;
        string llmRestored = null;
        try
        {
            if (llmLibrary != null) ResearchBuildLlmLibrary.Choose(llmLibrary);
            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            Active = false;
            if (il2cpp)
            {
                PlayerSettings.SetScriptingBackend(standalone, previousBackend);
                PlayerSettings.SetManagedStrippingLevel(standalone, previousStripping);
            }
            // 스크립팅 뒷단을 되돌린 뒤에 한다(안에서 에셋을 다시 훑는다).
            llmRestored = ResearchBuildLlmLibrary.Restore();
        }
        var summary = report.summary;
        text.AppendLine($"status={(summary.result == BuildResult.Succeeded ? "ok" : "build-" + summary.result)} errors={summary.totalErrors} seconds={summary.totalTime.TotalSeconds:F0}");
        text.AppendLine("output=" + OutputPath);
        text.AppendLine("backend=" + usedBackend);
        text.AppendLine("development=" + ((options.options & BuildOptions.Development) != 0) + " stripping=" + usedStripping + " projectStripping=" + projectStripping +
                        " boot=" + (ApplyBootOverrides ? "playFromBoot" : "scene"));
        text.AppendLine("llm library=" + (llmLibrary ?? "package default") + " restored=" + llmRestored +
                        " decisionModel=" + ResearchBuildLlmLibrary.DecisionModel() +
                        " inBuild=" + ResearchBuildLlmLibrary.Shipped(OutputFolder));
        int shown = 0;
        foreach (var step in report.steps)
            foreach (var message in step.messages)
                if (message.type == LogType.Error && shown++ < 10)
                    text.AppendLine("error: " + message.content.Split('\n')[0]);
        string result = text.ToString();
        // 배치 모드(-executeMethod)에서는 결과를 돌려받는 쪽이 없으므로 로그에 남긴다.
        Debug.Log("[ResearchBuild] " + result.Replace("\n", " | "));
        return result;
    }

    private static string ArgumentValue(string name)
    {
        var arguments = Environment.GetCommandLineArgs();
        for (int index = 0; index + 1 < arguments.Length; index++)
            if (string.Equals(arguments[index], name, StringComparison.OrdinalIgnoreCase))
                return arguments[index + 1];
        return null;
    }

    private static bool HasArgument(string name)
    {
        foreach (string argument in Environment.GetCommandLineArgs())
            if (string.Equals(argument, name, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>-researchStripping의 값. 없거나 모르는 값이면 가장 약한 단계다(자동 재생이 게임의 비공개 멤버를 이름으로 찾는다).</summary>
    private static ManagedStrippingLevel WantedStripping(ManagedStrippingLevel project)
    {
        var arguments = Environment.GetCommandLineArgs();
        for (int index = 0; index + 1 < arguments.Length; index++)
        {
            if (!string.Equals(arguments[index], "-researchStripping", StringComparison.OrdinalIgnoreCase)) continue;
            switch (arguments[index + 1].ToLowerInvariant())
            {
                case "project": return project;
                case "low": return ManagedStrippingLevel.Low;
                case "medium": return ManagedStrippingLevel.Medium;
                case "high": return ManagedStrippingLevel.High;
            }
        }
        return ManagedStrippingLevel.Minimal;
    }

    private static bool WantsIl2Cpp()
    {
        var arguments = Environment.GetCommandLineArgs();
        for (int index = 0; index + 1 < arguments.Length; index++)
            if (string.Equals(arguments[index], "-researchBackend", StringComparison.OrdinalIgnoreCase))
                return string.Equals(arguments[index + 1], "il2cpp", StringComparison.OrdinalIgnoreCase);
        return false;
    }
}

/// <summary>
/// 연구용 빌드가 LLM for Unity 패키지(ai.undream.llm)의 네이티브 라이브러리를 다루는 자리(2026-12-11).
/// 패키지를 참조하지 않고 이름으로 찾는다: 패키지가 없는 저장소도 그대로 컴파일되고, 없으면 아무 일도 하지 않는다.
/// <para>
/// 패키지는 빌드하는 동안 싣지 않을 파일을 <c>Assets/StreamingAssets/LlamaLib-…</c>에서 저장소 루트의 <c>LLMUnityBuild/</c>로 옮겼다가,
/// 에디터의 다음 프레임에 되돌린다. 배치 빌드(<c>-quit</c>)는 그 프레임이 오기 전에 꺼질 수 있어, 빌드가 끝나면 여기서 바로 되돌린다.
/// 되돌리지 않은 채 에디터를 켜면 패키지가 "이미 받았다"는 표시를 찾지 못해 1.8GB를 다시 풀거나 받을 수 있다.
/// </para>
/// </summary>
internal static class ResearchBuildLlmLibrary
{
    private const string RuntimeAssembly = "undream.llmunity.Runtime";
    private const string TuningAsset = "Assets/ProjectL/DataBaseSO/InGameGroup/EnemyAi/Item/EnemyAiTuning_Default.asset";

    private static FieldInfo _switch;
    private static bool _previous;

    /// <summary>이 빌드에 실을 GPU 라이브러리를 고른다(cublas · tinyblas). 패키지의 스위치를 메모리에서만 바꾼다.</summary>
    internal static void Choose(string library)
    {
        bool cublas = string.Equals(library, "cublas", StringComparison.OrdinalIgnoreCase);
        if (!cublas && !string.Equals(library, "tinyblas", StringComparison.OrdinalIgnoreCase))
            throw new BuildFailedException("[ResearchBuild] -researchLlmLibrary는 cublas · tinyblas 가운데 하나다: " + library);
        var field = Type.GetType("LLMUnity.LLMUnitySetup, " + RuntimeAssembly)?.GetField("CUBLAS", BindingFlags.Static | BindingFlags.Public);
        if (field == null || field.FieldType != typeof(bool))
            throw new BuildFailedException("[ResearchBuild] LLM for Unity 패키지의 스위치(LLMUnitySetup.CUBLAS)를 찾지 못했습니다.");
        _previous = (bool)field.GetValue(null);
        _switch = field;
        field.SetValue(null, cublas);
    }

    /// <summary>스위치를 되돌리고, 패키지가 옮겨 둔 라이브러리 파일을 제자리로 돌려놓는다. 무엇을 했는지 한 낱말로 돌려준다.</summary>
    internal static string Restore()
    {
        if (_switch != null)
        {
            _switch.SetValue(null, _previous);
            _switch = null;
        }
        try
        {
            var reset = Type.GetType("LLMUnity.LLMBuilder, " + RuntimeAssembly)?.GetMethod("Reset", BindingFlags.Static | BindingFlags.Public);
            if (reset == null) return "no-package";
            reset.Invoke(null, null);
            return "ok";
        }
        catch (Exception exception)
        {
            var cause = exception.InnerException ?? exception;
            Debug.LogError("[ResearchBuild] LLM 라이브러리를 제자리로 돌려놓지 못했습니다: " + cause);
            return "failed";
        }
    }

    /// <summary>빌드에 구워지는 적 AI 종류의 값(조정 에셋. 읽기만 한다).</summary>
    internal static string DecisionModel()
    {
        var tuning = AssetDatabase.LoadMainAssetAtPath(TuningAsset);
        var model = tuning == null ? null : new SerializedObject(tuning).FindProperty("decisionModel");
        return model == null ? "?" : model.intValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>빌드 폴더에 실린 LlamaLib DLL의 이름들.</summary>
    internal static string Shipped(string folder)
    {
        if (!Directory.Exists(folder)) return "none";
        var names = Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories).Select(Path.GetFileName)
            .Where(n => n.StartsWith("llamalib_", StringComparison.OrdinalIgnoreCase) || n.StartsWith("cu", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.Ordinal).ToArray();
        return names.Length == 0 ? "none" : string.Join(",", names);
    }
}

/// <summary>
/// 연구용 빌드에서만: 빌드되는 Boot 씬의 GameBootstrap에 이 PC의 "Play From Boot 설정"을 적용한다
/// (에디터 재생이 쓰는 것과 같은 함수 <c>ApplyEditorOverrides</c>). 씬 에셋 파일은 바뀌지 않는다.
/// 빌드에서는 에디터 덮어쓰기가 없어 Boot 씬에 저장된 값으로 시작하므로, 전투로 바로 들어가려면 이것이 필요하다.
/// </summary>
internal sealed class ResearchBuildSceneProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (!ResearchBuild.Active || report == null) return;
        // -researchBoot scene: Boot 씬에 저장된 값 그대로 둔다(로비 시작).
        if (!ResearchBuild.ApplyBootOverrides) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour.GetType().Name != "GameBootstrap") continue;
                var apply = behaviour.GetType().GetMethod("ApplyEditorOverrides", BindingFlags.Instance | BindingFlags.NonPublic);
                if (apply == null) throw new BuildFailedException("[ResearchBuild] GameBootstrap.ApplyEditorOverrides를 찾지 못했습니다.");
                apply.Invoke(behaviour, null);
                Debug.Log("[ResearchBuild] Boot 씬의 GameBootstrap에 Play From Boot 설정을 적용했습니다(빌드 안에서만).");
            }
    }
}
