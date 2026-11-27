using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 한 결과에서 "앞 사건의 연출이 이미 보인 이동"(Moved 사건)의 표지입니다(모래지옥 View 설계 Q-QS5 A, 계획 TP-5).
    /// 이동 플랫폼 프레임(탑승자를 플랫폼과 함께 옮김)과 모래지옥 발동(입구에서 가라앉혀 출구에서 올림)이 결과 시작에 채우고,
    /// 이동 표시(<c>CombatMovementPresentation</c>)는 표지가 붙은 이동을 걸음 없이 사실만 맞춥니다(따로 걸음을 재생하면 이중 이동).
    /// 이 확인의 원본은 여기 한 곳입니다. 사건 Presenter가 소유하고 결과 시작(채우기 전)·취소·결과 끝에 비웁니다. 결과의 사건 참조(원본)로 묻습니다.
    /// </summary>
    internal sealed class CombatClaimedMoves
    {
        private readonly HashSet<CombatEvent> _moves = new();

        /// <summary>그 이동 사건을 이미 보인 이동으로 표시합니다.</summary>
        internal void Claim(CombatCharacterEvent moved)
        {
            if (moved == null) throw new ArgumentNullException(nameof(moved));
            _moves.Add(moved);
        }

        /// <summary>그 사건(결과의 원본)이 이미 보인 이동인지입니다. 참이면 걸음을 재생하지 않고 사실만 반영합니다.</summary>
        internal bool IsClaimed(CombatEvent e) => e != null && _moves.Contains(e);

        /// <summary>표지를 모두 지웁니다(결과 시작·재생 취소·결과 끝).</summary>
        internal void Clear() => _moves.Clear();
    }
}
