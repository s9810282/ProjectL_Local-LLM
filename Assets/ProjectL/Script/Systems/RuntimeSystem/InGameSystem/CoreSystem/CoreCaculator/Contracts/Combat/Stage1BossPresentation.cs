using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public interface IBossPatternFacts
    {
        BossPatternKey Key { get; }
    }

    public enum Stage1PatternTrigger
    {
        WavePlayerStartToEnemyEnd = 1,
        HealthCrossingAfterWave = 2,
        PostStompPlayerStartToEnemyEnd = 3
    }

    /// <summary>같은 조회 시점의 음파, 발구르기, 포효 순으로 패턴을 제공한다.</summary>
    public sealed class Stage1BossPresentation
    {
        public EntityId BossId { get; }
        public Stage1RoarPhase Phase { get; }
        public IReadOnlyList<IBossPatternFacts> Patterns { get; }

        internal Stage1BossPresentation(EntityId bossId, Stage1RoarPhase phase, IBossPatternFacts wave,
            IBossPatternFacts stomp, IBossPatternFacts roar)
        {
            BossId = bossId;
            Phase = phase;
            Patterns = Array.AsReadOnly(new[] { wave, stomp, roar });
        }
    }
}
