using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction
{
    /// <summary>
    /// 한 판(전투 번호, 조회 판)에 받은 유닛 범위 답의 기억입니다(성능 계획 P4, 보스 패턴 정보창 설계 BI9).
    /// 유닛 호버(<see cref="CombatUnitRangeHover"/>)와 고른 유닛 범위 답 받기(<see cref="CombatSelectedUnitRangeRequest"/>)가 하나를 나눠 씁니다.
    /// 한쪽이 받은 답이 있으면 다른 쪽은 Core에 다시 묻지 않습니다.
    /// </summary>
    /// <remarks>
    /// <para>답은 전투 사실에서만 나오므로 판이 그대로면 답도 그대로입니다. 다른 판의 답은 돌려주지 않고, 새 판의 답을 넣을 때 지난 판의 답을 모두 버립니다.</para>
    /// <para>받는 규칙은 <see cref="Receive"/> 한 곳입니다. 요청한 전투가 지금 전투와 같고, 답의 <see cref="UnitAttackRangeResult.SourceRevision"/>이 0보다 크고 지금 판과 같을 때만 넣습니다
    /// (Core 안내 — 보스 패턴·공격 방식 인계 "Reading a selected unit"). 미리보기 서비스는 계산 중 판이 바뀌면 답을 버리므로, 보통은 "요청한 판 = 지금 판"과 같은 결과입니다(설계 P6).</para>
    /// <para>연결 입력 묶음마다(씬 연결 수명) 입력 Factory가 하나 만듭니다(계획 TP-16). 비우는 쪽은 없습니다. 판이 바뀌면 다음 답을 넣을 때 스스로 버리고, 연결이 끝나면 묶음과 함께 사라집니다
    /// (한쪽 사용자가 수명을 정하지 않게, 검토 L8). 칸 배열은 받을 때 한 번 만들고 바꾸지 않습니다(계획 TP-17).</para>
    /// </remarks>
    internal sealed class CombatUnitRangeAnswers
    {
        private readonly Dictionary<EntityId, Answer> _byUnit = new();
        private long _battle;
        private long _revision;

        /// <summary>지금 판에 그 유닛의 답이 있으면 줍니다.</summary>
        internal bool TryGet(long battle, long revision, EntityId unit, out Answer answer)
        {
            answer = null;
            return IsCurrent(battle, revision) && _byUnit.TryGetValue(unit, out answer);
        }

        /// <summary>
        /// 자기 요청의 답을 받습니다. 늘 그릴 수 있는 답 값을 돌려주고, 받는 규칙(클래스 설명)에 맞을 때만 기억합니다. 다른 판의 답이 남아 있으면 먼저 모두 버립니다.
        /// </summary>
        /// <param name="requestedBattle">요청을 낸 때의 전투 번호입니다.</param>
        /// <param name="battle">지금 전투 번호입니다.</param>
        /// <param name="revision">지금 조회 판입니다.</param>
        internal Answer Receive(long requestedBattle, long battle, long revision, in UnitAttackRangeResult range)
        {
            var answer = new Answer(range);
            if (requestedBattle != battle || revision <= 0 || range.SourceRevision != revision)
                return answer;
            if (!IsCurrent(battle, revision))
                Reset(battle, revision);
            _byUnit[range.UnitId] = answer;
            return answer;
        }

        private bool IsCurrent(long battle, long revision) => _battle == battle && _revision == revision;

        private void Reset(long battle, long revision)
        {
            _byUnit.Clear();
            _battle = battle;
            _revision = revision;
        }

        /// <summary>한 유닛의 범위 답입니다. 호버가 그리는 칸 배열과 정보창이 읽는 답 전체를 함께 쥡니다.</summary>
        internal sealed class Answer
        {
            internal Answer(in UnitAttackRangeResult range)
            {
                Range = range;
                AttackCells = range.Succeeded ? range.RangeCells.ToArray() : System.Array.Empty<CellCoord>();
                MoveCells = range.MoveCells.ToArray();
            }

            /// <summary>Core 답 그대로입니다(1장 음파 보스 패턴·이후 기본 공격 방식이 실림).</summary>
            internal UnitAttackRangeResult Range { get; }

            /// <summary>공격 칸입니다. 공격에 실패한 답이면 비어 있습니다.</summary>
            internal CellCoord[] AttackCells { get; }

            /// <summary>이동 칸입니다. 공격에 실패해도 담겨 옵니다.</summary>
            internal CellCoord[] MoveCells { get; }
        }
    }
}
