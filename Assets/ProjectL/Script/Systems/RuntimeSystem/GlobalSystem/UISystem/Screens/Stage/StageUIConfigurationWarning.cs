using System.Collections.Generic;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>스테이지 선택에서 개별 기능을 사용할 수 없는 구성과 수정 위치를 Console에 표시합니다.</summary>
    internal static class StageUIConfigurationWarning
    {
        internal static void Report(Component context, string feature, string fix)
        {
            var path = new Stack<string>();
            for (Transform current = context.transform; current != null; current = current.parent)
                path.Push(current.name);

            Debug.LogWarning($"[StageSelect] {feature} 사용 불가. " +
                $"Hierarchy: {string.Join(" > ", path)} / {context.GetType().Name}\n{fix}", context);
        }
    }
}
