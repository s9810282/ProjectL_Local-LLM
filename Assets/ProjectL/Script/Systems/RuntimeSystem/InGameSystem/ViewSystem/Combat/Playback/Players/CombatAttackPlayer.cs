using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players
{
    /// <summary>
    /// 공격 재생기입니다(연출 조립 설계 B12). <see cref="CombatAttackPlayback"/>의 수명 규칙을 실행 목록 계약으로 답하고,
    /// 출처 겹침 허용의 프레임 시작 값을 한 번 기록합니다(보완 3). 공격 시작·출처 발사·출처 수명 같은 시작 API는 처리기·조각이 부품에서 직접 씁니다.
    /// </summary>
    internal sealed class CombatAttackPlayer : ICombatPresentationPlayer, ICombatSourceOverlap
    {
        private readonly CombatAttackPlayback _attacks;
        private bool _allowedAtFrameStart;

        internal CombatAttackPlayer(CombatAttackPlayback attacks) =>
            _attacks = attacks ?? throw new ArgumentNullException(nameof(attacks));

        public bool AllowsOverlap => _attacks.AllowsOverlap;

        public bool AllowedAtFrameStart => _allowedAtFrameStart;

        // 코드 모션 수명이 없어(포효 설계 RA8) 공격 재생기는 끝을 기다리게 하지 않습니다. 날고 있는 탄·출처 수명의 끝은 조각 실행과 Gate가 맡습니다.
        public bool IsComplete => true;

        public bool BlocksFinalFacts => false;

        public void BeginResult(CombatResult result) => _attacks.BeginResult(result);

        public CombatStartBlock FindBlock(in CombatStartQuery query) =>
            // 공격 Gate: 사건 완료 뒤 남은 공격 연출과 겹쳐도 되는 사건인지 답합니다(히트 타이밍 설계 H3). 시작할 사건이 있을 때만 봅니다.
            // 히트 전 공격 동작의 막기는 그 공격 조립의 조각 실행이 답합니다(코드 모션 수명은 걷음, 포효 설계 RA8).
            query.Item != null && !_attacks.CanBegin(query.Item) ? CombatStartBlock.AttackGate : CombatStartBlock.None;

        // 겹침 허용은 프레임 시작 기준입니다. 이 프레임에 포효가 끝나도 겹쳐 진행 중이던 반응·걸음은 시간을 받습니다(B14 O5).
        public void BeginFrame(in CombatPlaybackFrame frame) => _allowedAtFrameStart = _attacks.AllowsOverlap;

        // 날고 있는 탄을 먼저 진행합니다. 진행 중 콜백이 세대를 바꾸면 이 프레임을 끝냅니다(B14 O1).
        public bool Tick(in CombatPlaybackFrame frame) => _attacks.Tick(frame.DeltaTime);

        public void Cancel() => _attacks.Cancel();

        public void Release() => _attacks.Release();
    }
}
