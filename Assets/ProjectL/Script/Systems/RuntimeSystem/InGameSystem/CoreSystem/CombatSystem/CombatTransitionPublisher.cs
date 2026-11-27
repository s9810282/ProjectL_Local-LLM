using System;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Rewards;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.ServiceKeys.Runtime;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem
{
    /// <summary>
    /// 명령·자동 진행의 계산 결과를 한 번에 게시한다. 전투를 끝낸 결과에는 진행 제안과 완료 기록만 붙인다.
    /// 이미 정산된 종료 회복·사망 영혼을 다시 계산하지 않으며, 포기 요청이나 미리보기는 받지 않는다.
    /// </summary>
    internal sealed class CombatTransitionPublisher : ISystemPostBindService
    {
        private readonly BattleProgressionPlanner _planner;
        private readonly bool _allowOrdinaryDefeatChoice;
        private IBattleBufferWriteSink _battle;
        private ICombatStateBufferReadSink _combat;
        private IStageProgressBufferReadSink _stages;

        internal CombatTransitionPublisher(BattleProgressionPlanner planner, bool allowOrdinaryDefeatChoice = false)
        {
            _planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _allowOrdinaryDefeatChoice = allowOrdinaryDefeatChoice;
        }

        public void PostBindService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            var buffers = resolver.GetService(BufferSystemKey.Buffer);
            _battle = buffers.BattleWriteSink;
            _combat = buffers.CombatStateReadSink;
            _stages = buffers.StageProgressReadSink;
        }

        /// <summary>게시했으면 true다. 완료 판단 중 Run이 끝났으면 아무것도 게시하지 않고 false다.</summary>
        public bool Publish(CombatCommandTransition transition)
        {
            if (transition == null) throw new ArgumentNullException(nameof(transition));
            if (_battle == null)
                throw new InvalidOperationException("전투 결과 게시는 Buffer 바인딩이 필요합니다.");
            using var sample = CoreProfilerMarkers.Publish.Auto();
            if (!CanPublish(transition.Input.BattleInstanceId)) return false;
            if (transition.Accepted && transition.Outcome.IsStageEnded)
            {
                var progress = _planner.Plan(transition.Outcome.Outcome);
                if (!progress.Accepted || !CanPublish(transition.Input.BattleInstanceId))
                    return false;
                BattleRewardReceipt receipt = null;
                if (transition.Outcome.Outcome == StageOutcome.Victory && transition.Input.Battle?.ClearRewards != null)
                {
                    var nodes = _stages.GetStages(progress.ChapterKey).Where(s => s.NodeId == progress.NodeId.Value &&
                        s.StageKey == progress.StageKey.Value).ToArray();
                    if (nodes.Length != 1) throw new InvalidOperationException("완료한 노드의 스테이지 좌표를 찾을 수 없습니다.");
                    receipt = BattleRewardReceiptCalculator.Create(transition, nodes[0].Depth, nodes[0].WidthIndex);
                }
                // 종료 회복과 사망 영혼은 계산기에 이미 합쳐져 있으므로 완료 기록만 연결한다.
                transition = transition.WithCompletion(new BattleCompletionChanges(transition.SoulSettlement, transition.Outcome, progress, receipt));
            }
            if (_allowOrdinaryDefeatChoice && transition.Completion != null && transition.Outcome.IsOrdinaryDefeat())
                _battle.PublishPendingDefeat(transition);
            else
                _battle.Apply(transition);
            return true;
        }

        private bool CanPublish(long battleInstanceId) =>
            _combat.HasBattle && _combat.BattleInstanceId == battleInstanceId && _combat.PendingDefeat == null;
    }
}
