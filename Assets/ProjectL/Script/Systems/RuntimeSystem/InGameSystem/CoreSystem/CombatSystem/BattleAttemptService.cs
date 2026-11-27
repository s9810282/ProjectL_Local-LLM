using System;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.ServiceKeys.Runtime;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem
{
    internal sealed class BattleAttemptService : IBattleAttemptService, ISystemPostBindService, IExportSystemServices
    {
        private readonly BattleLifetime _lifetime;
        private ICombatStateBufferReadSink _combat;
        private ICombatViewBufferReadSink _view;
        private IRunProgressBufferReadSink _run;
        private IBattleBufferWriteSink _battle;

        internal BattleAttemptService(BattleLifetime lifetime)
        {
            _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
        }

        public void PostBindService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            var buffers = resolver.GetService(BufferSystemKey.Buffer);
            _combat = buffers.CombatStateReadSink;
            _view = buffers.CombatViewReadSink;
            _run = buffers.RunProgressReadSink;
            _battle = buffers.BattleWriteSink;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IBattleAttemptService>(this);
            sink.AddModule<ISystemModule>(this);
        }

        public BattleAttemptResult RestartCurrentBattle(long expectedBattleInstanceId)
        {
            var failure = Validate(expectedBattleInstanceId, false);
            return failure == BattleAttemptFailure.None
                ? Restart(expectedBattleInstanceId, false)
                : new BattleAttemptResult(failure);
        }

        public BattleAttemptResult ResolveOrdinaryDefeat(long expectedBattleInstanceId, DefeatChoice choice)
        {
            var failure = Validate(expectedBattleInstanceId, true);
            if (failure != BattleAttemptFailure.None)
                return new BattleAttemptResult(failure);
            switch (choice)
            {
                case DefeatChoice.RestartStage:
                    return Restart(expectedBattleInstanceId, true);
                case DefeatChoice.EndRun:
                    return _battle.TryFinalizeOrdinaryDefeat(expectedBattleInstanceId)
                        ? new BattleAttemptResult(expectedBattleInstanceId)
                        : new BattleAttemptResult(BattleAttemptFailure.NoPendingDefeat);
                default:
                    return new BattleAttemptResult(BattleAttemptFailure.InvalidChoice);
            }
        }

        private BattleAttemptResult Restart(long expectedBattleInstanceId, bool fromPendingDefeat) =>
            _lifetime.TryRestart(expectedBattleInstanceId, fromPendingDefeat)
                ? new BattleAttemptResult(_combat.BattleInstanceId)
                : new BattleAttemptResult(BattleAttemptFailure.CheckpointUnavailable);

        private BattleAttemptFailure Validate(long expectedBattleInstanceId, bool fromPendingDefeat)
        {
            if (_combat == null) throw new InvalidOperationException("전투 재시작 서비스 바인딩이 필요합니다.");
            if (!_combat.HasBattle) return BattleAttemptFailure.NoBattle;
            if (_combat.BattleInstanceId != expectedBattleInstanceId) return BattleAttemptFailure.StaleBattle;
            if (_combat.Completion != null) return BattleAttemptFailure.AlreadyCompleted;
            if (_run.Outcome != RunOutcome.InProgress) return BattleAttemptFailure.RunEnded;
            if (_combat.PendingDefeat != null && !fromPendingDefeat) return BattleAttemptFailure.DefeatDecisionRequired;
            if (_combat.PendingDefeat == null && fromPendingDefeat) return BattleAttemptFailure.NoPendingDefeat;
            if (_view.PresentedResultSequence != _combat.LatestResultSequence)
                return BattleAttemptFailure.PresentationPending;
            return BattleAttemptFailure.None;
        }
    }
}
