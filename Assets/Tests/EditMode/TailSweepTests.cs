using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.Core
{
    public sealed class TailSweepTests
    {
        private static readonly EntityId BossId = new(2);
        private static readonly CellCoord BossCenter = new(5, 6);
        private static readonly CellCoord FormerTail = new(5, 3);
        private static readonly IMovementTileRule[] Rules = Array.Empty<IMovementTileRule>();
        private static readonly TailBossPatternSpec Spec = new(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 },
            Array.Empty<int>(), false, 4, 1);

        [Test]
        public void RetractionAloneClearsExposureAndPreservesHealth()
        {
            var input = Input(pending: false);
            var result = Execute(input);
            var final = CombatCommandComposition.Project(result);
            Assert.That(result.FinalState.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.AwaitWarning));
            Assert.That(result.FinalState.TailBossPattern.LockedCenter, Is.Null);
            Assert.That(final.Characters.Single(c => c.EntityId == new EntityId(1)).Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(result.Events.OfType<CombatCharacterEvent>(), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WallsBlockDisplacementButNotDamage(bool cancelledShatter)
        {
            var wall = new StaticTerrainFact(1, new CellCoord(5, 3), StaticTerrainKind.Wall, true, new[] { Owner.Player, Owner.Enemy });
            var input = Input(terrain: new[] { wall }, exposed: !cancelledShatter,
                tail: cancelledShatter ? null : new CellCoord(6, 3));
            var result = Execute(input);
            var player = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == new EntityId(1));
            Assert.That(result.FinalState.TailBossPattern.PendingSweep, Is.False);
            Assert.That(player.Health.CurrentHealth, Is.EqualTo(92));
            Assert.That(player.Anchor, Is.EqualTo(new CellCoord(5, 4)));
        }

        [TestCase(StaticTerrainKind.Cliff)]
        [TestCase(StaticTerrainKind.FilledCliff)]
        public void RetractionPrecedesEntryIntoItsFormerCell(StaticTerrainKind terrainKind)
        {
            var terrain = new StaticTerrainFact(1, FormerTail, terrainKind, true, new[] { Owner.Player, Owner.Enemy });
            var result = Execute(Input(terrain: new[] { terrain }));
            var final = CombatCommandComposition.Project(result);
            var player = final.Characters.Single(c => c.EntityId == new EntityId(1));
            CellEnvironmentQuery.ValidateTailOccupancy(result, final.Characters);
            if (terrainKind == StaticTerrainKind.Cliff)
            {
                Assert.That(player.Health.IsDead, Is.True);
                Assert.That(result.Events.OfType<CombatFallEvent>().Single().Cell, Is.EqualTo(FormerTail));
            }
            else
                Assert.That(player.Anchor, Is.EqualTo(new CellCoord(5, 2)));
        }

        [Test]
        public void RejectsAPathThatPassesThroughACliffWithoutFalling()
        {
            var cliff = new StaticTerrainFact(1, FormerTail, StaticTerrainKind.Cliff, true, new[] { Owner.Player, Owner.Enemy });
            var valid = Execute(Input(terrain: new[] { cliff.FillCliff() }));
            var input = Input(terrain: new[] { cliff });
            var forged = new CombatCommandTransition(input, true, string.Empty, valid.Characters, valid.Field,
                valid.FinalState.With(environment: input.State.Environment), valid.Outcome, events: valid.Events,
                healthExecutions: valid.HealthExecutions, healthClaims: valid.HealthClaims);
            var error = Assert.Throws<InvalidOperationException>(() => TailSweepEvidenceValidator.Validate(forged));
            Assert.That(error.Message, Does.Contain("낭떠러지에서 넉백 중단"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReservationFromTurnStartDamageMustBeConsumedAtThatRetraction(bool retractBeforeDamage)
        {
            var enemy = CombatCommandTestData.Character(7, EntityKey.Unit_Demon, new CellCoord(9, 0), Owner.Enemy);
            var bomb = new ThornBombSnapshot(1, enemy.EntityId, Owner.Enemy, BossId, CellCoord.Zero, 10, 50, 4);
            var input = Input(pending: false, bossHp: 82, immune: true, additional: new[] { enemy }, bomb: bomb, mask: 0);
            var settled = CombatTurnCalculator.BeginControllerTurn(input, Rules);
            var correct = CombatCommandCalculator.Advance(input, Rules);
            TailSweepEvidenceValidator.Validate(correct);
            Assert.That(correct.Events.OfType<CombatTailSweepEvent>().Single().Retraction.Expected.PendingSweep, Is.True);

            var turn = settled.Events.OfType<CombatTurnEvent>().Single();
            var loss = settled.Events.OfType<CombatCharacterEvent>().Single(change =>
                change.Final.EntityId == BossId && change.Final.Health.CurrentHealth < change.Expected.Health.CurrentHealth);
            var retracted = new TailBossPatternState(BossId, lastProcessedControllerTurnSequence: 4);
            var late = new TailBossPatternState(BossId, consumedThresholdMask: 1, pendingSweep: true, lastProcessedControllerTurnSequence: 4);
            var events = settled.Events.ToList();
            events.Insert(retractBeforeDamage ? events.IndexOf(turn) + 1 : events.Count,
                new CombatTailBossPatternStateEvent(input.State.TailBossPattern, retracted, turn));
            events.Add(new CombatTailBossPatternStateEvent(retracted, late, loss));
            var forged = CombatCommandComposition.WithEvents(settled, events)
                .WithFinalState(settled.FinalState.With(tailBossPattern: late));
            CombatChangeEvidenceReader.ReadAll(forged);
            TerrainShatterEvidenceValidator.Validate(forged);
            var error = Assert.Throws<InvalidOperationException>(() => TailSweepEvidenceValidator.Validate(forged));
            Assert.That(error.Message, Does.Contain("회수 전에 정산된"));
        }

        [Test]
        public void CircleAndFiveDirectionsUseTheBodyBounds()
        {
            var boss = Input().Characters.Single(c => c.EntityId == BossId);
            var geometry = new TailSweepGeometry(boss, 6);
            Assert.That(geometry.Center, Is.EqualTo(BossCenter));
            Assert.That(geometry.Contains(new CellCoord(5, 0)), Is.True);
            Assert.That(geometry.Contains(new CellCoord(6, 0)), Is.False);
            Assert.That(geometry.Contains(new CellCoord(4, 5)), Is.False);
            Assert.That(geometry.Step(new CellCoord(3, 5)), Is.EqualTo(new CellCoord(-1, 0)));
            Assert.That(geometry.Step(new CellCoord(7, 6)), Is.EqualTo(new CellCoord(1, 0)));
            Assert.That(geometry.Step(new CellCoord(4, 4)), Is.EqualTo(new CellCoord(0, -1)));
            Assert.That(geometry.Step(new CellCoord(3, 4)), Is.EqualTo(new CellCoord(-1, -1)));
            Assert.That(geometry.Step(new CellCoord(7, 4)), Is.EqualTo(new CellCoord(1, -1)));
        }

        [TestCase("survives")]
        [TestCase("immune")]
        [TestCase("dies")]
        public void FartherUnitChangesTheNearerUnitsCurrentBlocker(string farResult)
        {
            var far = CombatCommandTestData.Character(3, EntityKey.Unit_Demon, FormerTail, Owner.Player)
                .WithHealth(new HealthStateSnapshot(farResult == "dies" ? 1 : 100, 100));
            var result = Execute(Input(exposed: false, additional: new[] { far }, immune: farResult == "immune"));
            var final = CombatCommandComposition.Project(result);
            var near = final.Characters.Single(c => c.EntityId == new EntityId(1));
            var pushes = result.Events.OfType<CombatTailSweepPushEvent>().Select(e => e.Push).ToArray();
            var hits = result.Events.OfType<CombatTailSweepHitEvent>().Select(e => e.RecipientId);
            Assert.That(hits, Is.EqualTo(new[] { far.EntityId, near.EntityId }));
            Assert.That(near.Health.CurrentHealth, Is.EqualTo(92));
            Assert.That(near.Anchor.Value.Y, Is.EqualTo(farResult == "immune" ? 4 : 2));
            Assert.That(pushes.Select(p => p.TargetId), Is.EqualTo(farResult == "dies"
                ? new[] { near.EntityId } : new[] { far.EntityId, near.EntityId }));
            if (farResult == "immune")
            {
                Assert.That(pushes[0].Stop, Is.EqualTo(AttackKnockbackStop.Immune));
                Assert.That(final.Characters.Single(c => c.EntityId == far.EntityId).Health.CurrentHealth, Is.EqualTo(92));
                Assert.That(pushes[1].Stop, Is.EqualTo(AttackKnockbackStop.Blocked));
            }
        }

        [Test]
        public void EqualDistancePushesUseCreationOrderAndDiagonalsTakeTwoSteps()
        {
            var left = CombatCommandTestData.Character(4, EntityKey.Unit_Akimbo, new CellCoord(3, 4), Owner.Player);
            var right = CombatCommandTestData.Character(3, EntityKey.Unit_Akimbo, new CellCoord(7, 4), Owner.Player);
            var result = Execute(Input(additional: new[] { left, right }));
            var push = result.Events.OfType<CombatTailSweepPushEvent>().Select(e => e.Push).ToArray();
            Assert.That(push.Select(e => e.TargetId), Is.EqualTo(new[] { right.EntityId, left.EntityId, new EntityId(1) }));
            Assert.That(push[0].Path, Is.EqualTo(new[] { new CellCoord(8, 3), new CellCoord(9, 2) }));
            Assert.That(push[1].Path, Is.EqualTo(new[] { new CellCoord(2, 3), new CellCoord(1, 2) }));
        }

        [Test]
        public void EnemyOutsideFriendlyFireStillBlocksTheSurvivor()
        {
            var enemy = CombatCommandTestData.Character(3, EntityKey.Unit_Demon, FormerTail, Owner.Enemy);
            var result = Execute(Input(exposed: false, additional: new[] { enemy }));
            Assert.That(result.Events.OfType<CombatTailSweepHitEvent>().Select(hit => hit.RecipientId),
                Is.EqualTo(new[] { new EntityId(1) }));
            Assert.That(result.Events.OfType<CombatTailSweepPushEvent>().Single().Push.Stop, Is.EqualTo(AttackKnockbackStop.Blocked));
            Assert.That(CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == enemy.EntityId).Anchor,
                Is.EqualTo(FormerTail));
        }

        [Test]
        public void DamageReactionCanMoveASurvivorWithoutChangingItsCapturedDirection()
        {
            var carrier = CombatCommandTestData.Character(4, EntityKey.Unit_Akimbo, new CellCoord(2, 6), Owner.Player)
                .WithHealth(new HealthStateSnapshot(1, 100));
            var survivor = CombatCommandTestData.Character(5, EntityKey.Unit_Akimbo, new CellCoord(3, 5), Owner.Player);
            var bomb = new ThornBombSnapshot(1, BossId, Owner.Enemy, carrier.EntityId, CellCoord.Zero, 10, 50, 6);
            var result = Execute(Input(additional: new[] { carrier, survivor }, bomb: bomb));
            var push = result.Events.OfType<CombatTailSweepPushEvent>().Single(e => e.Push.TargetId == survivor.EntityId);
            Assert.That(push.Push.StartAnchor, Is.Not.EqualTo(survivor.Anchor));
            Assert.That(push.Push.StartAnchor.Y, Is.LessThan(5));
            Assert.That(push.Push.Step, Is.EqualTo(CellCoord.Left));
            Assert.That(result.Events.OfType<CombatTailSweepHitEvent>().Count(hit => hit.RecipientId == survivor.EntityId),
                Is.EqualTo(1));
        }

        [TestCase(52)]
        [TestCase(3)]
        public void ReflectionReservesTheNextSweepOrEndsTheBattleBeforeAnyPush(int bossHp)
        {
            var far = CombatCommandTestData.Character(3, EntityKey.Unit_Akimbo, FormerTail, Owner.Player);
            var result = Execute(Input(exposed: false, additional: new[] { far }, heart: true, bossHp: bossHp));
            Assert.That(result.Events.OfType<CombatArtifactEvent>().Single(e => e.Reflection != null).Reflection.StruckAllyId,
                Is.EqualTo(far.EntityId));
            var final = result.FinalState.TailBossPattern;
            if (bossHp == 3)
            {
                Assert.That(result.Events.OfType<CombatOutcomeEvent>().Count(), Is.EqualTo(1));
                Assert.That(result.Events.OfType<CombatTailSweepHitEvent>().Count(), Is.EqualTo(1));
                Assert.That(result.Events.OfType<CombatTailSweepPushEvent>(), Is.Empty);
                Assert.That(final.Phase, Is.EqualTo(TailBossPatternPhase.Finished));
                Assert.That(final.PendingSweep, Is.False);
            }
            else
            {
                Assert.That(result.Events.OfType<CombatTailSweepEvent>().Count(), Is.EqualTo(1));
                Assert.That(final.ConsumedThresholdMask, Is.EqualTo(3));
                Assert.That(final.PendingSweep, Is.True);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReflectionMustFollowItsHitBeforePushOrBattleEnd(bool lethalReflection)
        {
            var result = Execute(Input(heart: true, bossHp: lethalReflection ? 3 : 100));
            var reflection = result.Events.OfType<CombatArtifactEvent>().Single(e => e.Reflection != null);
            CombatEvent boundary = lethalReflection ? result.Events.OfType<CombatOutcomeEvent>().Single() :
                result.Events.OfType<CombatTailSweepPushEvent>().First().Steps.First();
            var events = result.Events.ToList();
            events.Remove(reflection);
            events.Insert(events.IndexOf(boundary) + 1, reflection);
            var forged = CombatCommandComposition.WithEvents(result, events);
            Assert.Throws<InvalidOperationException>(() => TailSweepEvidenceValidator.Validate(forged));
        }

        [Test]
        public void ASecondReflectionAfterPushCannotReuseTheSweepGroup()
        {
            var result = Execute(Input(heart: true));
            var reflection = result.Events.OfType<CombatArtifactEvent>().Single(e => e.Reflection != null);
            var duplicate = new CombatArtifactEvent(reflection.Activations, reflection.Reflection);
            var forged = CombatCommandComposition.WithEvents(result, result.Events.Append(duplicate).ToArray());
            Assert.Throws<InvalidOperationException>(() => TailSweepEvidenceValidator.Validate(forged));
        }

        [Test]
        public void LethalTurnStartReactionCancelsThePendingSweepInTheNormalCoordinator()
        {
            var enemy = CombatCommandTestData.Character(7, EntityKey.Unit_Demon, new CellCoord(9, 0), Owner.Enemy);
            var bomb = new ThornBombSnapshot(1, enemy.EntityId, Owner.Enemy, BossId, CellCoord.Zero, 10, 50, 4);
            var result = Execute(Input(bossHp: 4, immune: true, additional: new[] { enemy }, bomb: bomb));
            Assert.That(result.Events.OfType<CombatThornBombDetonatedEvent>().Count(), Is.EqualTo(1));
            Assert.That(result.Events.OfType<CombatOutcomeEvent>().Count(), Is.EqualTo(1));
            Assert.That(result.Events.OfType<CombatTailSweepEvent>(), Is.Empty);
            Assert.That(result.FinalState.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Finished));
            Assert.That(result.FinalState.TailBossPattern.PendingSweep, Is.False);
            Assert.That(result.FinalState.TailBossPattern.LockedCenter, Is.Null);
        }

        [Test]
        public void StandaloneObstacleSettlementContributesToThePinnedBossReservation()
        {
            var barrel = ObstacleReactionTests.Barrel(52, new CellCoord(3, 6), 1, 10);
            var input = Input(pending: false, bossHp: 82, mask: 0, barrel: barrel);
            var result = ObstacleCommandCalculator.DetonatePowderBarrel(input, barrel.Structure.EntityId,
                new CombatDamageOrigin(barrel.Structure.Anchor, new EntityId(1)), Rules);
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
            Assert.That(result.FinalState.Structures.Single().IsDestroyed, Is.True);
            Assert.That(result.FinalState.TailBossPattern.ConsumedThresholdMask, Is.EqualTo(1));
            Assert.That(result.FinalState.TailBossPattern.PendingSweep, Is.True);
            Assert.That(result.Events.OfType<CombatTailSweepEvent>(), Is.Empty);
        }

        private static CombatCommandTransition Execute(CombatCommandInput input)
        {
            var result = CombatCommandCalculator.Advance(input, Rules);
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
            TailSweepEvidenceValidator.Validate(result);
            return result;
        }

        private static CombatCommandInput Input(bool pending = true, bool exposed = true, CellCoord? tail = null,
            MovementTileFact[] terrain = null, CharacterCombatFacts[] additional = null, bool heart = false,
            int bossHp = 100, bool immune = false, ThornBombSnapshot bomb = null, uint mask = 1,
            (StructureCombatFacts Structure, ObstacleContentProfile Profile)? barrel = null)
        {
            var seed = CombatCommandTestData.Input(empty: true);
            var body = Enumerable.Range(5, 3).SelectMany(y => Enumerable.Range(4, 3).Select(x => new CellCoord(x, y))).ToArray();
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, BossCenter, Owner.Enemy)
                .WithPlacement(CharacterRuntimeArea.Field, null, BossCenter, Rotation4.R0, body)
                .WithHealth(new HealthStateSnapshot(bossHp, 100));
            var player = CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo, new CellCoord(5, 4), Owner.Player);
            var main = CombatCommandTestData.Character(10, EntityKey.Unit_MainCharacter, CellCoord.Zero, Owner.Player, main: true);
            var characters = new[] { boss, player, main }.Concat(additional ?? Array.Empty<CharacterCombatFacts>()).ToArray();
            var owned = characters.Where(c => c.OwnedId.HasValue).Select(c =>
                new OwnedCharacterRecord(c.OwnedId.Value, c.CharacterKey, c.OwnershipRole.Value)).ToArray();
            var environment = new MovementEnvironmentFacts(terrain ?? Array.Empty<MovementTileFact>());
            var bindings = new EnvironmentSemanticBindings(environment.Tiles.Select(t => t.Id).ToArray(),
                Array.Empty<long>(), barrel.HasValue ? new[] { barrel.Value.Structure.EntityId } : Array.Empty<EntityId>());
            var structures = barrel.HasValue ? new[] { barrel.Value.Structure } : Array.Empty<StructureCombatFacts>();
            var state = new CombatCommandState(11, 8, CombatFlowPhase.Automatic, structures,
                new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.StartingEnemy, 3), environment,
                EnvironmentProgressFacts.Initial(environment), objective: BattleObjective.DesignatedBoss(BossId),
                thornBombs: bomb == null ? null : new ThornBombStateSet(2, new[] { bomb }),
                tailBossPattern: new TailBossPatternState(BossId, TailBossPatternPhase.Exposed,
                    exposed ? tail ?? FormerTail : null, mask, pending, 3));
            var battle = new CombatBattleFacts(8, 1, 2, 0, Array.Empty<CharacterInstanceId>(), 0, tailBossPatternSpec: Spec);
            var profiles = seed.Profiles.Select(profile => immune && profile.Definition.Key == EntityKey.Unit_Demon
                ? new CombatAttackProfile(new UnitSpec(EntityKey.Unit_Demon, UnitRole.Regular, 1, 1, new[] { CellCoord.Zero }, 100,
                    MoveMethod.LiftAndPlace, 1, CategoryKey.Main, 1, 0, 1, Array.Empty<TraitSpec>(),
                    behavior: new UnitBehaviorSpec(true, true, true)), profile.Method)
                : profile).ToArray();
            return new CombatCommandInput(0, CombatCommandKind.StartControllerTurn, default, seed.Aim, state,
                characters, profiles, seed.Main, owned, owned.ToDictionary(c => c.Id, c => 0), seed.Souls,
                heart ? ThornHeartTestData.Heart() : seed.Artifacts, battle: battle, battleInstanceId: 1, environmentBindings: bindings,
                processingKind: CombatProcessingKind.Advance, expectedBattleInstanceId: 1, expectedControllerTurnSequence: 3,
                obstacleContents: barrel.HasValue ? new[] { barrel.Value.Profile } : Array.Empty<ObstacleContentProfile>());
        }
    }
}
