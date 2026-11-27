using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>
    /// 1장 보스 확성기(음파 발동 물체)의 클립을 스피커 FBX 테이크에서 다시 복사하고 확성기 프리팹을 만드는 도구입니다(1장 보스 설계 §7 SW16, 계획 §4.1 SP-a, 2026-11-21).
    /// 확성기는 보스의 무기가 아니라 따로 서는 필드 물체라(사용자 "무기로 추가했던 거 무기 아님"), 클립은 스피커 FBX 루트 기준 경로와 원래 시각 그대로입니다.
    /// </summary>
    /// <remarks>
    /// <para>예전 판(보스 무기 연결)이 스피커 클립 경로를 보스 Animator 기준(<c>Stage1_StandSpeaker/…</c>)으로 옮기고 공격 클립을 1.125초 뒤로 밀었습니다.
    /// 이 메뉴는 같은 <c>.anim</c>을 FBX 테이크로 덮어써(GUID 유지) 경로와 키프레임을 되돌립니다(사용자 "보스 공격 모션에 맞춘다고 미룬 속도도 롤백").
    /// 공격 클립의 쏘는 순간 표식은 이미 있으면 그 시각을 지키므로, 예전 판의 밀린 표식(1.875초)이 남은 클립이면 손으로 옮겨야 합니다.</para>
    /// <para>이벤트: 공격 클립만 시작·쏘는 순간·끝 셋을 찍습니다. 쏘는 순간(클립 표식)이 음파의 맞는 순간입니다(설계 Q-SP2 — 보스 본체는 음파 때 공격 동작이 없음).
    /// Idle은 반복하고 이벤트가 없습니다. 나옴·피격은 이벤트가 없습니다. 쏘는 순간은 클립에 <c>ClipEvent</c>가 이미 있으면 그 시각을 지키고(애니메이션 창에서 옮긴 값),
    /// 없을 때만 <see cref="AttackFireSeconds"/>를 씁니다(묶음 끝 검토 L3). 시작·끝 표식은 늘 다시 찍습니다.</para>
    /// <para>확성기 프리팹(<see cref="PrefabPath"/>)은 처음 한 번만 만들고, 있으면 건드리지 않습니다(프리팹에서 고친 값 보존).
    /// 스피커 FBX 인스턴스가 루트이고(클립이 <c>StandSpeaker_Rig</c> 아래만 움직여 루트 자리·방향은 코드가 정함), 모든 오브젝트 레이어는 Entity(6), 크기는 1입니다
    /// (보스 안에서 쓰던 월드 크기와 같음 — 보스 루트 2 × 스피커 0.5, 설계 P4). 충돌체는 붙이지 않습니다(포인터에 안 잡힘, 설계 P5).
    /// FBX가 붙인 Animator는 그대로 둡니다(컨트롤러 없음, 재생은 코드). 값 표 연결은 SP-b입니다.</para>
    /// </remarks>
    internal static class Stage1BossSpeakerSetup
    {
        private const string FbxPath = "Assets/ProjectL/Resources/Characters/New/Enemy/Stage2Boss/Stage1_StandSpeaker.fbx";
        private const string OutputFolder = "Assets/ProjectL/Prefabs/Characters/New/Enemy/Stage1Boss/Animation";
        private const string IdleTake = "StandSpeaker_Idle_Groove";
        private const string AttackTake = "StandSpeaker_Attack_SonicBlast";
        private const string HitTake = "StandSpeaker_Hit_Startled";
        private const string SpawnTake = "StandSpeaker_Spawn_FromGround";
        private const string PrefabPath = "Assets/ProjectL/Prefabs/Characters/New/Enemy/Stage1Boss/Stage1BossSpeaker.prefab";
        // 보스와 같은 레이어(Entity)입니다. 낮·밤 카메라가 그리는 레이어입니다.
        private const int EntityLayer = 6;

        // CombatAnimationEvents의 이벤트 함수 이름입니다(원본은 그 클래스, CharacterClipCopier와 같음).
        private const string ClipStart = "ClipStart";
        private const string ClipEvent = "ClipEvent";
        private const string ClipEnd = "ClipEnd";
        // 스피커 공격 클립이 뒤로 젖혔다가 앞으로 꺾이는(음파를 쏘는) 순간의 처음 값입니다. Yaw·Pitch 곡선이 0.708~0.792초에 뒤집히는 가운데(24fps 18프레임).
        // 공격 클립에 ClipEvent가 이미 있으면 그 시각을 지킵니다(사람이 옮긴 값을 다시 돌려도 덮지 않음, 묶음 끝 검토 L3). 쏘는 순간의 원본은 클립 표식입니다.
        private const float AttackFireSeconds = 0.75f;

        [MenuItem("ProjectL/Animation/1장 보스 확성기 준비 (클립 다시 복사·이벤트·프리팹)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("[Stage1BossSpeakerSetup] 에셋 작업은 편집 모드에서 실행합니다.");
            Dictionary<string, AnimationClip> takes = LoadTakes();

            AnimationClip idle = Copy(takes, IdleTake);
            SetLoop(idle, true);
            SetEvents(idle, Array.Empty<AnimationEvent>());

            // 다시 복사하면 클립을 덮어쓰므로 그 전에 지금 찍힌 쏘는 순간을 읽습니다.
            float fireSeconds = ExistingEventTime($"{OutputFolder}/{AttackTake}.anim", ClipEvent) ?? AttackFireSeconds;
            AnimationClip attack = Copy(takes, AttackTake);
            SetLoop(attack, false);
            if (attack.length < fireSeconds)
                throw new InvalidOperationException(
                    $"[Stage1BossSpeakerSetup] 공격 클립({attack.length:0.###}초)이 쏘는 순간({fireSeconds:0.###}초)보다 짧습니다.");
            SetEvents(attack, new[]
            {
                new AnimationEvent { functionName = ClipStart, time = 0f },
                new AnimationEvent { functionName = ClipEvent, time = fireSeconds },
                new AnimationEvent { functionName = ClipEnd, time = attack.length },
            });

            AnimationClip hit = Copy(takes, HitTake);
            SetLoop(hit, false);
            SetEvents(hit, Array.Empty<AnimationEvent>());

            AnimationClip spawn = Copy(takes, SpawnTake);
            SetLoop(spawn, false);
            SetEvents(spawn, Array.Empty<AnimationEvent>());

            bool createdPrefab = EnsurePrefab();

            AssetDatabase.SaveAssets();
            Debug.Log($"[Stage1BossSpeakerSetup] 완료. 스피커 FBX 테이크 넷을 원래 경로·시각으로 다시 복사했습니다({OutputFolder}). "
                + $"길이 — Idle {idle.length:0.###}초(반복), 공격 {attack.length:0.###}초(쏘는 순간 {fireSeconds:0.###}초), "
                + $"피격 {hit.length:0.###}초, 나옴 {spawn.length:0.###}초. "
                + (createdPrefab ? $"확성기 프리팹을 만들었습니다: {PrefabPath}" : $"확성기 프리팹은 이미 있어 그대로 두었습니다: {PrefabPath}"));
        }

        // 처음 한 번만 만듭니다. 만들었으면 true입니다.
        private static bool EnsurePrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                return false;
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath)
                ?? throw new InvalidOperationException($"[Stage1BossSpeakerSetup] 스피커 FBX 모델을 읽지 못했습니다: {FbxPath}");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                root.name = System.IO.Path.GetFileNameWithoutExtension(PrefabPath);
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = EntityLayer;
                if (root.GetComponentsInChildren<Collider>(true).Length > 0)
                    Debug.LogWarning($"[Stage1BossSpeakerSetup] 스피커 FBX에 충돌체가 있습니다. 확성기는 포인터에 잡히지 않아야 하므로 프리팹에서 지우세요: {PrefabPath}");
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success)
                    throw new InvalidOperationException($"[Stage1BossSpeakerSetup] 프리팹 저장 실패: {PrefabPath}");
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Dictionary<string, AnimationClip> LoadTakes()
        {
            var takes = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    takes[clip.name] = clip;
            }
            if (takes.Count == 0)
                throw new InvalidOperationException($"[Stage1BossSpeakerSetup] FBX에서 테이크를 찾지 못했습니다: {FbxPath}");
            return takes;
        }

        // 같은 이름의 .anim을 덮어써 GUID를 유지합니다(CharacterClipCopier). 이벤트는 부르는 쪽이 늘 다시 넣습니다.
        private static AnimationClip Copy(Dictionary<string, AnimationClip> takes, string take)
        {
            if (!takes.TryGetValue(take, out AnimationClip source))
                throw new InvalidOperationException(
                    $"[Stage1BossSpeakerSetup] FBX에 테이크 '{take}'가 없습니다: {FbxPath} (있는 것: {string.Join(", ", takes.Keys)})");
            return CharacterClipCopier.Copy(source, OutputFolder, out _, addDefaultEvents: false, clipName: take);
        }

        // 이미 있는 클립의 그 함수 이름 표식 시각입니다. 클립이나 표식이 없으면 null입니다.
        private static float? ExistingEventTime(string path, string function)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
                return null;
            foreach (AnimationEvent item in AnimationUtility.GetAnimationEvents(clip))
            {
                if (item.functionName == function)
                    return item.time;
            }
            return null;
        }

        private static void SetEvents(AnimationClip clip, AnimationEvent[] events)
        {
            AnimationUtility.SetAnimationEvents(clip, events);
            EditorUtility.SetDirty(clip);
        }

        private static void SetLoop(AnimationClip clip, bool loop)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime == loop)
                return;
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }
    }
}
