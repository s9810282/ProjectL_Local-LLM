using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class Stage1BossInspectionTests
    {
        [TestCase(71, 101, 70, 101, 1)]
        [TestCase(70, 101, 69, 101, 0)]
        [TestCase(31, 101, 30, 101, 2)]
        [TestCase(30, 101, 29, 101, 0)]
        [TestCase(20, 101, 75, 101, 0)]
        [TestCase(75, 101, 25, 101, 3)]
        [TestCase(75, 101, 74, 110, 1)]
        [TestCase(75, 110, 70, 101, 0)]
        [TestCase(75, 101, 75, 110, 0)]
        [TestCase(75, 101, 76, 110, 0)]
        [TestCase(1503238553, int.MaxValue, 1503238552, int.MaxValue, 1)]
        public void CrossingUsesEachMaximumAndRequiresHealthLoss(int before, int beforeMax,
            int after, int afterMax, int mask)
        {
            Assert.That(Stage1BossSchedule.Crossings(new HealthStateSnapshot(before, beforeMax),
                new HealthStateSnapshot(after, afterMax)), Is.EqualTo(mask));
        }

        [TestCase(StagePhase.Deployment)]
        [TestCase(StagePhase.Combat)]
        public void DeployedWaveBossCanBeInspectedBeforeFirstWarning(StagePhase phase)
        {
            var source = Stage1RoarTests.Input(Array.Empty<CharacterCombatFacts>(), power: 12, range: 14, push: 3);
            var state = phase == StagePhase.Deployment
                ? source.State.With(turn: new CombatTurnFacts(StagePhase.Deployment)) : source.State;
            var input = CombatCommandTestData.With(source, state: state);
            var boss = Boss(input);
            var facts = Stage1BossPatternFacts.Read(input, boss);
            Assert.That(facts.BossId, Is.EqualTo(boss.EntityId));
            Assert.That(facts.Phase, Is.EqualTo(Stage1RoarPhase.Wave));
            Assert.That(facts.Patterns.Select(p => (int)p.Key), Is.EqualTo(new[] { 30, 40, 50 }));
            var wave = (SoundWavePatternFacts)facts.Patterns[0];
            Assert.That((wave.Key, wave.Trigger, wave.Damage, wave.PushDistance), Is.EqualTo(
                (BossPatternKey.SoundWave, Stage1PatternTrigger.WavePlayerStartToEnemyEnd, 5, 2)));
            Assert.That((wave.NormalColumnLimit, wave.LowHealthColumnLimit, wave.LowHealthPercent), Is.EqualTo((2, 3, 50)));
            var stomp = (Stage1StompPatternFacts)facts.Patterns[1];
            Assert.That((stomp.Key, stomp.Trigger, stomp.MaxDebrisCount, stomp.DebrisHitPoints), Is.EqualTo(
                (BossPatternKey.Stage1Stomp, Stage1PatternTrigger.HealthCrossingAfterWave, 2, 1)));
            Assert.That(stomp.Thresholds.Select(t => (t.Percent, t.Health, t.Consumed)),
                Is.EqualTo(new[] { (70, 70, false), (30, 30, false) }));
            var roar = (Stage1RoarPatternFacts)facts.Patterns[2];
            Assert.That((roar.Key, roar.Trigger, roar.CurrentBaseDamage, roar.CurrentRange, roar.PushDistance), Is.EqualTo(
                (BossPatternKey.Stage1Roar, Stage1PatternTrigger.PostStompPlayerStartToEnemyEnd, 12, 14, 3)));
        }

        [Test]
        public void RoarReflectsAttackAndRangeModifiersWithoutAKnockbackTrait()
        {
            var target = CombatCommandTestData.Character(3, EntityKey.Unit_Akimbo, new CellCoord(7, 10), Owner.Player);
            var source = Stage1RoarTests.Input(new[] { target });
            var boss = Boss(source);
            var origin = new EffectOriginKey(EffectOwnerKind.Trait, boss.EntityId.Value, (int)TraitKey.Vanguard, "grant");
            boss = boss.With(stats: boss.Stats.With(traitStatuses: new TraitStatusSnapshot[] { new SoundWaveTraitStatusSnapshot() }))
                .WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { new WhiteFlameStatus(origin), new AttackDecreaseStatus(origin, 30) }));
            boss = CombatEffectiveStatsCalculator.GrantTraitAttack(boss, new AttackIncreaseStatus(origin, 3, 2), 0);
            var profiles = source.Profiles.Where(p => p.Definition.Key != boss.CharacterKey).Concat(SoundWaveWarningTests.Profiles());
            var input = CombatCommandTestData.With(source, source.Characters.Select(c => c.EntityId == boss.EntityId ? boss : c).ToArray(),
                profiles: profiles.ToArray());
            var roar = (Stage1RoarPatternFacts)Stage1BossPatternFacts.Read(input, boss).Patterns[2];
            Assert.That((roar.CurrentBaseDamage, roar.CurrentRange, roar.PushDistance), Is.EqualTo((9, 1, 0)));
            var warning = Stage1Roar.Select(input, input.State.Turn.ControllerTurnSequence);
            Assert.That(boss.Anchor.Value.Y - warning.Cells.Min(cell => cell.Y), Is.EqualTo(roar.CurrentRange));
            var resolved = CombatCommandComposition.Project(Stage1RoarTests.Resolve(input, warning));
            var after = resolved.Characters.Single(c => c.EntityId == target.EntityId);
            Assert.That(target.Health.CurrentHealth - after.Health.CurrentHealth, Is.EqualTo(roar.CurrentBaseDamage));
            Assert.That(after.Anchor, Is.EqualTo(target.Anchor));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepeatedReadsPreserveCommittedWaveEvenAfterHealthChanges(bool empty)
        {
            var source = Stage1RoarTests.Input(Array.Empty<CharacterCombatFacts>());
            var boss = Boss(source).WithHealth(new HealthStateSnapshot(25, 101));
            var columns = empty ? Array.Empty<int>() : new[] { 0, 8 };
            var warning = new SoundWaveReservation(boss.EntityId, 1, columns);
            var pattern = Stage1PatternState.Empty.ObserveCrossings(3);
            var input = CombatCommandTestData.With(source, source.Characters.Select(c => c.EntityId == boss.EntityId ? boss : c).ToArray(),
                source.State.With(soundWave: warning, stage1Pattern: pattern));
            var originals = input.Characters.Select(c => c.With()).ToArray();
            uint seed = input.State.EnvironmentProgress.RandomState;
            for (int i = 0; i < 2; i++)
            {
                var facts = Stage1BossPatternFacts.Read(input, boss);
                Assert.That(facts.Phase, Is.EqualTo(Stage1RoarPhase.StompPending));
                var stomp = (Stage1StompPatternFacts)facts.Patterns[1];
                Assert.That(stomp.Thresholds.Select(t => (t.Health, t.Consumed)), Is.EqualTo(new[] { (70, true), (30, true) }));
            }
            Assert.That(input.State.SoundWave.IsActive, Is.True);
            Assert.That(input.State.SoundWave.Columns, Is.EqualTo(columns));
            Assert.That(input.State.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(3));
            Assert.That(input.State.Stage1Pattern.Roar.IsActive, Is.False);
            Assert.That(input.State.EnvironmentProgress.RandomState, Is.EqualTo(seed));
            Assert.That(input.Characters.Select((c, i) => c.SameValues(originals[i])), Is.All.True);
        }

        [Test]
        public void PendingRoarKeepsItsFanAndReadsThresholdsAtCurrentMaximumHealth()
        {
            var source = Stage1RoarTests.Input(Array.Empty<CharacterCombatFacts>());
            var boss = Boss(source).WithHealth(new HealthStateSnapshot(100, 151));
            var warning = Stage1Roar.Select(source, source.State.Turn.ControllerTurnSequence);
            var pattern = Stage1PatternState.Empty.ObserveCrossings(1).AfterStomp(warning).Advertise();
            var cells = pattern.Roar.Cells.ToArray();
            var input = CombatCommandTestData.With(source, source.Characters.Select(c => c.EntityId == boss.EntityId ? boss : c).ToArray(),
                source.State.With(stage1Pattern: pattern));
            for (int i = 0; i < 2; i++)
            {
                var facts = Stage1BossPatternFacts.Read(input, boss);
                Assert.That(facts.Phase, Is.EqualTo(Stage1RoarPhase.Warned));
                Assert.That(((Stage1StompPatternFacts)facts.Patterns[1]).Thresholds.Select(t => (t.Health, t.Consumed)),
                    Is.EqualTo(new[] { (105, true), (45, false) }));
            }
            Assert.That(input.State.Stage1Pattern.Roar, Is.SameAs(pattern.Roar));
            Assert.That(input.State.Stage1Pattern.Roar.Cells, Is.EqualTo(cells));
        }

        [Test]
        public void LegacyRoarAndChapterTwoHaveNoStageOnePresentation()
        {
            var legacy = BossTurnTests.WithRoar(BossTurnTests.BossInput(new CellCoord(3, 3)), 5);
            var chapterTwo = TailBossPatternCalculatorTests.Input(TailBossPatternPhase.AwaitWarning, 1);
            Assert.That(Stage1BossPatternFacts.Read(legacy, Boss(legacy)), Is.Null);
            Assert.That(Stage1BossPatternFacts.Read(chapterTwo, Boss(chapterTwo)), Is.Null);
        }

        [Test]
        public void OnlyLivingOnFieldObjectiveTargetInActiveEncounterHasFacts()
        {
            var input = Stage1RoarTests.Input(Array.Empty<CharacterCombatFacts>());
            var boss = Boss(input);
            Assert.That(Stage1BossPatternFacts.Read(input, input.Characters.First(c => c.EntityId != boss.EntityId)), Is.Null);
            var otherEnemy = CombatCommandTestData.Character(90, boss.CharacterKey, CellCoord.Zero, Owner.Enemy);
            var extra = CombatCommandTestData.With(input, input.Characters.Append(otherEnemy).ToArray());
            Assert.That(Stage1BossPatternFacts.Read(extra, otherEnemy), Is.Null);
            foreach (var absent in new[] { boss.WithHealth(new HealthStateSnapshot(0, 100)),
                boss.WithPlacement(CharacterRuntimeArea.EnemyWaiting, null, null, null, Array.Empty<CellCoord>()) })
            {
                var changed = CombatCommandTestData.With(input, input.Characters.Select(c => c.EntityId == boss.EntityId ? absent : c).ToArray());
                Assert.That(Stage1BossPatternFacts.Read(changed, absent), Is.Null);
            }
            var ended = CombatCommandTestData.With(input, state: input.State.With(phase: CombatFlowPhase.Finished));
            Assert.That(Stage1BossPatternFacts.Read(ended, boss), Is.Null);
        }

        private static CharacterCombatFacts Boss(CombatCommandInput input) =>
            input.Characters.Single(c => c.EntityId == input.State.Objective.TargetEntityId);
    }
}
