using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>
    /// 선택한 전투 클립 묶음 SO(<c>CombatUnitAnimationSO</c>)의 동작 단계마다 몸·탑승물·부속 클립이 같은 곡선을 움직이면 그 겹침을 정리합니다.
    /// 부트 DB 검사(<c>CombatUnitAnimationRules.RequireCompanionClips</c>)는 탑승물·부속이 몸·다른 부속과 다른 곡선만 움직이기를 요구합니다.
    /// FBX에서 클립을 다시 복사하면 몸 클립에 말·올가미 뼈의 고정 곡선까지 함께 들어와 이 검사가 실패합니다(2026-11-23 카우보이 <c>CowBoy_Attack</c>).
    /// </summary>
    /// <remarks>
    /// <para>정리 규칙은 <see cref="CharacterAnimationParts.Separate"/> 하나를 그대로 씁니다. 움직이는 쪽이 곡선을 가지고, 둘 다 고정이면 몸 클립이 가집니다.
    /// 서로 다른 동작이 같은 곡선을 움직이면 그 단계는 바꾸지 않고 예외로 멈춥니다(실제 동작을 잃지 않게).</para>
    /// <para>묶음 SO 형식은 이 어셈블리가 참조하지 않으므로 직렬화 필드 이름(<c>body</c>·<c>mount</c>·<c>companions</c>)으로 단계를 찾습니다.
    /// 공격·피격의 앞·본·뒤 단계와 특수 공격·패턴 동작 줄 안의 단계를 모두 봅니다. 겹침이 없는 단계는 건드리지 않습니다.</para>
    /// </remarks>
    internal static class CombatClipStageCurveSeparation
    {
        private const string MenuPath = "ProjectL/Animation/선택한 전투 클립 묶음 몸·부속 곡선 겹침 정리";
        private const string BodyField = "body";
        private const string MountField = "mount";
        private const string CompanionsField = "companions";
        private const string Tag = "[CombatClipStageCurveSeparation]";

        [MenuItem(MenuPath)]
        private static void Run()
        {
            int stages = 0;
            int separated = 0;
            try
            {
                foreach (Object selected in Selection.objects)
                {
                    if (!(selected is ScriptableObject bundle))
                        continue;
                    foreach ((string path, AnimationClip body, List<AnimationClip> parts) in StagesOf(bundle))
                    {
                        stages++;
                        int shared = CountSharedBindings(body, parts);
                        if (shared == 0)
                            continue;

                        var clips = new List<Object> { body };
                        clips.AddRange(parts);
                        Undo.RegisterCompleteObjectUndo(clips.ToArray(), "전투 클립 곡선 겹침 정리");
                        // 서로 다른 동작이 같은 곡선을 움직이면 여기서 예외가 나고, 이 단계의 클립은 바뀌지 않습니다.
                        CharacterAnimationParts.Separate(body, parts);
                        separated++;

                        int left = CountSharedBindings(body, parts);
                        if (left > 0)
                            Debug.LogError($"{Tag} 정리 뒤에도 곡선 {left}개가 겹칩니다: {bundle.name}.{path}, 몸 {body.name}");
                        else
                            Debug.Log($"{Tag} {bundle.name}.{path}: 겹친 곡선 {shared}개 정리(몸 {body.name}, 함께 쓰는 클립 {string.Join(", ", NamesOf(parts))}).");
                    }
                }
            }
            finally
            {
                // 뒤 단계에서 예외가 나도 앞에서 정리한 클립은 저장합니다.
                if (separated > 0)
                    AssetDatabase.SaveAssets();
            }

            if (stages == 0)
                Debug.LogWarning($"{Tag} 선택한 에셋에서 동작 단계(몸·탑승물·부속)를 찾지 못했습니다. 전투 클립 묶음 SO를 선택하고 다시 실행하세요.");
            else if (separated == 0)
                Debug.Log($"{Tag} 단계 {stages}개를 봤고 겹친 곡선이 없습니다.");
        }

        [MenuItem(MenuPath, true)]
        private static bool CanRun()
        {
            foreach (Object selected in Selection.objects)
                if (selected is ScriptableObject)
                    return true;
            return false;
        }

        // 몸 클립이 있고 탑승물이나 부속이 하나 이상 있는 단계만 돌려줍니다. 경로는 로그에 쓰는 직렬화 경로입니다.
        private static IEnumerable<(string Path, AnimationClip Body, List<AnimationClip> Parts)> StagesOf(ScriptableObject bundle)
        {
            var serialized = new SerializedObject(bundle);
            SerializedProperty property = serialized.GetIterator();
            bool enterChildren = true;
            while (property.Next(enterChildren))
            {
                enterChildren = property.propertyType != SerializedPropertyType.String;
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.name != BodyField)
                    continue;
                if (!(property.objectReferenceValue is AnimationClip body))
                    continue;

                string stagePath = property.propertyPath.Substring(0, property.propertyPath.Length - BodyField.Length);
                SerializedProperty mount = serialized.FindProperty(stagePath + MountField);
                SerializedProperty companions = serialized.FindProperty(stagePath + CompanionsField);
                if (mount == null || companions == null || !companions.isArray)
                    continue;

                var parts = new List<AnimationClip>();
                if (mount.objectReferenceValue is AnimationClip mountClip)
                    parts.Add(mountClip);
                for (int i = 0; i < companions.arraySize; i++)
                    if (companions.GetArrayElementAtIndex(i).objectReferenceValue is AnimationClip companion)
                        parts.Add(companion);
                if (parts.Count > 0)
                    yield return (stagePath.TrimEnd('.'), body, parts);
            }
        }

        // 단계 안에서 둘 이상의 클립이 움직이는 곡선 수입니다. 판정 단위는 부트 검사와 같은 곡선 바인딩입니다.
        private static int CountSharedBindings(AnimationClip body, List<AnimationClip> parts)
        {
            var owners = new Dictionary<EditorCurveBinding, int>();
            AddBindings(owners, body);
            foreach (AnimationClip part in parts)
                AddBindings(owners, part);
            int shared = 0;
            foreach (int count in owners.Values)
                if (count > 1)
                    shared++;
            return shared;
        }

        private static void AddBindings(Dictionary<EditorCurveBinding, int> owners, AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                owners[binding] = owners.TryGetValue(binding, out int count) ? count + 1 : 1;
        }

        private static IEnumerable<string> NamesOf(List<AnimationClip> clips)
        {
            foreach (AnimationClip clip in clips)
                yield return clip.name;
        }
    }
}
