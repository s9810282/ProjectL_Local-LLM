using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>같은 게시 시점의 패턴과 본체에서 만든 읽기 전용 표시 사실이다.</summary>
    public sealed class TailBossPresentation
    {
        public EntityId BossId { get; }
        public TailBossPatternPhase Phase { get; }
        public IReadOnlyList<CellCoord> BodyCells { get; }
        public CellCoord? TailCell { get; }
        public CellCoord? WarningCenter { get; }
        public IReadOnlyList<CellCoord> WarningFireCells { get; }
        public IReadOnlyList<TailSweepCell> SweepArea { get; }
        public bool PendingSweep { get; }
        /// <summary>보스가 가진 패턴의 UI 표시 사실이다. 순서는 지형 분쇄, 꼬리 휩쓸기이며 모든 국면에서 같다.</summary>
        public IReadOnlyList<BossPatternFacts> Patterns { get; }

        private TailBossPresentation(CombatCommandState state, TailBossPatternSpec spec, CharacterCombatFacts boss,
            int maximumHealth)
        {
            var pattern = state.TailBossPattern;
            BossId = pattern.BossId;
            Phase = pattern.Phase;
            PendingSweep = pattern.PendingSweep;
            Patterns = Array.AsReadOnly(new BossPatternFacts[]
            {
                new TerrainShatterPatternFacts(spec),
                new TailSweepPatternFacts(spec, maximumHealth, pattern.ConsumedThresholdMask)
            });
            bool living = boss != null && !boss.Health.IsDead && boss.Area == CharacterRuntimeArea.Field;
            BodyCells = living ? boss.OccupiedCells : Array.Empty<CellCoord>();
            TailCell = TailBossGeometry.TryGetExposedTail(pattern, boss, out var tail) ? tail : null;
            WarningCenter = living && Phase == TailBossPatternPhase.Warning ? pattern.LockedCenter : null;
            WarningFireCells = WarningCenter is CellCoord center
                ? Array.AsReadOnly(TerrainShatterGeometry.FireCells(state, center).ToArray()) : Array.Empty<CellCoord>();
            SweepArea = living && Phase != TailBossPatternPhase.Finished
                ? new TailSweepGeometry(boss, spec.SweepRadius).ReadArea(state) : Array.Empty<TailSweepCell>();
        }

        /// <summary><paramref name="maximumHealth"/>는 전투 진입 때 고정한 보스 정의의 최대 체력이다(임계값 판정과 같은 기준).</summary>
        public static TailBossPresentation Read(CombatCommandState state, TailBossPatternSpec spec, CharacterCombatFacts boss,
            int maximumHealth)
        {
            if (state?.TailBossPattern == null || spec == null) return null;
            if (boss != null && boss.EntityId != state.TailBossPattern.BossId)
                throw new ArgumentException("꼬리 패턴에 결합된 보스의 사실이 필요합니다.", nameof(boss));
            return new TailBossPresentation(state, spec, boss, maximumHealth);
        }
    }
}
