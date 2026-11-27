using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 꼬리 보스의 꼬리를 맞힌 공격의 모습입니다(꼬리 보스 View 설계 TB6, 계획 TP-12·TP-13·Td.2·Td.3). 맞은 부위는 결과 시작 부위 해석
    /// (<see cref="CombatContactParts"/> — Core 공개 접촉 사실) 하나에서 읽고, 피격 시작과 투사체 접촉 몸이 이 한 곳에 묻습니다.
    /// </summary>
    /// <remarks>
    /// 꼬리를 맞혔으면(꼬리만·몸과 함께 모두) 꼬리 칸에 꼬리 피격 큐와 꼬리 Hit 동작을 내고, 몸 피격은 각 입구가 늘 함께 냅니다(입구는 피격 시작의 <c>PlayPartHits</c> 하나)
    /// (2026-11-23 사용자 "꼬리랑 몸체 피격 모션이 동시 재생" — 옛 "꼬리만이면 몸 피격 건너뜀"(Q-TB3 A)을 대신함, 설계 §12 TB25). 연발이면 탄마다 냅니다.
    /// 몸만 맞았으면 꼬리는 움직이지 않습니다. 체력 바·피해 숫자·사망은 그대로 보스 몸입니다.
    /// 일반 유닛은 몸 접촉 하나라 늘 "몸만"이고 지금 동작과 같습니다. 사건 Presenter가 결과 시작에 채우고 취소·결과 끝에 비웁니다.
    /// </remarks>
    internal sealed class CombatTailHits
    {
        private readonly CombatContactParts _parts = new();
        private readonly ICombatTailBossField _tail;
        private readonly CombatMomentCuePlayback _cues;
        private readonly Func<FieldGridMapper> _mapper;

        internal CombatTailHits(ICombatTailBossField tail, CombatMomentCuePlayback cues, Func<FieldGridMapper> mapper)
        {
            _tail = tail ?? throw new ArgumentNullException(nameof(tail));
            _cues = cues ?? throw new ArgumentNullException(nameof(cues));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>결과 하나의 공격 접촉 부위를 새로 훑습니다.</summary>
        internal void Begin(CombatResult result) => _parts.Begin(result);

        /// <summary>부위 목록을 비웁니다(재생 취소·결과 끝).</summary>
        internal void Clear() => _parts.Clear();

        /// <summary>
        /// 그 피해 사건(결과의 원본)이 꼬리를 맞혔으면 꼬리 칸에 꼬리 피격 큐를 내고 꼬리 Hit 동작을 재생합니다(계획 TP-13·TP-44, 설계 §12 TB25).
        /// 꼬리를 맞히지 않았거나 보이는 꼬리가 없으면 아무것도 하지 않습니다. 몸 피격은 부르는 쪽(피격 시작)이 늘 냅니다.
        /// 연발 앞 탄의 접촉 피격과 마지막 탄의 사건 피격이 같은 사건으로 부릅니다(탄마다 한 번).
        /// </summary>
        internal void PlayTailHit(CombatEvent original)
        {
            if (original is not CombatCharacterEvent damage)
                return;
            if ((_parts.Of(damage) & CombatContactParts.Parts.Tail) == 0 || !_tail.TryGetTailCell(out CellCoord cell))
                return;
            FieldGridMapper mapper = _mapper();
            CombatEventCues cues = _tail.Settings.TailHitCues;
            if (mapper != null && !cues.IsEmpty)
                _cues.PlayAccent(cues, CombatCuePoints.ForCell(_tail.CellPose(cell, mapper)));
            // 꼬리 모델의 Hit 클립입니다(꼬리만·몸과 함께 맞음 모두, 설계 Q-TB25 A — 다 솟은 동안만, 계획 TP-44). 다시 맞으면 처음부터 다시 돕니다.
            _tail.PlayTailHit();
        }

        /// <summary>
        /// 꼬리만 맞힌 탄의 접촉 몸입니다(공격 재생의 몸 덮어쓰기 <see cref="CombatShotBodyOverride"/>, 계획 Td.3). 그 공격이 그 대상의 꼬리만 맞혔고
        /// 보이는 꼬리가 있으면 꼬리 칸 몸을 줍니다. 아니면 false라 대상 몸 그대로입니다.
        /// </summary>
        internal bool TryGetShotBody(CombatAttackShape shape, EntityId target, out CombatBody body)
        {
            body = default;
            return shape != null && CombatEventTypeTable.TryGetAttackSource(shape.Source, out CombatAttackSource source) &&
                _parts.IsTailOnly(source.AttackGroup, source.AttackerId, target) && _tail.TryGetTailBody(out body);
        }
    }
}
