using System;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 클립 하나의 그 시각 자세를 모델에 넣는 곳입니다(View 전용 클립 모델 재생 설계 CM1, 2026-11-26).
    /// 런타임 코드의 <see cref="AnimationClip.SampleAnimation"/> 호출은 이 클래스 안에만 둡니다(폴더 안내 §2, 에디터 도구는 예외).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Generic(Non-Legacy) 클립은 에디터에서는 Animator 없이도 샘플되지만, Player 빌드에서는 샘플 대상에 Animator가 없으면 샘플되지 않습니다.
    /// 그래서 <see cref="Sample"/>은 대상을 GameObject가 아니라 Animator로 받습니다. 서명이 지키는 것은 "Animator가 붙은 객체"까지입니다.
    /// 그 Animator가 켜져 있는지, 객체가 활성인지, 클립 경로 기준 객체인지는 부르는 쪽이 맞춥니다(View 전용 모델은 <see cref="PrepareModel"/>이 켬).
    /// </para>
    /// <para>
    /// 유닛이 아닌 View 전용 모델(기둥 붕괴 사본·2장 보스 꼬리·1장 보스 확성기)은 <see cref="PrepareModel"/>로 Animator를 받습니다.
    /// 유닛 표시의 Animator는 유닛 클립 채널이 넘겨받으므로 <see cref="PrepareModel"/>을 부르지 않고 <see cref="Sample"/>만 부릅니다.
    /// </para>
    /// </remarks>
    internal static class CombatClipSampling
    {
        /// <summary>
        /// View 전용 모델의 클립 루트 <paramref name="clipRoot"/> 자신에 붙은 Animator를 돌려줍니다. 없으면 붙입니다.
        /// 컨트롤러를 비우고 켭니다. 컨트롤러가 없어 스스로는 아무것도 재생하지 않고, 자세는 <see cref="Sample"/>이 넣습니다.
        /// 루트 모션 끔·<see cref="AnimatorCullingMode.AlwaysAnimate"/>는 지금 샘플에 효과가 없는 방어값입니다(Animator가 스스로 루트를 움직이거나 화면 밖에서 멈추지 않게).
        /// </summary>
        /// <remarks>
        /// 자식의 Animator는 보지 않습니다(클립 경로 기준이 이 객체라서). 클립 루트를 고르는 규칙은 부르는 쪽이 갖습니다.
        /// 이미 붙어 있던 Animator는 그대로 쓰되 <b>컨트롤러는 지웁니다</b> — View 전용 모델의 시각은 코드가 넣으므로, 프리팹에 컨트롤러를 넣어도 쓰이지 않습니다.
        /// </remarks>
        internal static Animator PrepareModel(GameObject clipRoot)
        {
            if (clipRoot == null) throw new ArgumentNullException(nameof(clipRoot));
            if (!clipRoot.TryGetComponent(out Animator animator)) animator = clipRoot.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            return animator;
        }

        /// <summary><paramref name="clip"/>의 <paramref name="time"/>초 자세를 <paramref name="target"/>이 붙은 객체(클립 경로 기준)에 넣습니다.</summary>
        internal static void Sample(Animator target, AnimationClip clip, float time)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            clip.SampleAnimation(target.gameObject, time);
        }
    }
}
