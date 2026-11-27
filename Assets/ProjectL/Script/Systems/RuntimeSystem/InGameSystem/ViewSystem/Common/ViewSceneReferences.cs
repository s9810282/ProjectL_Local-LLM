using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common
{
    /// <summary>씬 바인딩에서 해당 씬에 속한 참조만 찾습니다.</summary>
    internal static class ViewSceneReferences
    {
        internal static T RequireSingle<T>(Scene scene, FindObjectsInactive inactive = FindObjectsInactive.Exclude)
            where T : Component
        {
            T found = null;
            foreach (T candidate in UnityEngine.Object.FindObjectsByType<T>(inactive, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != scene) continue;
                if (found != null)
                    throw new InvalidOperationException($"[{scene.name}] {typeof(T).Name}가 둘 이상 연결되어 있습니다.");
                found = candidate;
            }
            if (found == null)
                throw new InvalidOperationException($"[{scene.name}] {typeof(T).Name}가 필요합니다.");
            return found;
        }
    }
}
