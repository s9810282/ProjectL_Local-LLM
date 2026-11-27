using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class SoundWaveImpactTests
    {
        private static readonly EntityId BossId = new(2);
        private const int Column = 3;

        [TestCase(10, 5, 2)]
        [TestCase(12, 5, 2)]
        [TestCase(12, 8, 3)]
        public void AuthoredWaveDamageAndDistanceAreIndependentOfPower(int power, int damage, int distance)
        {
            var input = Input(new[] { Unit(3, 5) }, power: power, damage: damage, distance: distance);
            var result = Execute(input);
            var target = Final(result, 3);
            Assert.That(target.Health.CurrentHealth, Is.EqualTo(100 - damage));
            Assert.That(target.Anchor, Is.EqualTo(new CellCoord(Column, 5 - distance)));
            var loss = result.Events.OfType<CombatCharacterEvent>().Single(e => e.Kind == CombatEventKind.HealthChanged);
            Assert.That(loss.DamageOrigins.Single().CreditedCharacterId, Is.EqualTo(BossId));
            Assert.That(result.Events.OfType<CombatSoundWaveImpactEvent>().Single().Reservation, Is.SameAs(input.State.SoundWave));
            Assert.That(result.Events.OfType<CombatSoundWaveImpactEvent>().Single().BlockedCells, Is.Empty);
            Assert.That(result.FinalState.SoundWave.IsActive, Is.False);
        }

        [TestCase(40, 1, 98)]
        [TestCase(40, 3, 100)]
        public void DefenseThenShieldAbsorbWaveBeforePush(int defense, int shield, int remainingHealth)
        {
            var unit = Unit(3, 4);
            unit = WeaknessExposureDamageTests.Shield(unit.With(stats: unit.Stats.With(physicalDefense: defense)), shield);
            var result = Execute(Input(new[] { unit }));
            Assert.That(Final(result, 3).Health.CurrentHealth, Is.EqualTo(remainingHealth));
            Assert.That(Final(result, 3).Anchor.Value.Y, Is.EqualTo(2));
        }

        [TestCase(100)]
        [TestCase(1)]
        public void HeavyProtectsAlliesAcrossGapsEvenOnLethalHitButEnemyStillMoves(int heavyHp)
        {
            var heavy = Unit(3, 7, heavy: true).WithHealth(new HealthStateSnapshot(heavyHp, 100));
            var result = Execute(Input(new[] { heavy, Unit(4, 4), Unit(5, 3, Owner.Enemy) }));
            Assert.That(Final(result, 3).Health.CurrentHealth, Is.EqualTo(Math.Max(0, heavyHp - 5)));
            if (heavyHp > 5) Assert.That(Final(result, 3).Anchor.Value.Y, Is.EqualTo(7));
            Assert.That((Final(result, 4).Health.CurrentHealth, Final(result, 4).Anchor.Value.Y), Is.EqualTo((95, 4)));
            Assert.That((Final(result, 5).Health.CurrentHealth, Final(result, 5).Anchor.Value.Y), Is.EqualTo((95, 1)));
        }

        [Test]
        public void WallBeforeHeavyProtectsWholeColumnAndStopsExposedUnitsPath()
        {
            var result = Execute(Input(new[] { Unit(3, 8), Unit(4, 5, heavy: true), Unit(5, 3) },
                Terrain(6, StaticTerrainKind.Wall)));
            Assert.That((Final(result, 3).Health.CurrentHealth, Final(result, 3).Anchor.Value.Y), Is.EqualTo((95, 7)));
            Assert.That((Final(result, 4).Health.CurrentHealth, Final(result, 4).Anchor.Value.Y), Is.EqualTo((100, 5)));
            Assert.That((Final(result, 5).Health.CurrentHealth, Final(result, 5).Anchor.Value.Y), Is.EqualTo((100, 3)));
            Assert.That(result.Events.OfType<CombatSoundWaveImpactEvent>().Single().BlockedCells,
                Is.EqualTo(new[] { new CellCoord(Column, 6) }));
        }

        [Test]
        public void BlockedCellIsTheFirstWallOrDebrisPerColumnAndOpenColumnsReachTheEnd()
        {
            var source = Input(new[] { Unit(3, 4) }, Terrain(5, StaticTerrainKind.Wall), columns: new[] { Column, 5, 6 });
            var debris = Stage1DebrisTests.CreateDebris(new EntityId(41), new CellCoord(6, 2));
            var input = source.WithWorld(source.State.With(structures: new[] { debris }), source.Characters,
                source.Main, source.SoulCounts, source.Souls, source.EnvironmentBindings);
            var impact = Execute(input).Events.OfType<CombatSoundWaveImpactEvent>().Single();
            Assert.That(impact.BlockedCells, Is.EqualTo(new[] { new CellCoord(Column, 5), new CellCoord(6, 2) }));
            Assert.That(impact.TryGetBlockedCell(5, out _), Is.False);
            Assert.That(impact.TryGetBlockedCell(6, out var cell) && cell == new CellCoord(6, 2), Is.True);
        }

        [TestCase(3, 1, 2)]
        [TestCase(0, 0, 1)]
        public void AdjacentSurvivorsMoveLowestFirstAndNeverChainPushOrTakeCollisionDamage(int lowest, int finalLow, int finalHigh)
        {
            var result = Execute(Input(new[] { Unit(3, lowest + 1), Unit(4, lowest) }));
            Assert.That((Final(result, 3).Health.CurrentHealth, Final(result, 3).Anchor.Value.Y), Is.EqualTo((95, finalHigh)));
            Assert.That((Final(result, 4).Health.CurrentHealth, Final(result, 4).Anchor.Value.Y), Is.EqualTo((95, finalLow)));
            var moves = result.Events.OfType<CombatCharacterEvent>().Where(e => e.Kind == CombatEventKind.Moved).ToArray();
            if (lowest == 0) Assert.That(moves, Is.Empty);
            else Assert.That(moves.Select(e => e.Final.EntityId.Value), Is.EqualTo(new[] { 4, 4, 3, 3 }));
        }

        [Test]
        public void CasualtyVacatesThePathBeforeTheSurvivorMoves()
        {
            var result = Execute(Input(new[] { Unit(3, 5), Unit(4, 4).WithHealth(new HealthStateSnapshot(1, 100)) }));
            Assert.That(Final(result, 4).Health.IsDead, Is.True);
            Assert.That(Final(result, 3).Anchor.Value.Y, Is.EqualTo(3));
            var order = result.Events.Select(e => e.Kind).ToList();
            Assert.That(order.IndexOf(CombatEventKind.Died), Is.LessThan(order.IndexOf(CombatEventKind.Moved)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeathExplosionSettlesBeforeAnyWavePush(bool attachedBomb)
        {
            var carrier = Unit(4, 4, Owner.Enemy).WithHealth(new HealthStateSnapshot(1, 100));
            ThornBombSnapshot bomb = null;
            if (attachedBomb)
                bomb = new ThornBombSnapshot(1, BossId, Owner.Enemy, carrier.EntityId, CellCoord.Zero, 30, 100, 5);
            else
                carrier = carrier.With(stats: carrier.Stats.With(attackPower: 30,
                    traitStatuses: new TraitStatusSnapshot[] { new SelfDestructTraitStatusSnapshot(1) }));
            var neighbor = Unit(3, 5).WithHealth(new HealthStateSnapshot(8, 100));
            var result = Execute(Input(new[] { neighbor, carrier, Unit(5, 8) }, bomb: bomb, selfDestruct: !attachedBomb));
            var events = result.Events.ToList();
            var death = events.OfType<CombatCharacterEvent>().Single(e => e.Kind == CombatEventKind.Died && e.Final.EntityId == neighbor.EntityId);
            var firstPush = events.OfType<CombatCharacterEvent>().First(e => e.MovementCause?.TraitKey == TraitKey.SoundWave);
            Assert.That(events.IndexOf(death), Is.LessThan(events.IndexOf(firstPush)));
            Assert.That(firstPush.Final.EntityId, Is.EqualTo(new EntityId(5)));
        }

        [Test]
        public void BombRelocationDeterminesWhichSurvivorIsLowestBeforeWavePush()
        {
            var near = Unit(3, 5);
            var distant = CombatCommandTestData.With(Unit(4, 5), position: new CellCoord(6, 5));
            var carrier = Unit(5, 4, Owner.Enemy).WithHealth(new HealthStateSnapshot(1, 100));
            var bomb = new ThornBombSnapshot(1, BossId, Owner.Enemy, carrier.EntityId, CellCoord.Zero, 1, 100, 5);
            var result = Execute(Input(new[] { near, distant, carrier }, bomb: bomb, columns: new[] { Column, 6 }));
            var firstSteps = result.Events.OfType<CombatCharacterEvent>()
                .Where(e => e.MovementCause?.TraitKey == TraitKey.SoundWave).GroupBy(e => e.Final.EntityId)
                .Select(steps => (steps.Key, steps.First().Expected.Anchor.Value.Y));
            Assert.That(firstSteps, Is.EqualTo(new[] { (distant.EntityId, 5), (near.EntityId, 6) }));
        }

        [Test]
        public void LaterEndBoundaryTornadoMayRelocateAWaveSurvivor()
        {
            var storm = TornadoGimmickResolutionTests.Input(count: 1, center: new CellCoord(1, 1), warned: true, height: 12);
            var input = Input(new[] { Unit(3, 5) }, storm: storm);
            var result = CombatTurnCalculator.EndEnemyPhase(input, TornadoEnvironmentTests.Rules);
            var events = result.Events.ToList();
            int close = events.FindIndex(e => e is CombatSoundWaveSettledEvent);
            var thrown = events.OfType<CombatCharacterEvent>().Single(e => e.Kind == CombatEventKind.Relocated && e.Final.EntityId == new EntityId(3));
            Assert.That(events.IndexOf(thrown), Is.GreaterThan(close));
            Assert.That(Final(result, 3).Anchor, Is.EqualTo(thrown.Final.Anchor));
            SoundWaveImpact.ValidateEvidence(result, events.OfType<CombatSoundWaveImpactEvent>().Single());
        }

        [Test]
        public void InterceptedDebrisProtectsWholeColumnAndIsRemovedAfterImpact()
        {
            var source = Input(new[] { Unit(3, 4), Unit(4, 2), Unit(5, 8) });
            var first = Stage1DebrisTests.CreateDebris(new EntityId(41), new CellCoord(Column, 6));
            var second = Stage1DebrisTests.CreateDebris(new EntityId(42), new CellCoord(Column, 3));
            var hqCell = new CellCoord(0, 3);
            var headquarters = new StructureCombatFacts(new EntityId(43), new StructureSpec(EntityKey.Structure_Headquarters,
                1, 1, new[] { CellCoord.Zero }, 20, false, 0), new HealthStateSnapshot(20, 20), hqCell,
                Rotation4.R0, new[] { hqCell }, Owner.Enemy);
            var input = source.WithWorld(source.State.With(structures: new[] { first, second, headquarters }), source.Characters,
                source.Main, source.SoulCounts, source.Souls, source.EnvironmentBindings);
            var result = Execute(input);
            Stage1DebrisPublication.Validate(result, Array.Empty<CellCoord>());
            Assert.That(result.FinalState.Structures.Select(s => s.EntityId), Is.EquivalentTo(new[] { second.EntityId, headquarters.EntityId }));
            Assert.That(result.FinalState.Structures.Single(s => s.EntityId == headquarters.EntityId), Is.SameAs(headquarters));
            Assert.That((Final(result, 3).Health.CurrentHealth, Final(result, 3).Anchor.Value.Y), Is.EqualTo((100, 4)));
            Assert.That((Final(result, 4).Health.CurrentHealth, Final(result, 4).Anchor.Value.Y), Is.EqualTo((100, 2)));
            Assert.That((Final(result, 5).Health.CurrentHealth, Final(result, 5).Anchor.Value.Y), Is.EqualTo((95, 7)));
            Assert.That(result.Events.OfType<CombatSoundWaveImpactEvent>().Single().BlockedCells,
                Is.EqualTo(new[] { new CellCoord(Column, 6) }));
        }

        [Test]
        public void DelayingWaveDebrisCleanupPastEnemyPhaseEndIsRejected()
        {
            var source = Input(new[] { Unit(3, 4) });
            var debris = Stage1Debris.Create(new EntityId(41), new CellCoord(Column, 6));
            var input = source.WithWorld(source.State.With(structures: new[] { debris }), source.Characters,
                source.Main, source.SoulCounts, source.Souls, source.EnvironmentBindings);
            var result = Execute(input);
            var reordered = result.Events.ToList();
            var removal = reordered.OfType<CombatStage1DebrisRemovedEvent>().Single();
            reordered.Insert(reordered.IndexOf(removal), new CombatTurnEvent(CombatEventKind.EnemyPhaseEnded,
                EntityId.Empty, input.State.Turn, input.State.Turn));
            var forged = CombatCommandComposition.WithEvents(result, reordered);
            Assert.Throws<InvalidOperationException>(() => SoundWaveImpact.ValidateEvidence(forged,
                forged.Events.OfType<CombatSoundWaveImpactEvent>().Single()));
        }

        [Test]
        public void PitEndsMovementAtFirstEnteredCell()
        {
            var result = Execute(Input(new[] { Unit(3, 4) }, Terrain(3, StaticTerrainKind.Cliff)));
            Assert.That(Final(result, 3).Health.IsDead, Is.True);
            Assert.That(result.Events.OfType<CombatFallEvent>().Single().Cell, Is.EqualTo(new CellCoord(Column, 3)));
        }

        [TestCase(CombatEventKind.Moved)]
        [TestCase(CombatEventKind.HealthChanged)]
        public void MissingHitOrMovementCannotCloseTheImpact(CombatEventKind kind)
        {
            var result = ResolveSingleTarget();
            var missing = result.Events.First(e => e.Kind == kind);
            var incomplete = result.Events.Where(e => e != missing).ToArray();
            if (kind == CombatEventKind.HealthChanged)
                Assert.Throws<ArgumentException>(() => CombatCommandComposition.WithEvents(result, incomplete));
            else
            {
                var forged = CombatCommandComposition.WithEvents(result, incomplete);
                Assert.Throws<InvalidOperationException>(() => SoundWaveImpact.ValidateEvidence(forged,
                    forged.Events.OfType<CombatSoundWaveImpactEvent>().Single()));
            }
        }

        internal static CombatCommandTransition ResolveSingleTarget() => Execute(Input(new[] { Unit(3, 5) }));

        [Test]
        public void ExtraWaveMoveAfterSettlementIsRejected()
        {
            var result = ResolveSingleTarget();
            var before = Final(result, 3);
            var after = CombatCommandCalculator.Copy(before, before.Health, before.Stats, before.Anchor.Value + CellCoord.Down);
            var extra = new CombatCharacterEvent(CombatEventKind.Moved, before, after, null, null, CombatDamageCause.NumericDamage,
                new CombatMovementCause(CombatMovementAgency.Forced, TraitKey.SoundWave));
            var forged = CombatCommandComposition.WithEvents(result, result.Events.Append(extra).ToArray());
            Assert.Throws<InvalidOperationException>(() => SoundWaveImpact.ValidateEvidence(forged,
                forged.Events.OfType<CombatSoundWaveImpactEvent>().Single()));
        }

        [Test]
        public void WaveEventsCannotPublishThePrePushPosition()
        {
            var result = ResolveSingleTarget();
            var target = Final(result, 3);
            var input = result.Input;
            var original = input.Characters.Single(c => c.EntityId == target.EntityId);
            var projected = CombatCommandComposition.Project(result).Characters.ToDictionary(c => c.EntityId);
            projected[target.EntityId] = target.WithPlacement(original.Area, original.ReserveSlotIndex, original.Anchor,
                original.Rotation, original.OccupiedCells);
            var changes = CombatTurnCalculator.Changed(input, projected, result.FinalState).Characters;
            var forged = new CombatCommandTransition(input, true, string.Empty, changes, result.Field,
                result.FinalState, result.Outcome, events: result.Events, healthExecutions: result.HealthExecutions,
                healthClaims: result.HealthClaims);
            Assert.Throws<InvalidOperationException>(() => SoundWaveImpact.ValidateEvidence(
                forged, result.Events.OfType<CombatSoundWaveImpactEvent>().Single()));
        }

        [Test]
        public void BlockedWaveCannotBeTransplantedToAnOpenBoard()
        {
            var blocked = Input(new[] { Unit(3, 5) }, Terrain(4, StaticTerrainKind.Wall));
            var result = Execute(blocked);
            var open = blocked.WithWorld(blocked.State.With(environment: MovementEnvironmentFacts.Empty),
                blocked.Characters, blocked.Main, blocked.SoulCounts, blocked.Souls, EnvironmentSemanticBindings.Empty);
            var forged = new CombatCommandTransition(open, true, string.Empty, result.Characters, result.Field,
                result.FinalState.With(environment: MovementEnvironmentFacts.Empty), result.Outcome,
                events: result.Events, healthExecutions: result.HealthExecutions, healthClaims: result.HealthClaims);
            Assert.Throws<InvalidOperationException>(() => SoundWaveImpact.ValidateEvidence(
                forged, result.Events.OfType<CombatSoundWaveImpactEvent>().Single()));
        }

        private static CharacterCombatFacts Unit(int id, int y, Owner owner = Owner.Player, bool heavy = false)
        {
            var key = heavy ? EntityKey.Unit_ShotGun : owner == Owner.Player ? EntityKey.Unit_Akimbo : EntityKey.Unit_Demon;
            var unit = CombatCommandTestData.Character(id, key,
                new CellCoord(Column, y), owner);
            return heavy ? unit.With(stats: unit.Stats.With(category: CategorySnapshot.CreateStateless(CategoryKey.Heavy))) : unit;
        }

        private static StaticTerrainFact Terrain(int y, StaticTerrainKind kind) =>
            new(1, new CellCoord(Column, y), kind, true, new[] { Owner.Player, Owner.Enemy });

        private static CombatCommandTransition Execute(CombatCommandInput input)
        {
            var result = SoundWaveImpact.Resolve(input, Array.Empty<IMovementTileRule>());
            CombatHealthEvidenceValidator.Validate(result);
            SoundWaveImpact.ValidateEvidence(result, result.Events.OfType<CombatSoundWaveImpactEvent>().Single());
            return result;
        }

        private static CharacterCombatFacts Final(CombatCommandTransition result, int id) =>
            CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == new EntityId(id));

        private static CombatCommandInput Input(CharacterCombatFacts[] recipients, StaticTerrainFact terrain = null,
            int power = 10, int damage = 5, int distance = 2, ThornBombSnapshot bomb = null,
            bool selfDestruct = false, CombatCommandInput storm = null, int[] columns = null)
        {
            var seed = CombatCommandTestData.Input(empty: true);
            var footprint = (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3) select new CellCoord(x, y)).ToArray();
            var anchor = new CellCoord(2, 9);
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_Stage1Boss, anchor, Owner.Enemy, power);
            boss = boss.With(stats: boss.Stats.With(category: CategorySnapshot.CreateStateless(CategoryKey.Boss),
                    traitStatuses: new TraitStatusSnapshot[] { new SoundWaveTraitStatusSnapshot() }))
                .WithPlacement(CharacterRuntimeArea.Field, null, anchor, Rotation4.R0, footprint.Select(c => c + anchor).ToArray());
            var spec = new UnitSpec(EntityKey.Unit_Stage1Boss, UnitRole.Regular, 3, 3, footprint, 100,
                MoveMethod.LiftAndPlace, 7, CategoryKey.Boss, power, 0, 1, new TraitSpec[] { new SoundWaveTraitSpec(damage, distance) },
                UnitOwnerEligibility.EnemyOnly, behavior: new UnitBehaviorSpec(false, false, true));
            var characters = recipients.Append(boss).Append(seed.Characters.Single(c => c.CharacterKey == EntityKey.Unit_MainCharacter)).ToArray();
            var owned = characters.Where(c => c.OwnedId.HasValue).Select(c =>
                new OwnedCharacterRecord(c.OwnedId.Value, c.CharacterKey, c.OwnershipRole.Value)).ToArray();
            var environment = terrain == null ? MovementEnvironmentFacts.Empty : new MovementEnvironmentFacts(new[] { terrain });
            var state = new CombatCommandState(8, 12, CombatFlowPhase.Automatic, Array.Empty<StructureCombatFacts>(),
                new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.Enemy, 2, completedControllerTurnCount: 1), environment,
                objective: BattleObjective.DesignatedBoss(BossId), soundWave: new SoundWaveReservation(BossId, 1, columns ?? new[] { Column }),
                thornBombs: bomb == null ? null : new ThornBombStateSet(2, new[] { bomb }), gimmicks: storm?.State.Gimmicks);
            var bindings = new EnvironmentSemanticBindings(environment.Tiles.Select(t => t.Id).ToArray(),
                Array.Empty<long>(), Array.Empty<EntityId>());
            var heavyProfile = new CombatAttackProfile(CombatCommandTestData.Spec(EntityKey.Unit_ShotGun, 1, CategoryKey.Heavy),
                UnitSpecTestFactory.DefaultMethod());
            var profiles = seed.Profiles.Select(p => selfDestruct && p.Definition.Key == EntityKey.Unit_Demon
                ? new CombatAttackProfile(CombatCommandTestData.Spec(EntityKey.Unit_Demon, 30, CategoryKey.Main, new SelfDestructTraitSpec(1)), p.Method)
                : p).Append(heavyProfile).Append(new CombatAttackProfile(spec, UnitSpecTestFactory.DefaultMethod())).ToArray();
            return new CombatCommandInput(0, CombatCommandKind.CompleteEnemyTurn, default, seed.Aim, state, characters, profiles,
                seed.Main, owned, owned.ToDictionary(c => c.Id, c => 0), seed.Souls, seed.Artifacts,
                battle: storm?.Battle, battleInstanceId: 1, processingKind: CombatProcessingKind.Advance, environmentBindings: bindings);
        }
    }
}
