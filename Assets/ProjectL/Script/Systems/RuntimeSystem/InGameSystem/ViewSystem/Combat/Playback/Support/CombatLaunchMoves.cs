using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 한 결과에서 날아가 착지하는 걸음입니다(용암 분출 View 설계 LE4·계획 TP-10, 꼬리 보스 View 설계 TB5·계획 TP-10 — 옛 이름 <c>CombatLavaEruptionLaunches</c>).
    /// Core는 대상마다 발사 사실(용암 분출 67, 꼬리 보스 분쇄 착지 71)을 그 대상의 이동보다 앞에 끼우고, 착지는 보통 강제 이동(Moved·Forced, 원인 특성 없음) 하나로
    /// 출발 → 착지 칸을 한 번에 건너뜁니다. 그 걸음은 이동 원인만으로는 일반 밀림과 구분되지 않아, 결과 시작에 "이 걸음이 날아가는 착지"임을 여기서 찾아 두고
    /// 이동 종류 판정(<c>CombatMovementKinds.Of(step, launches)</c>)이 묻습니다. 사건 Presenter가 결과 시작에 채우고 취소·결과 끝에 비웁니다. 결과의 사건 참조(원본)로 묻습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 용암 분출: 착지가 있는 발사(<see cref="CombatLavaEruptionLaunchEvent.LandingCell"/>) 뒤, 그 대상의 다음 발사·그 분출의 정산(사건 66 Resolved) 전에 오는
    /// 그 대상의 첫 이동(Moved) 가운데 끝 앵커가 착지 칸인 것입니다. 착지가 없으면(Core가 제자리로 정함) 발사 걸음도 없습니다.
    /// </para>
    /// <para>
    /// 꼬리 보스 분쇄: 착지 칸이 있는 착지 사건(<see cref="CombatTerrainShatterLandingEvent.Destination"/>) 뒤, 다음 행동 시작·같은 대상의 다음 착지 사건 전에 오는
    /// 그 대상의 첫 이동입니다. Core는 그 대상을 중심 칸에서 착지 칸으로 한 번 옮겨(여러 칸 유닛은 앵커가 같은 차이만큼 옮겨짐) 끝 앵커로 대조하지 않습니다.
    /// 착지 칸이 없으면(후보 없음) 추락이라 걸음이 없습니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatLaunchMoves
    {
        private readonly HashSet<CombatEvent> _launches = new();

        /// <summary>결과 하나의 착지 걸음을 새로 찾습니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                CombatCharacterEvent step = events[i] switch
                {
                    CombatLavaEruptionLaunchEvent { LandingCell: not null } launch => FindLavaLandingStep(events, i + 1, launch),
                    CombatTerrainShatterLandingEvent { Destination: not null } landing => FindShatterLandingStep(events, i + 1, landing),
                    _ => null,
                };
                if (step != null)
                    _launches.Add(step);
            }
        }

        /// <summary>그 걸음 사건(결과의 원본)이 날아가 착지하는 걸음인지입니다.</summary>
        internal bool IsLaunch(CombatEvent e) => e != null && _launches.Contains(e);

        /// <summary>목록을 비웁니다(재생 취소·결과 끝).</summary>
        internal void Clear() => _launches.Clear();

        private static CombatCharacterEvent FindLavaLandingStep(IReadOnlyList<CombatEvent> events, int from, CombatLavaEruptionLaunchEvent launch)
        {
            EntityId recipient = launch.RecipientId;
            for (int k = from; k < events.Count; k++)
            {
                CombatEvent item = events[k];
                // 그 분출의 정산이나 같은 대상의 다음 발사에 닿으면 이 발사의 걸음은 없습니다.
                if (item is CombatLavaEruptionEvent { Step: LavaEruptionGimmickStep.Resolved }) return null;
                if (item is CombatLavaEruptionLaunchEvent next && next.RecipientId == recipient) return null;
                if (!IsMoveOf(item, recipient, out CombatCharacterEvent moved)) continue;
                return moved.Final?.Anchor == launch.LandingCell ? moved : null;
            }
            return null;
        }

        private static CombatCharacterEvent FindShatterLandingStep(IReadOnlyList<CombatEvent> events, int from, CombatTerrainShatterLandingEvent landing)
        {
            EntityId recipient = landing.RecipientId;
            for (int k = from; k < events.Count; k++)
            {
                CombatEvent item = events[k];
                // 다음 행동이나 같은 대상의 다음 착지에 닿으면 이 착지의 걸음은 없습니다.
                if (CombatEventTypeTable.IsActionStart(item)) return null;
                if (item is CombatTerrainShatterLandingEvent next && next.RecipientId == recipient) return null;
                if (IsMoveOf(item, recipient, out CombatCharacterEvent moved)) return moved;
            }
            return null;
        }

        private static bool IsMoveOf(CombatEvent item, EntityId recipient, out CombatCharacterEvent moved)
        {
            if (item is CombatCharacterEvent { Kind: CombatEventKind.Moved } step &&
                (step.Final?.EntityId == recipient || step.Expected?.EntityId == recipient))
            {
                moved = step;
                return true;
            }
            moved = null;
            return false;
        }
    }
}
