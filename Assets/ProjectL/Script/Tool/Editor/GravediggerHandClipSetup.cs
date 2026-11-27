using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>
    /// 묘지기(Gravedigger, 레베카)의 공격 클립을 새 FBX(<c>0b71bf3d8</c>) 시간 축으로 맞추는 도구입니다(쓸기 방향 공격 설계 2판 §9.3·§9.4, 2026-11-22).
    /// <list type="number">
    /// <item>손 클립 넷(<c>Gravedigger_Attack_Hand_Left/Right</c>·<c>Gravedigger_Idle_Hand_Hidden</c>·<c>Gravedigger_Hand_Hidden</c>)을 손 전용으로: 손 리그(<see cref="HandRigName"/>) 밖 곡선은
    /// 모두 고정값(Blender가 구운 기본 자세)이라 지웁니다. 그대로 두면 부속으로 얹을 때 본체와 같은 곡선을 덮어쓰고(부속 규칙 위반), Idle 레이어(가중치 1)로 얹으면
    /// 몸 Idle을 기본 자세로 굳힙니다. 이벤트는 비웁니다(부속은 이벤트 없음). <c>Gravedigger_Hand_Hidden</c>은 숨김 Idle의 반복 없는 사본이고, 피격·뒤 단계에
    /// 부속으로 얹어 손을 숨깁니다(사용자 "공격 시를 제외하고는 Idle 처럼 Hand가 숨겨져있어야함", 설계 §9.8).</item>
    /// <item>본체 <c>Gravedigger_Attack</c>·<c>Gravedigger_Recovery</c>를 새 FBX 테이크에서 다시 복사합니다(같은 <c>.anim</c>을 덮어써 GUID·참조 유지).
    /// 새 FBX의 Attack은 손 클립과 같은 44프레임이라 부속(손)과 같은 시각으로 끝까지 돕니다(사용자 "새 FBX로 다시 복사"). 옛 판은 11-16 FBX의 24fps였습니다.
    /// 두 클립의 손 리그 곡선(고정값)은 손 부속이 맡으므로 지웁니다. Recovery 테이크는 손을 기본 자세·크기 1로 구워 두어, 남기면 공격 뒤 0.75초 동안 큰 손이 보입니다.
    /// 이벤트는 Attack = 시작·손 부르는 순간(<see cref="AttackEventSeconds"/>)·끝, Recovery = 시작·끝(뒤 단계)입니다.</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>지우기 전에 지울 곡선이 정말 움직이지 않는지 보고, FBX 본체 테이크의 몸이 움직이는지도 봅니다. 하나라도 어긋나면 아무 클립도 바꾸지 않고 멈춥니다.</para>
    /// <para>다시 돌려도 됩니다. 본체 클립은 FBX에 테이크가 있으면 늘 그 테이크로 덮어쓰므로 이벤트 시각을 바꾸려면 상수를 고치고 다시 돌립니다(Animation 창에서 고친 값은 덮어써짐).
    /// 테이크가 없으면(민형님 <c>30fb098ec</c> FBX는 Recovery·손 둘만 남김) 지금 <c>.anim</c>을 그대로 두고 손 곡선 지우기·이벤트·반복만 맞춥니다.</para>
    /// <para>피격(<c>Gravedigger_Hit</c>)·몸 Idle(<c>Gravedigger_Idle</c>)은 다시 복사하지 않습니다(이번 범위 밖, 옛 24fps 판 그대로).</para>
    /// </remarks>
    internal static class GravediggerHandClipSetup
    {
        private const string Folder = "Assets/ProjectL/Prefabs/Characters/New/Playerable/Gravedigger/Animation";
        private const string FbxPath = "Assets/ProjectL/Resources/Characters/New/Playerable/Gravedigger/Gravedigger.fbx";
        private const string HandRigName = "Hand_IK_Rig";
        private const string AttackTake = "Gravedigger_Attack";
        private const string RecoveryTake = "Gravedigger_Recovery";
        // 본체 클립 이벤트(ClipEvent)입니다. 손 클립에서 손이 나타나기 시작하는 22프레임(30fps) = "본체가 손을 부르는 순간"입니다(2026-11-22 사용자 "값만 맞추기").
        // 죽음의 손의 피격은 이 이벤트가 아니라 밀림 시작(클립 묶음 motionStartDelay, 지금 −1.1 = 휘두름 시작 33프레임)이 정합니다. 바꾸려면 이 값을 고치고 다시 돌립니다.
        private const float AttackEventSeconds = 22f / 30f;
        private const float Tolerance = 0.0001f;
        // CombatAnimationEvents의 이벤트 함수 이름입니다(원본은 그 클래스, CharacterClipCopier와 같은 값).
        private const string ClipStart = "ClipStart";
        private const string ClipEvent = "ClipEvent";
        private const string ClipEnd = "ClipEnd";

        // (클립 이름, 반복) — 공격 손 둘은 공격 본 단계 부속, 숨김 Idle은 컨트롤러 레이어, 손 숨김은 피격·뒤 단계 부속입니다(부속은 반복 금지).
        private static readonly (string Name, bool Loop)[] HandClips =
        {
            ("Gravedigger_Attack_Hand_Left", false),
            ("Gravedigger_Attack_Hand_Right", false),
            ("Gravedigger_Idle_Hand_Hidden", true),
            ("Gravedigger_Hand_Hidden", false),
        };

        [MenuItem("ProjectL/Animation/묘지기 공격 클립 새 FBX로 맞추기 (손 정리 + Attack·Recovery 복사)")]
        private static void Run()
        {
            // 1) 모두 검사합니다. 여기서 실패하면 아무 클립도 바꾸지 않습니다.
            var handPlans = new List<(AnimationClip Clip, EditorCurveBinding[] Removed, bool Loop)>();
            foreach ((string name, bool loop) in HandClips)
            {
                AnimationClip clip = LoadClip($"{Folder}/{name}.anim");
                handPlans.Add((clip, StaticCurvesOutsideHand(clip), loop));
            }
            // FBX에 테이크가 없으면 지금 .anim을 그대로 정리합니다(민형님 30fb098ec FBX는 Recovery·손 둘만 남김, 설계 §9.8).
            AnimationClip attackTake = TryFindTake(AttackTake);
            AnimationClip recoveryTake = TryFindTake(RecoveryTake);
            AnimationClip attackSource = attackTake ?? LoadClip($"{Folder}/{AttackTake}.anim");
            AnimationClip recoverySource = recoveryTake ?? LoadClip($"{Folder}/{RecoveryTake}.anim");
            RequireBodyMotion(attackSource);
            RequireStaticHand(attackSource);
            RequireBodyMotion(recoverySource);
            RequireStaticHand(recoverySource);
            if (AttackEventSeconds <= 0f || AttackEventSeconds >= attackSource.length)
                throw new InvalidOperationException($"[GravediggerHandClipSetup] 클립 이벤트({AttackEventSeconds}초)가 Attack 길이({attackSource.length}초) 안이 아닙니다.");

            // 2) 손 클립 셋을 손 전용으로 만듭니다.
            foreach ((AnimationClip clip, EditorCurveBinding[] removed, bool loop) in handPlans)
            {
                AnimationUtility.SetEditorCurves(clip, removed, new AnimationCurve[removed.Length]);
                AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
                SetLoop(clip, loop);
                EditorUtility.SetDirty(clip);
                Debug.Log($"[GravediggerHandClipSetup] {clip.name}: 손 리그 밖 곡선 {removed.Length}개 지움, 곡선 {AnimationUtility.GetCurveBindings(clip).Length}개 남김, "
                    + $"이벤트 비움, 반복 {(loop ? "켬" : "끔")}.");
            }

            // 3) 본체 Attack·Recovery를 FBX 테이크로 덮어씁니다(GUID 유지). 테이크가 없으면 지금 .anim을 그대로 둡니다.
            AnimationClip attack = attackTake != null
                ? CharacterClipCopier.Copy(attackTake, Folder, out _, addDefaultEvents: false, clipName: AttackTake)
                : attackSource;
            EditorCurveBinding[] attackHand = HandCurvesOf(attack);
            AnimationUtility.SetEditorCurves(attack, attackHand, new AnimationCurve[attackHand.Length]);
            SetLoop(attack, false);
            AnimationUtility.SetAnimationEvents(attack, new[]
            {
                new AnimationEvent { functionName = ClipStart, time = 0f },
                new AnimationEvent { functionName = ClipEvent, time = AttackEventSeconds },
                new AnimationEvent { functionName = ClipEnd, time = attack.length },
            });
            EditorUtility.SetDirty(attack);
            Debug.Log($"[GravediggerHandClipSetup] {attack.name}: {SourceText(attackTake)}({attack.length}초, {attack.frameRate}fps), 손 리그 곡선 {attackHand.Length}개 지움, "
                + $"이벤트 시작 0 · 손 부르는 순간 {AttackEventSeconds} · 끝 {attack.length}.");

            AnimationClip recovery = recoveryTake != null
                ? CharacterClipCopier.Copy(recoveryTake, Folder, out _, addDefaultEvents: false, clipName: RecoveryTake)
                : recoverySource;
            EditorCurveBinding[] recoveryHand = HandCurvesOf(recovery);
            AnimationUtility.SetEditorCurves(recovery, recoveryHand, new AnimationCurve[recoveryHand.Length]);
            SetLoop(recovery, false);
            AnimationUtility.SetAnimationEvents(recovery, new[]
            {
                new AnimationEvent { functionName = ClipStart, time = 0f },
                new AnimationEvent { functionName = ClipEnd, time = recovery.length },
            });
            EditorUtility.SetDirty(recovery);
            Debug.Log($"[GravediggerHandClipSetup] {recovery.name}: {SourceText(recoveryTake)}({recovery.length}초, {recovery.frameRate}fps), 손 리그 곡선 {recoveryHand.Length}개 지움, "
                + $"이벤트 시작 0 · 끝 {recovery.length}(뒤 단계).");

            AssetDatabase.SaveAssets();
        }

        private static AnimationClip LoadClip(string path) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>(path)
            ?? throw new InvalidOperationException($"[GravediggerHandClipSetup] 클립이 없습니다: {path}");

        // FBX 안 테이크입니다(가져오기 설정에 clipAnimations가 없어 테이크 이름 그대로). 없으면 null입니다(경고 한 줄).
        private static AnimationClip TryFindTake(string take)
        {
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal)
                    && (clip.name == take || clip.name.EndsWith("|" + take, StringComparison.Ordinal)))
                    return clip;
            }
            Debug.LogWarning($"[GravediggerHandClipSetup] FBX에 테이크가 없어 지금 .anim을 그대로 정리합니다: {FbxPath}, {take}");
            return null;
        }

        private static string SourceText(AnimationClip take) => take != null ? "FBX 테이크로 덮어씀" : "FBX 테이크 없음 — 지금 .anim 정리";

        // 손 리그 밖의 곡선입니다. 움직이는 곡선이 섞여 있으면 멈춥니다(실제 동작을 잃지 않게).
        private static EditorCurveBinding[] StaticCurvesOutsideHand(AnimationClip clip)
        {
            var removed = new List<EditorCurveBinding>();
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (IsHandRig(binding.path)) continue;
                if (Moves(AnimationUtility.GetEditorCurve(clip, binding)))
                    throw new InvalidOperationException($"[GravediggerHandClipSetup] 손 리그 밖 곡선이 움직입니다. 지우지 않고 멈춥니다: {clip.name}, {binding.path}.{binding.propertyName}");
                removed.Add(binding);
            }
            return removed.ToArray();
        }

        private static EditorCurveBinding[] HandCurvesOf(AnimationClip clip)
        {
            var hand = new List<EditorCurveBinding>();
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                if (IsHandRig(binding.path)) hand.Add(binding);
            return hand.ToArray();
        }

        // 본체 테이크는 몸이 움직여야 합니다(손 클립처럼 몸이 고정이면 본체로 쓸 수 없음).
        private static void RequireBodyMotion(AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                if (!IsHandRig(binding.path) && Moves(AnimationUtility.GetEditorCurve(clip, binding)))
                    return;
            throw new InvalidOperationException($"[GravediggerHandClipSetup] 본체 테이크의 몸이 움직이지 않습니다: {clip.name}");
        }

        // 본체 테이크의 손 리그 곡선은 손 부속이 맡으므로 지웁니다. 본체가 손을 움직이면 지우지 않고 멈춥니다(그러면 손 부속이 필요 없을 수 있음).
        private static void RequireStaticHand(AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                if (IsHandRig(binding.path) && Moves(AnimationUtility.GetEditorCurve(clip, binding)))
                    throw new InvalidOperationException($"[GravediggerHandClipSetup] 본체 테이크가 손 리그를 움직입니다. 지우지 않고 멈춥니다: {clip.name}, {binding.path}.{binding.propertyName}");
        }

        private static void SetLoop(AnimationClip clip, bool loop)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        private static bool IsHandRig(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            foreach (string part in path.Split('/'))
                if (part == HandRigName) return true;
            return false;
        }

        // CharacterAnimationParts.Moves와 같은 판정입니다(값·접선이 첫 키와 다르면 움직임).
        private static bool Moves(AnimationCurve curve)
        {
            if (curve == null) return false;
            Keyframe[] keys = curve.keys;
            if (keys.Length == 0) return false;
            foreach (Keyframe key in keys)
                if (Mathf.Abs(key.value - keys[0].value) > Tolerance
                    || (!float.IsInfinity(key.inTangent) && Mathf.Abs(key.inTangent) > Tolerance)
                    || (!float.IsInfinity(key.outTangent) && Mathf.Abs(key.outTangent) > Tolerance))
                    return true;
            return false;
        }
    }
}
