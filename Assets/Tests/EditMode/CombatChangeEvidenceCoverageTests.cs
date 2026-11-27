using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class CombatChangeEvidenceCoverageTests
    {
        [Test]
        public void EveryProductionEventTypeHasEvidenceCoverage()
        {
            var types = typeof(CombatEvent).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(CombatEvent).IsAssignableFrom(t));
            var samples = Samples().ToArray();
            Assert.That(samples.Select(s => s.Events[0].GetType()).Distinct(), Is.EquivalentTo(types));
            Assert.That(samples.Select(s => s.Events[0].Kind).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(CombatEventKind))));
            foreach (var sample in samples) AssertSample(sample);
        }

        [TestCaseSource(nameof(Cases))]
        public void ExactEventScope(Sample sample) => AssertSample(sample);

        [Test]
        public void ArtifactPurposeDistinguishesComputationFromMissingHealingCompanion()
        {
            var activation = Activation(new EntityId(1));
            var calculation = new CombatArtifactEvent(new[] { activation }, CombatArtifactPurpose.AttackPowerContribution);
            Assert.That(calculation.Purpose, Is.EqualTo(CombatArtifactPurpose.AttackPowerContribution));
            Assert.That(CombatChangeEvidenceReader.ReadEventShapes(new[] { calculation }).Single().AffectedEntityIds, Is.Empty);
            Assert.Throws<InvalidOperationException>(() => CombatChangeEvidenceReader.ReadEventShapes(new[] {
                new CombatArtifactEvent(new[] { activation }, CombatArtifactPurpose.Healing) }));
            Assert.Throws<InvalidOperationException>(() => CombatChangeEvidenceReader.ReadEventShapes(new[] { new CombatArtifactEvent(new[] { activation }) }));
        }

        private static void AssertSample(Sample sample)
        {
            var evidence = CombatChangeEvidenceReader.ReadEventShapes(sample.Events)[0];
            Assert.That(evidence.Kind, Is.EqualTo(sample.Kind), sample.Name);
            Assert.That(evidence.AffectedEntityIds, Is.EquivalentTo(sample.Actors.Select(id => new EntityId(id))), sample.Name);
            Assert.That(evidence.ChangedSourceCells, Is.EquivalentTo(sample.Cells), sample.Name);
        }

        private static IEnumerable<TestCaseData> Cases() => Samples().Select(s => new TestCaseData(s).SetName("Evidence_" + s.Name));

        public sealed class Sample
        {
            internal string Name;
            internal CombatEvent[] Events;
            internal CombatChangeEvidenceKind Kind;
            internal int[] Actors;
            internal CellCoord[] Cells;
        }

        private static Sample Row(CombatEvent value, CombatChangeEvidenceKind kind, int[] actors,
            CellCoord[] cells = null, params CombatEvent[] companions) => new Sample { Name = value.GetType().Name + "_" + value.Kind,
                Events = new[] { value }.Concat(companions).ToArray(), Kind = kind, Actors = actors, Cells = cells ?? Array.Empty<CellCoord>() };

        private static IEnumerable<Sample> Samples()
        {
            var platform = new MovingPlatformFact(new MovingPlatformSpec(100, 1, PlatformAxis.Horizontal,
                new CellCoord(1, 1), new CellCoord(4, 1), new CellCoord(1, 1), 1));
            var sourceChange = new CombatMovementSourceEvent(platform, new MovingPlatformFact(platform.Spec, new CellCoord(2, 1), 1));
            var passenger = CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo, new CellCoord(1, 1), Owner.Player);
            var passengerMoved = new CombatCharacterEvent(CombatEventKind.Moved, passenger,
                passenger.WithPlacement(passenger.Area, null, new CellCoord(2, 1), passenger.Rotation, new[] { new CellCoord(2, 1) }));
            var platformStep = new CombatPlatformStepEvent(1, 0, 0, PlatformStepKind.Translation, sourceChange,
                new[] { new PlatformPassengerStep(passenger.EntityId, new CellCoord(1, 1), new CellCoord(2, 1), false) }, passengerMoved);
            yield return Row(new CombatPlatformBoundaryEvent(1, new long[] { 100 }),
                CombatChangeEvidenceKind.Lifecycle, Array.Empty<int>());
            yield return Row(platformStep, CombatChangeEvidenceKind.Effect, new[] { 1 }, new[] { new CellCoord(1, 1), new CellCoord(2, 1) });
            yield return Row(new CombatPlatformMotionEvent(1, 0, platform, platformStep.Final, new[] { platformStep }, PlatformMotionStopReason.BudgetConsumed),
                CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { new CellCoord(1, 1), new CellCoord(2, 1) });
            yield return Row(new CombatEnvironmentRandomEvent(42, 1083814273, 2, 1), CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            var vent = FumaroleSettlementTests.SampleActivation();
            yield return Row(vent, CombatChangeEvidenceKind.Effect, new[] { vent.RecipientId.Value }, new[] { vent.Terrain.Cell });
            var pitEntry = new StaticTerrainFact(71, passenger.Anchor.Value, StaticTerrainKind.Quicksand, true, Array.Empty<Owner>());
            var pitExit = new StaticTerrainFact(72, passengerMoved.Final.Anchor.Value, StaticTerrainKind.Quicksand, true, Array.Empty<Owner>());
            var pitMove = new CombatCharacterEvent(CombatEventKind.Moved, passenger, passengerMoved.Final, null, null,
                CombatDamageCause.NumericDamage, CombatMovementCause.ForQuicksand(pitEntry));
            var landing = new QuicksandArrival(passenger.EntityId, Array.Empty<CombatEvent>());
            var pit = new CombatQuicksandEvent(pitEntry, pitExit, pitMove, null, new[] { pitExit.Id }, 0, null, null, new[] { landing });
            yield return Row(pit, CombatChangeEvidenceKind.Effect, new[] { 1 }, new[] { pitEntry.Cell, pitExit.Cell }, pitMove, landing);
            yield return Row(landing, CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            var stormId = new StageGimmickId(1);
            var stormBefore = new TornadoMemberState(31, CellCoord.Zero, 1, TornadoGimmickPhase.Cooldown, 1, null);
            var stormAfter = new TornadoMemberState(31, CellCoord.Zero, 1, TornadoGimmickPhase.Warning, 2, new CellCoord(1, 1));
            yield return Row(new CombatTornadoGimmickEvent(new TornadoGimmickState(stormId, new[] { stormBefore }),
                new TornadoGimmickState(stormId, new[] { stormAfter }), new StageGimmickBoundary(Owner.Player, 1),
                new[] { new TornadoMemberAdvance(stormBefore, stormAfter, 1, new[] { CellCoord.Zero }) }),
                CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { CellCoord.Zero });
            yield return Row(new CombatTornadoCenterEvent(new TornadoContactOrigin(stormId, 31, CellCoord.Zero, 0)),
                CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(new CombatTornadoEntryEvent(stormId, new EntityId(1), CellCoord.Zero),
                CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(new CombatTornadoMemberEvent(stormId, new TornadoMemberAdvance(stormBefore, stormAfter, 1, new[] { CellCoord.Zero })),
                CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(new CombatHaboobEvent(HaboobGimmickStep.Warning,
                new HaboobGimmickState(new StageGimmickId(1), HaboobGimmickPhase.Active, 1, new[] { CellCoord.Zero }),
                new HaboobGimmickState(new StageGimmickId(1), HaboobGimmickPhase.RelocationWarning, 2, new[] { CellCoord.Zero })),
                CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { CellCoord.Zero });
            yield return Row(new CombatRockfallEvent(RockfallGimmickStep.Warning,
                new RockfallGimmickState(new StageGimmickId(1), RockfallGimmickPhase.Cooldown, 2, Array.Empty<CellCoord>()),
                new RockfallGimmickState(new StageGimmickId(1), RockfallGimmickPhase.Warning, 4, new[] { CellCoord.Zero }),
                Array.Empty<EntityId>()), CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { CellCoord.Zero });
            var meteor = new MeteorFootprint(4, 1, new[] { CellCoord.Zero });
            var meteorId = new StageGimmickId(1);
            yield return Row(new CombatMeteorEvent(MeteorGimmickStep.Warning,
                new StageGimmickBoundary(Owner.Player, 2, StageGimmickBoundaryPhase.Warning),
                new MeteorGimmickState(meteorId, 2, Array.Empty<MeteorFootprint>(), Array.Empty<MeteorFlameArea>()),
                new MeteorGimmickState(meteorId, 4, new[] { meteor }, Array.Empty<MeteorFlameArea>()),
                42u, 42u), CombatChangeEvidenceKind.Effect, Array.Empty<int>(), meteor.Cells.ToArray());
            yield return Row(new CombatMeteorImpactEvent(meteorId, meteor, false, new[] { new EntityId(1) }),
                CombatChangeEvidenceKind.Effect, new[] { 1 }, meteor.Cells.ToArray());
            var chain = new LavaChainGimmickState(new StageGimmickId(1), CellCoord.Zero, 2);
            yield return Row(new CombatLavaChainEvent(LavaChainGimmickStep.Warning,
                new StageGimmickBoundary(Owner.Player, 2, StageGimmickBoundaryPhase.Warning), chain,
                new LavaChainGimmickState(chain.Id, chain.HeadCell, 3, true, CellCoord.Right),
                new[] { chain.HeadCell }, 42u, 42u), CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { chain.HeadCell });
            yield return Row(new CombatLavaChainContactEvent(chain.Id, 1, CellCoord.Right, new EntityId(1),
                CellCoord.Right, new CellCoord(1, 1), new CellCoord(1, 1), LavaChainPushFailure.None, true),
                CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            var flame = new WhiteFlameGimmickState(chain.Id, 1, new[] { new WhiteFlameMember(1, CellCoord.Zero) });
            yield return Row(new CombatWhiteFlameEvent(new StageGimmickBoundary(Owner.Player, 1, StageGimmickBoundaryPhase.Warning),
                flame, new WhiteFlameGimmickState(chain.Id, 2, new[] { new WhiteFlameMember(1, CellCoord.Zero, 0, CellCoord.Right) }),
                Array.Empty<WhiteFlameContact>(), 42u, 42u), CombatChangeEvidenceKind.Effect, Array.Empty<int>(),
                new[] { CellCoord.Zero, CellCoord.Right, new CellCoord(2, 0) });
            var eruptionCenter = new CellCoord(1, 1);
            var eruption = new LavaEruptionGimmickState(new StageGimmickId(1), 1, Array.Empty<CellCoord>());
            var warnedEruption = new LavaEruptionGimmickState(eruption.Id, 3, new[] { eruptionCenter });
            yield return Row(new CombatLavaEruptionEvent(LavaEruptionGimmickStep.Warning,
                new StageGimmickBoundary(Owner.Player, 1, StageGimmickBoundaryPhase.Warning), eruption, warnedEruption,
                Array.Empty<CellCoord>(), 42u, 42u), CombatChangeEvidenceKind.Effect, Array.Empty<int>(), warnedEruption.WarningCells.ToArray());
            yield return Row(new CombatLavaEruptionActivationEvent(eruption.Id, new StageGimmickBoundary(Owner.Player, 3),
                Array.Empty<CellCoord>(), new[] { new LavaEruptionTarget(new EntityId(1), eruptionCenter) }),
                CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(new CombatLavaEruptionLaunchEvent(eruption.Id, eruptionCenter, new EntityId(1), eruptionCenter,
                null, eruptionCenter, new HealthStateSnapshot(100, 100), new HealthStateSnapshot(90, 100), 10,
                new LavaEruptionAttackStatus(new EffectOriginKey(EffectOwnerKind.StageGimmick, 1, 70, "lava-eruption"), 200, 1), 0, -1),
                CombatChangeEvidenceKind.Effect, new[] { 1 }, warnedEruption.WarningCells.ToArray());
            var a = CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo, new CellCoord(1, 1), Owner.Player);
            var moved = a.WithPlacement(a.Area, null, new CellCoord(2, 1), a.Rotation, new[] { new CellCoord(2, 1) });
            var hurt = a.WithHealth(new HealthStateSnapshot(90, 100));
            var dead = a.WithHealth(new HealthStateSnapshot(0, 100));
            var origin = new CombatDamageOrigin(new CellCoord(7, 7), new EntityId(7), 1);
            foreach (var kind in new[] { CombatEventKind.Moved, CombatEventKind.Placed, CombatEventKind.Returned,
                CombatEventKind.HealthChanged, CombatEventKind.HealthNormalized, CombatEventKind.Died, CombatEventKind.Relocated })
            {
                var final = kind == CombatEventKind.Died ? dead : kind == CombatEventKind.HealthChanged || kind == CombatEventKind.HealthNormalized ? hurt : moved;
                yield return Row(new CombatCharacterEvent(kind, a, final, tornadoSourceId: kind == CombatEventKind.Relocated ? 1 : (long?)null),
                    kind == CombatEventKind.Moved ? CombatChangeEvidenceKind.OrdinaryMove : kind == CombatEventKind.Returned ? CombatChangeEvidenceKind.Return : CombatChangeEvidenceKind.Effect, new[] { 1 });
            }
            // 재구성: 맞기 전 사실 → 최대 체력 사실 하나로 남는다(체력·사망 사건 없음).
            yield return Row(new CombatCharacterEvent(CombatEventKind.Reconstructed, hurt, a), CombatChangeEvidenceKind.Effect, new[] { 1 });
            var spec = new StructureSpec(EntityKey.Structure_PowderBarrel, 1, 1, new[] { CellCoord.Zero }, 10, false, 0);
            var obstacle = new StructureCombatFacts(new EntityId(5), spec, new ObstacleDurabilitySnapshot(2, 2),
                new CellCoord(4, 4), Rotation4.R0, new[] { new CellCoord(4, 4) });
            var obstacleHit = new CombatObstacleDurabilityEvent(obstacle,
                obstacle.WithObstacleDurability(new ObstacleDurabilitySnapshot(1, 2)), ObstacleDestructionCause.DeliveredHit, origin);
            yield return Row(obstacleHit, CombatChangeEvidenceKind.Effect, new[] { 5 });
            var pillar = PillarTestData.Pillar().Structure;
            var pillarDestroyed = new CombatObstacleDurabilityEvent(pillar,
                pillar.WithObstacleDurability(new ObstacleDurabilitySnapshot(0, 1)), ObstacleDestructionCause.DeliveredHit,
                new CombatDamageOrigin(new CellCoord(1, 3), a.EntityId));
            var pillarReaction = new CombatObstacleReactionEvent(pillar.EntityId, ObstacleContentKind.Pillar,
                ObstacleReactionKind.Destroyed, new CombatDamageOrigin(pillar.Anchor, a.EntityId), 0);
            var impactCell = new CellCoord(5, 3);
            var pillarFall = new CombatPillarFallEvent(pillarDestroyed, pillarReaction, 1, CellCoord.Right,
                new[] { impactCell }, new[] { a.EntityId }, Array.Empty<EntityId>());
            yield return Row(pillarFall, CombatChangeEvidenceKind.Effect, new[] { 51, 1 }, new[] { impactCell });
            yield return Row(new CombatPillarTerrainEvent(pillarFall, null,
                new StaticTerrainFact(99, impactCell, StaticTerrainKind.Wall, true, new[] { Owner.Player, Owner.Enemy })),
                CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { impactCell });
            var structure = new StructureCombatFacts(new EntityId(5), spec, new HealthStateSnapshot(10, 10), new CellCoord(4, 4), Rotation4.R0, new[] { new CellCoord(4, 4) });
            foreach (var hp in new[] { 5, 0 })
                yield return Row(new CombatStructureEvent(structure, new StructureCombatFacts(structure.EntityId, spec,
                    new HealthStateSnapshot(hp, 10), structure.Anchor, structure.Rotation, structure.OccupiedCells)), CombatChangeEvidenceKind.Effect, new[] { 5 });
            var attack = AttackResult.FromFacts(a.EntityId, default, Rotation4.R0,
                new UnitActionUseSettlementSnapshot(a.EntityId, UnitActionUse.Available, UnitActionUse.Attacked),
                new[] { new CellCoord(6, 6) }, Array.Empty<AttackHitResult>(), new AttackCellSelection(new CellCoord(6, 6), new[] { new CellCoord(6, 6) }, Array.Empty<CellCoord>()));
            yield return Row(new CombatAttackEvent(attack), CombatChangeEvidenceKind.Action, new[] { 1 });
            yield return Row(new CombatPlayerSkillAttackEvent(new PlayerSkillAttackResult(a.EntityId, 0, 1,
                Array.Empty<CellCoord>(), Array.Empty<AttackHitResult>())), CombatChangeEvidenceKind.Action, new[] { 1 });
            yield return Row(new CombatRoarEvent(new EntityId(7), null, new[] { new CellCoord(1, 1) }), CombatChangeEvidenceKind.Effect, new[] { 7 });
            yield return Row(new CombatEffectsEvent(new[] { new TraitActivationSnapshot(a.EntityId, null, TraitKey.Leap,
                TraitActivationKind.MovementChanged, 1, new[] { a.EntityId }, new[] { a.Anchor.Value }) }, Array.Empty<CategoryActivationSnapshot>()),
                CombatChangeEvidenceKind.Observation, Array.Empty<int>(), companions: new CombatCharacterEvent(CombatEventKind.Moved, a, moved));
            yield return Row(new CombatTraitStateEvent(a, a.With(stats: a.Stats.With(moveRange: 4))), CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(new CombatHeldEnvironmentEvent(a, a.With(heldEnvironment: new CharacterHeldEnvironmentState(1, true))), CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(new CombatHuntersMarkEvent(a.EntityId, null, new HuntersMarkState(new EntityId(7), Owner.Enemy, 20)), CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(new CombatPullEvent(new AttackPullSnapshot(a.EntityId, a.Anchor.Value, moved.Anchor.Value, new[] { moved.Anchor.Value })), CombatChangeEvidenceKind.Effect, new[] { 1 });
            var sweepCell = new CellCoord(4, 4);
            var sweepTarget = new EntityId(2);
            var sweepOrigin = new EffectOriginKey(EffectOwnerKind.Trait, a.EntityId.Value, (int)TraitKey.DeadHand, "main");
            var sweep = new AttackSweepSnapshot(sweepOrigin, a.EntityId, Rotation4.R0, AttackSweepSide.Right,
                new[] { sweepCell }, new[] { sweepTarget }, new[]
                {
                    new AttackSweepTargetSnapshot(sweepTarget, sweepCell, sweepCell + CellCoord.Right,
                        Array.Empty<CellCoord>(), sweepCell, AttackSweepStop.Immune)
                }, false);
            yield return Row(new CombatSweepEvent(sweep, 1), CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(new CombatFallEvent(a.EntityId, 1, a.Anchor.Value), CombatChangeEvidenceKind.Effect, new[] { 1 });
            var mine = new MineSourceFact(1, new CellCoord(3, 3), 1, 1, true, new[] { Owner.Player });
            var source = new CombatMovementSourceEvent(mine, mine.WithActive(false));
            yield return Row(source, CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { mine.Cell });
            yield return Row(new CombatObjectActivationEvent(mine, a.EntityId), CombatChangeEvidenceKind.Effect, new[] { 1 }, new[] { mine.Cell }, source);
            yield return Row(new CombatObjectCreatedEvent(mine), CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { mine.Cell });
            var tornado = new TornadoSourceFact(2, new CellCoord(3, 3), new[] { Owner.Player });
            yield return Row(new CombatTornadoEvent(tornado, tornado.AfterActivation(new CellCoord(4, 3))), CombatChangeEvidenceKind.Effect,
                Array.Empty<int>(), new[] { new CellCoord(3, 3), new CellCoord(4, 3) });
            var thornBomb = new ThornBombSnapshot(1, a.EntityId, Owner.Player, new EntityId(7), CellCoord.Zero,
                capturedAttackPower: 15, damagePercent: 50, dueControllerTurnSequence: 3);
            yield return Row(new CombatThornBombAttachedEvent(thornBomb), CombatChangeEvidenceKind.Effect, new[] { 7 });
            yield return Row(new CombatThornBombDetonatedEvent(thornBomb, new CellCoord(2, 2), ThornBombTrigger.DueControllerTurn, attackGroup: 1),
                CombatChangeEvidenceKind.Effect, new[] { 7 });
            var shatterCell = new CellCoord(1, 1);
            var wave = new SoundWaveReservation(new EntityId(7), 1, new[] { 1, 2 });
            var stomp = Stage1DebrisTests.Stomp().Events.OfType<CombatStage1StompEvent>().Single();
            yield return Row(stomp, CombatChangeEvidenceKind.Effect, new[] { 2, 100, 101 },
                stomp.Created.Select(s => s.Anchor).ToArray());
            var broken = Stage1DebrisTests.PlayerBreaksDebris().Events.OfType<CombatStage1DebrisRemovedEvent>().Single();
            yield return Row(broken, CombatChangeEvidenceKind.Effect, new[] { 44 }, new[] { new CellCoord(3, 3) });
            yield return Row(new CombatSoundWaveWarningEvent(wave), CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(new CombatSoundWaveImpactEvent(wave), CombatChangeEvidenceKind.Effect, new[] { 7 });
            var settled = SoundWaveImpactTests.ResolveSingleTarget().Events.OfType<CombatSoundWaveSettledEvent>().Single();
            yield return Row(settled, CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            var fireCell = new CellCoord(1, 2);
            var shatter = new CombatTerrainShatterEvent(new EntityId(7), shatterCell, new[] { fireCell }, a.EntityId, new[] { a.EntityId }, 2);
            yield return Row(shatter, CombatChangeEvidenceKind.Effect, new[] { 1, 7 }, new[] { shatterCell, fireCell });
            yield return Row(new CombatTerrainShatterHitEvent(shatter, a.EntityId, new CombatDamageOrigin(shatterCell, shatter.BossId, 2), 0),
                CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(new CombatTerrainShatterLandingEvent(shatter, a.EntityId, new[] { fireCell }, 0, null, null),
                CombatChangeEvidenceKind.Effect, new[] { 1 }, new[] { fireCell });
            yield return Row(new CombatTerrainShatterCliffEvent(shatter, null,
                new StaticTerrainFact(1, shatterCell, StaticTerrainKind.Cliff, true, new[] { Owner.Player, Owner.Enemy })),
                CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { shatterCell });
            var warningStart = new CombatTurnEvent(CombatEventKind.ControllerTurnStarted, default,
                new CombatTurnFacts(StagePhase.Combat, controllerPhase: CombatControllerPhase.StartingPlayer),
                new CombatTurnFacts(StagePhase.Combat, controllerPhase: CombatControllerPhase.Player, controllerTurnSequence: 1));
            yield return Row(new CombatTerrainShatterWarningEvent(warningStart, shatterCell, new[] { fireCell }),
                CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(new CombatThornBombDiscardedEvent(thornBomb), CombatChangeEvidenceKind.Effect, new[] { 7 });
            var soul = new SoulFieldFacts(1, new EffectOriginKey(EffectOwnerKind.Trait, 7, (int)TraitKey.CallOfBlood, "main"), new CellCoord(6, 6), 1, 1);
            var added = new SoulFieldChange(SoulFieldSnapshot.Empty, new SoulFieldSnapshot(2, new[] { soul }));
            yield return Row(new CombatSoulEvent(added), CombatChangeEvidenceKind.Effect, Array.Empty<int>(), new[] { soul.Cell });
            var consumed = new SoulFieldChange(added.Final, new SoulFieldSnapshot(2, Array.Empty<SoulFieldFacts>()));
            var collection = new SoulActionChanges(new CharacterChanges(new[] { new CharacterStateChange(a, a) },
                new[] { new SoulCountChange(a.OwnedId.Value, 0, 1) }), consumed, new long[] { 1 });
            yield return Row(new CombatSoulEvent(consumed, a.EntityId, collection), CombatChangeEvidenceKind.Effect, new[] { 1 }, new[] { soul.Cell });
            yield return Row(new CombatArtifactEvent(new[] { Activation(a.EntityId) }, CombatArtifactPurpose.Healing), CombatChangeEvidenceKind.Effect,
                new[] { 1 }, companions: new CombatCharacterEvent(CombatEventKind.HealthChanged, hurt, a));
            yield return Row(new CombatObstacleReactionEvent(structure.EntityId, ObstacleContentKind.PowderBarrel, ObstacleReactionKind.Hit, origin, 1),
                CombatChangeEvidenceKind.Effect, new[] { 5 }, companions: obstacleHit);
            yield return Row(new CombatGimmickEvent(new RailwayGimmickActivationSnapshot(new StageGimmickId(1), new[] { a.Anchor.Value, new CellCoord(7, 7) }, new[] { a.EntityId })),
                CombatChangeEvidenceKind.Effect, new[] { 1 }, companions: new CombatCharacterEvent(CombatEventKind.Died, a, dead));
            yield return Row(new CombatSummonEvent(new CombatSummonRecord(a.EntityId, new EntityId(7), TraitKey.Necromancy), a), CombatChangeEvidenceKind.Effect, new[] { 1 });
            var reinforced = CombatCommandTestData.Character(8, EntityKey.Unit_Demon, new CellCoord(4, 3),
                Owner.Enemy, actionUse: UnitActionUse.Deferred);
            yield return Row(new CombatReinforcementEvent(new EntityId(7), new NexusReinforcementRecord(reinforced.EntityId, 0),
                reinforced), CombatChangeEvidenceKind.Effect, new[] { 8 });
            yield return Row(new CombatItemEvent(1, a.EntityId, a.EntityId, ItemEventStage.AfterDamage, ItemEventReason.DuplicateEffect, 0, 1, null, CombatDamageKind.OrdinaryAttack, ItemActivationKind.TemporaryEffect), CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(new CombatItemEvent(1, a.EntityId, null, ItemEventStage.Equipment, ItemEventReason.Equipped, 0, null, 1), CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(new CombatItemEvent(1, a.EntityId, null, ItemEventStage.Lifecycle, ItemEventReason.Death, 0, 1, null), CombatChangeEvidenceKind.Effect, new[] { 1 });
            var barrierOrigin = new EffectOriginKey(EffectOwnerKind.Item, a.EntityId.Value, 74, "Chest");
            var charged = a.WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { new BarrierChargeStatus(barrierOrigin, 1) }));
            var spent = new CombatTraitStateEvent(charged, a, new CombatDamageOrigin(a.Anchor, null, 1));
            yield return Row(new CombatBarrierChargeConsumedEvent(spent, barrierOrigin, 10), CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(CombatExperienceEvent.Earned(new EntityId(7), a.EntityId, 10), CombatChangeEvidenceKind.Effect, new[] { 1 });
            var owned = new OwnedCharacterRecord(a.OwnedId.Value, a.CharacterKey, a.OwnershipRole.Value);
            var grown = new OwnedCharacterRecord(a.OwnedId.Value, a.CharacterKey, a.OwnershipRole.Value, 1, 10);
            yield return Row(CombatExperienceEvent.Applied(a.EntityId, new OwnedCharacterChange(owned, grown), 10, 0), CombatChangeEvidenceKind.Effect, new[] { 1 });
            foreach (var kind in new[] { CombatEventKind.CombatEntered, CombatEventKind.ControllerTurnStarted, CombatEventKind.PlayerTurnEnded, CombatEventKind.EnemyPhaseEnded })
                yield return Row(new CombatTurnEvent(kind, default, new CombatTurnFacts(StagePhase.Deployment),
                    new CombatTurnFacts(StagePhase.Combat, controllerPhase: CombatControllerPhase.Player, controllerTurnSequence: 1)), CombatChangeEvidenceKind.Lifecycle, Array.Empty<int>());
            yield return Row(new CombatOutcomeEvent(new StageOutcomeSnapshot(StageOutcome.Victory, StageOutcomeReason.EnemyHeadquartersDestroyed)), CombatChangeEvidenceKind.Lifecycle, Array.Empty<int>());
            var bossId = new EntityId(7);
            var bossOutcome = new CombatOutcomeEvent(new StageOutcomeSnapshot(StageOutcome.Victory, StageOutcomeReason.DesignatedBossDefeated));
            yield return Row(new CombatTailBossPatternStateEvent(new TailBossPatternState(bossId),
                new TailBossPatternState(bossId, TailBossPatternPhase.Finished), bossOutcome),
                CombatChangeEvidenceKind.Effect, new[] { 7 });
            var retraction = new CombatTailBossPatternStateEvent(
                new TailBossPatternState(bossId, TailBossPatternPhase.Exposed, consumedThresholdMask: 1, pendingSweep: true),
                new TailBossPatternState(bossId, consumedThresholdMask: 1, lastProcessedControllerTurnSequence: 1), warningStart);
            var roarResult = Stage1RoarTests.Example();
            var roarImpact = roarResult.Events.OfType<CombatStage1RoarImpactEvent>().Single();
            yield return Row(new CombatStage1RoarWarningEvent(roarImpact.Reservation), CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            yield return Row(roarImpact, CombatChangeEvidenceKind.Effect, new[] { roarImpact.Reservation.BossId.Value });
            yield return Row(roarResult.Events.OfType<CombatStage1RoarSettledEvent>().Single(), CombatChangeEvidenceKind.Observation, Array.Empty<int>());
            var tailSweep = new CombatTailSweepEvent(retraction, shatterCell, 2,
                new[] { new TailSweepTarget(a.EntityId, fireCell, CellCoord.Down) },
                new[] { new TailSweepCell(fireCell, CellCoord.Down) });
            yield return Row(tailSweep, CombatChangeEvidenceKind.Effect, new[] { 7 });
            yield return Row(new CombatTailSweepHitEvent(tailSweep, a.EntityId,
                new CombatDamageOrigin(shatterCell, bossId, 2), 1), CombatChangeEvidenceKind.Effect, new[] { 1 });
            yield return Row(new CombatTailSweepPushEvent(tailSweep,
                new AttackKnockbackSnapshot(a.EntityId, AttackKnockbackTargetKind.Character, fireCell, CellCoord.Down, 2,
                    new[] { shatterCell }, AttackKnockbackStop.Blocked), Array.Empty<CombatCharacterEvent>()),
                CombatChangeEvidenceKind.Effect, new[] { 1 }, new[] { shatterCell });
        }

        private static ArtifactActivationSnapshot Activation(EntityId target) => new ArtifactActivationSnapshot(
            new EffectOriginKey(EffectOwnerKind.Artifact, 1, 1, "authored-entry"), target, 10, 10);
    }
}
