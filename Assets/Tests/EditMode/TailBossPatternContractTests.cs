using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossPatternContractTests
    {
        [Test]
        public void DefinitionOwnsReadOnlyCopiesOfAuthoringCollections()
        {
            int[] thresholds = { 80, 50, 30, 10 };
            int[] rows = { 0, 1, 2, 7 };
            var pattern = Definition(thresholds, rows);
            thresholds[0] = 99;
            rows[0] = 8;

            Assert.That(pattern.HealthThresholdPercents, Is.EqualTo(new[] { 80, 50, 30, 10 }));
            Assert.That(pattern.ForbiddenCenterRows, Is.EqualTo(new[] { 0, 1, 2, 7 }));
            Assert.Throws<NotSupportedException>(() =>
                ((System.Collections.Generic.IList<int>)pattern.HealthThresholdPercents)[0] = 90);
        }

        [TestCase(80, 80)]
        [TestCase(50, 80)]
        [TestCase(100, 50)]
        [TestCase(80, 0)]
        public void RejectsInvalidThresholds(int first, int second)
        {
            Assert.Throws<ArgumentException>(() => Definition(new[] { first, second }, Array.Empty<int>()));
        }

        [Test]
        public void RejectsInvalidForbiddenRows()
        {
            Assert.Throws<ArgumentException>(() => Definition(new[] { 80 }, new[] { -1 }));
            Assert.Throws<ArgumentException>(() => Definition(new[] { 80 }, new[] { 1, 1 }));
            Assert.Throws<ArgumentException>(() => Definition(new[] { 80 }, new[] { 6 }).ValidateBoardHeight(6));
        }

        [Test]
        public void PreparationRejectsAnInvalidOwnerAndPreseededProgress()
        {
            var main = CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo, CellCoord.Zero, Owner.Player, main: true);
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(0, 3), Owner.Enemy);
            var anchor = boss.Anchor.Value;
            boss = boss.WithPlacement(CharacterRuntimeArea.Field, null, anchor, Rotation4.R0,
                (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3)
                 select anchor + new CellCoord(x, y)).ToArray());
            var characters = new[] { main, boss };
            var spec = Definition(new[] { 80 }, Array.Empty<int>());
            var settings = new BattleTraitSettings(new Dictionary<EntityKey, TraitSettingsSet>(),
                new Dictionary<CharacterInstanceId, (EntityKey, TraitSettingsSet)>());
            var combat = new CombatPreparation(8, 6, 8, 42, CombatFlowPhase.PlayerInput,
                Array.Empty<CharacterInstanceId>(), settings, tailBossPatternSpec: spec);

            Assert.Throws<ArgumentException>(() => new BattlePreparation(characters, combat,
                objective: BattleObjective.DesignatedBoss(main.EntityId)));
            Assert.Throws<ArgumentException>(() => new BattlePreparation(characters, combat,
                objective: BattleObjective.DesignatedBoss(new EntityId(3))));

            var objective = BattleObjective.DesignatedBoss(boss.EntityId);
            var valid = new BattlePreparation(characters, combat, objective: objective);
            var preseeded = valid.CommandState.With(tailBossPattern: new TailBossPatternState(boss.EntityId,
                consumedThresholdMask: 1, pendingSweep: true));
            Assert.Throws<ArgumentException>(() => new BattlePreparation(characters, combat,
                commandState: preseeded, objective: objective));
        }

        [Test]
        public void StateCopyPreservesOptionalPatternAndEqualityIncludesIt()
        {
            var boss = new EntityId(3);
            var initial = new TailBossPatternState(boss);
            var state = new CombatCommandState(8, 6, CombatFlowPhase.PlayerInput,
                Array.Empty<StructureCombatFacts>(), objective: BattleObjective.DesignatedBoss(boss),
                tailBossPattern: initial);

            Assert.That(state.With(itemRandomState: 4).TailBossPattern, Is.SameAs(initial));
            Assert.That(state.SameValues(state.With(tailBossPattern: new TailBossPatternState(boss))), Is.True);
            var changed = state.With(tailBossPattern: new TailBossPatternState(boss, consumedThresholdMask: 1, pendingSweep: true));
            Assert.That(state.SameValues(changed), Is.False);
            Assert.That(state.SameGameplayValues(changed), Is.False);
            Assert.Throws<ArgumentException>(() => state.With(tailBossPattern: new TailBossPatternState(new EntityId(4))));
        }

        private static TailBossPatternSpec Definition(int[] thresholds, int[] rows) =>
            new(10, 5, 8, 6, 2, thresholds, rows, false, 4, 1);
    }
}
