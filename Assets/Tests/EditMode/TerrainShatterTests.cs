using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class TerrainShatterTests
    {
        private static readonly EntityId BossId = new(2);
        private static readonly CellCoord Center = new(3, 3);
        private static readonly IMovementTileRule[] Rules = Array.Empty<IMovementTileRule>();
        private static readonly TailBossPatternSpec Spec = new(10, 5, 8, 6, 2,
            new[] { 80, 50, 30, 10 }, new[] { 0, 1 }, false, 4, 1);

        [Test]
        public void WarningScoresPlayersAndUsesTopThenLeftForTies()
        {
            var state = State(8, 8);
            var players = new[]
            {
                CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo, new CellCoord(1, 3), Owner.Player),
                CombatCommandTestData.Character(3, EntityKey.Unit_Akimbo, new CellCoord(5, 5), Owner.Player),
                CombatCommandTestData.Character(4, EntityKey.Unit_Akimbo, new CellCoord(2, 5), Owner.Player),
            };

            var center = TerrainShatterGeometry.SelectCenter(state, players, EnvironmentSemanticBindings.Empty, Spec);

            Assert.That(center, Is.EqualTo(new CellCoord(2, 5)));
            Assert.That(state.EnvironmentProgress.RandomState, Is.EqualTo(EnvironmentProgressFacts.InitialRandomState));
        }

        [Test]
        public void WarningRequiresLegalLandingAndOnlyClipsFireAtBoardEdges()
        {
            var state = State(2, 2);
            Assert.That(TerrainShatterGeometry.SelectCenter(state, Array.Empty<CharacterCombatFacts>(),
                EnvironmentSemanticBindings.Empty, Spec), Is.Null);

            var corner = new CellCoord(0, 2);
            Assert.That(TerrainShatterGeometry.FireCells(State(8, 8), corner), Is.EquivalentTo(new[]
            {
                new CellCoord(0, 1), new CellCoord(1, 1), new CellCoord(1, 2), new CellCoord(0, 3), new CellCoord(1, 3)
            }));
            Assert.That(TerrainShatterGeometry.LandingCells(State(8, 8), Array.Empty<CharacterCombatFacts>(),
                EnvironmentSemanticBindings.Empty, new CellCoord(3, 3)).Count, Is.EqualTo(16));
        }

        [Test]
        public void WarningExcludesBodyWallsAndCliffsAndTheLandingExcludesSpecialFloor()
        {
            var bodyCell = new CellCoord(3, 3);
            var wall = new StaticTerrainFact(1, new CellCoord(4, 3), StaticTerrainKind.Wall, true, new[] { Owner.Player });
            var cliff = new StaticTerrainFact(2, new CellCoord(5, 3), StaticTerrainKind.Cliff, true, new[] { Owner.Player });
            var state = State(8, 8, environment: new MovementEnvironmentFacts(new[] { wall, cliff }));
            var bindings = new EnvironmentSemanticBindings(new long[] { 1, 2 }, Array.Empty<long>(), Array.Empty<EntityId>());
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, bodyCell, Owner.Enemy);
            var characters = new[] { boss };

            foreach (var cell in new[] { bodyCell, wall.Cell, cliff.Cell, new CellCoord(4, 1) })
                Assert.That(TerrainShatterGeometry.IsCenterEligible(state, characters, bindings, Spec, cell), Is.False, cell.ToString());
            var landings = TerrainShatterGeometry.LandingCells(state, characters, bindings, new CellCoord(5, 5));
            Assert.That(landings.Intersect(new[] { bodyCell, wall.Cell, cliff.Cell }), Is.Empty);
        }

        private static CombatCommandState State(int width, int height, MovementEnvironmentFacts environment = null) =>
            new(width, height, CombatFlowPhase.PlayerInput, Array.Empty<StructureCombatFacts>(), environment: environment,
                objective: BattleObjective.DesignatedBoss(BossId), tailBossPattern: new TailBossPatternState(BossId));

        [TestCase(StaticTerrainKind.Wall)]
        [TestCase(StaticTerrainKind.Cliff)]
        public void InvalidatedWarningCancelsEveryEffectAndKeepsPendingCycle(StaticTerrainKind blocker)
        {
            var terrain = new StaticTerrainFact(1, Center, blocker, true, new[] { Owner.Player, Owner.Enemy });
            AssertCancellation(Start(EnemyInput(terrain: new[] { terrain }, centerOccupied: false)));
        }

        [Test]
        public void StructurePlatformAndSolidGimmickAtLockedCenterCancelWithoutRetargeting()
        {
            var definition = new StructureSpec(EntityKey.Structure_Headquarters, 1, 1, new[] { CellCoord.Zero }, 20, false, 0);
            var structure = new StructureCombatFacts(new EntityId(50), definition, new HealthStateSnapshot(20, 20),
                Center, Rotation4.R0, new[] { Center });
            AssertCancellation(Start(EnemyInput(structure: structure, centerOccupied: false)));
            var platform = new MovingPlatformFact(new MovingPlatformSpec(1, 1, PlatformAxis.Horizontal,
                new CellCoord(2, 3), new CellCoord(5, 3), Center, 1));
            AssertCancellation(Start(EnemyInput(terrain: new[] { platform }, centerOccupied: false)));
            var lava = new LavaChainGimmickState(new StageGimmickId(1), Center, 4);
            AssertCancellation(Start(EnemyInput(gimmick: lava, centerOccupied: false)));
        }

        private static void AssertCancellation(CombatCommandTransition start)
        {
            var cancelled = TailBossPatternCalculator.AfterTurnStart(start, Rules);
            var final = cancelled.FinalState.TailBossPattern;
            Assert.That(final.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
            Assert.That(final.LockedCenter, Is.Null);
            Assert.That(final.PendingSweep, Is.True);
            Assert.That(final.LastProcessedControllerTurnSequence, Is.EqualTo(2));
            Assert.That(cancelled.Events, Is.EqualTo(start.Events.Concat(cancelled.Events.OfType<CombatTailBossPatternStateEvent>())));
            Assert.That(cancelled.FinalState.EnvironmentProgress.SameValues(start.FinalState.EnvironmentProgress), Is.True);
            TerrainShatterEvidenceValidator.Validate(cancelled);
        }

        [Test]
        public void OneLandingKeepsTheSeedAndShatteredCliffCanBeFilled()
        {
            var allowed = new CellCoord(1, 3);
            var ring = TerrainShatterGeometry.LandingCells(State(8, 8), Array.Empty<CharacterCombatFacts>(),
                EnvironmentSemanticBindings.Empty, Center);
            var walls = ring.Where(c => c != allowed).Select((c, index) =>
                new StaticTerrainFact(index + 2, c, StaticTerrainKind.Wall, true, new[] { Owner.Player, Owner.Enemy }));
            var weak = new StaticTerrainFact(1, Center, StaticTerrainKind.WeakGround, true, new[] { Owner.Player, Owner.Enemy },
                entryThreshold: 4, entryCount: 1);
            var seed = EnemyInput(terrain: walls.Prepend(weak).ToArray());
            var result = TailBossPatternCalculator.AfterTurnStart(Start(seed), Rules);
            var landing = result.Events.OfType<CombatTerrainShatterLandingEvent>().Single();
            var cliff = result.Events.OfType<CombatTerrainShatterCliffEvent>().Single();
            Assert.That(landing.Destination, Is.EqualTo(allowed));
            Assert.That(landing.ExpectedRandomState, Is.Null);
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(42));
            Assert.That(cliff.Expected, Is.SameAs(weak));
            Assert.That(cliff.Final.Id, Is.EqualTo(weak.Id));
            Assert.That(cliff.Final.FillCliff().Kind, Is.EqualTo(StaticTerrainKind.FilledCliff));
            TerrainShatterEvidenceValidator.Validate(result);
            Assert.That(landing.Candidates, Is.EqualTo(new[] { allowed }));
            var stripped = CombatCommandComposition.WithEvents(result, result.Events.Where(e => e != landing).ToArray());
            Assert.Throws<InvalidOperationException>(() => TerrainShatterEvidenceValidator.Validate(stripped));
        }

        [Test]
        public void TornadoArrivalKeepsTheCenterFreeAndPublishesItsOwnRandomDraw()
        {
            var firstLanding = new CellCoord(1, 3);
            var ring = TerrainShatterGeometry.LandingCells(State(8, 8), Array.Empty<CharacterCombatFacts>(),
                EnvironmentSemanticBindings.Empty, Center);
            var walls = ring.Where(c => c != firstLanding).Select((c, index) =>
                new StaticTerrainFact(index + 1, c, StaticTerrainKind.Wall, true, new[] { Owner.Player, Owner.Enemy })).ToArray();
            var member = new TornadoMemberSpec(101, new[] { Owner.Player, Owner.Enemy }, firstLanding);
            var tornado = new TornadoGimmickSpec(new[] { member });
            var group = new TornadoGimmickState(new StageGimmickId(1), new[] {
                new TornadoMemberState(member.SourceId, firstLanding, 1, TornadoGimmickPhase.Cooldown, 3, null) });
            var seed = EnemyInput(terrain: walls, gimmick: group, gimmickSpec: tornado);

            var result = TailBossPatternCalculator.AfterTurnStart(Start(seed), Rules);

            Assert.That(result.Events.OfType<CombatTerrainShatterLandingEvent>().Single().Destination, Is.EqualTo(firstLanding));
            var thrown = result.Events.OfType<CombatCharacterEvent>().Single(e => e.Kind == CombatEventKind.Relocated);
            Assert.That(thrown.Final.Anchor, Is.Not.EqualTo(Center));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.Not.EqualTo(42));
            Assert.That(result.Events.OfType<CombatTerrainShatterCliffEvent>().Single().Final.Cell, Is.EqualTo(Center));
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [Test]
        public void DamageReactionFreesALandingAndDirectRelocationBypassesImmunity()
        {
            var freed = new CellCoord(5, 3);
            var fireVictim = CombatCommandTestData.Character(4, EntityKey.Unit_Akimbo, new CellCoord(4, 3), Owner.Player)
                .WithHealth(new HealthStateSnapshot(1, 100));
            var ringVictim = CombatCommandTestData.Character(5, EntityKey.Unit_Akimbo, freed, Owner.Player)
                .WithHealth(new HealthStateSnapshot(1, 100));
            var walls = TerrainShatterGeometry.LandingCells(State(8, 8), Array.Empty<CharacterCombatFacts>(),
                EnvironmentSemanticBindings.Empty, Center).Where(cell => cell != freed && cell != new CellCoord(1, 3))
                .Select((cell, index) => new StaticTerrainFact(index + 1, cell, StaticTerrainKind.Wall, true,
                    new[] { Owner.Player, Owner.Enemy })).ToArray();
            var bomb = new ThornBombSnapshot(1, BossId, Owner.Enemy, fireVictim.EntityId, CellCoord.Zero, 10, 50, 4);
            var seed = EnemyInput(terrain: walls, additional: new[] { fireVictim, ringVictim }, bomb: bomb, immune: true);
            Assert.That(TerrainShatterGeometry.LandingCells(seed.State, seed.Characters, seed.EnvironmentBindings, Center)
                .Any(c => c == freed), Is.False);
            var result = TailBossPatternCalculator.AfterTurnStart(Start(seed), Rules);
            var final = CombatCommandComposition.Project(result);
            var landing = result.Events.OfType<CombatTerrainShatterLandingEvent>().Single();
            Assert.That(final.Characters.Single(c => c.EntityId == ringVictim.EntityId).Health.IsDead, Is.True);
            Assert.That(landing.Candidates.Any(c => c == freed), Is.True);
            Assert.That(final.Characters.Single(c => c.EntityId == new EntityId(1)).Anchor, Is.EqualTo(landing.Destination));
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [Test]
        public void BombKnockbackCanVacateTheCenterBeforeLandingSelection()
        {
            var victim = CombatCommandTestData.Character(4, EntityKey.Unit_Akimbo, Center + CellCoord.Right, Owner.Player)
                .WithHealth(new HealthStateSnapshot(1, 100));
            var bomb = new ThornBombSnapshot(1, BossId, Owner.Enemy, victim.EntityId, CellCoord.Zero, 10, 50, 4);
            var input = EnemyInput(additional: new[] { victim }, bomb: bomb);
            var result = TailBossPatternCalculator.AfterTurnStart(Start(input), Rules);

            Assert.That(result.Events.OfType<CombatCharacterEvent>().Any(e => e.Expected.Anchor == Center &&
                e.Final.Anchor != Center && e.MovementCause?.TraitKey == TraitKey.ThornBomb), Is.True);
            Assert.That(result.Events.OfType<CombatTerrainShatterLandingEvent>(), Is.Empty);
            Assert.That(result.Events.OfType<CombatTerrainShatterCliffEvent>().Single().Final.Cell, Is.EqualTo(Center));
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [Test]
        public void LandingReactionCannotPushASurvivorIntoTheCliffCenter()
        {
            var destination = new CellCoord(5, 3);
            var bystander = CombatCommandTestData.Character(4, EntityKey.Unit_Akimbo, new CellCoord(4, 3), Owner.Enemy);
            var bomb = new ThornBombSnapshot(1, BossId, Owner.Enemy, new EntityId(1), CellCoord.Zero, 10, 50, 4);
            var mine = new MineSourceFact(101, destination, 1, 20, true, new[] { Owner.Player, Owner.Enemy });
            var seed = EnemyInput(centerOwner: Owner.Enemy, terrain: WallsExcept(destination), centerHp: 1,
                additional: new[] { bystander }, bomb: bomb, mine: mine);

            var result = CombatCommandCalculator.Advance(seed, new[] { new MineMovementTileRule() });
            Assert.That(result.Events.OfType<CombatThornBombDetonatedEvent>().Single().Trigger, Is.EqualTo(ThornBombTrigger.TargetDeath));
            Assert.That(result.Events.OfType<CombatTerrainShatterCliffEvent>().Single().Final.Cell, Is.EqualTo(Center));
            Assert.That(CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == bystander.EntityId).Anchor,
                Is.EqualTo(bystander.Anchor));
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [Test]
        public void ShieldedPatternHitDetonatesAnAttachedBombBeforeLanding()
        {
            var id = new EntityId(1);
            var seed = EnemyInput(bomb: new ThornBombSnapshot(1, BossId, Owner.Enemy, id, CellCoord.Zero, 10, 50, 4));
            var source = new EffectOriginKey(EffectOwnerKind.Trait, id.Value, (int)TraitKey.Vanguard, "shield");
            var characters = seed.Characters.Select(c => c.EntityId == id
                ? c.WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { new ShieldStatus(source, 30, true, 0) })) : c).ToArray();
            var input = seed.WithWorld(seed.State, characters, seed.Main, seed.SoulCounts, seed.Souls, seed.EnvironmentBindings);

            var result = CombatCommandCalculator.Advance(input, Rules);
            var events = result.Events.ToList();
            var hit = events.OfType<CombatTerrainShatterHitEvent>().First();
            var detonation = events.OfType<CombatThornBombDetonatedEvent>().Single();
            Assert.That(hit.ActualHealthLoss, Is.Zero);
            Assert.That(detonation.Trigger, Is.EqualTo(ThornBombTrigger.AttackHit));
            Assert.That(events.IndexOf(detonation), Is.InRange(events.IndexOf(hit) + 1,
                events.IndexOf(events.OfType<CombatTerrainShatterLandingEvent>().Single()) - 1));
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [Test]
        public void MineHitOnLandingDrainsAnOrdinaryRoarBeforeCliffCreation()
        {
            var destination = new CellCoord(5, 3);
            var mine = new MineSourceFact(101, destination, 1, 1, true, new[] { Owner.Player, Owner.Enemy });
            var bystander = CombatCommandTestData.Character(4, EntityKey.Unit_Demon, new CellCoord(4, 3), Owner.Player);
            var seed = EnemyInput(centerOwner: Owner.Enemy, terrain: WallsExcept(destination),
                additional: new[] { bystander }, mine: mine, centerRoar: true);

            var result = CombatCommandCalculator.Advance(seed, new[] { new MineMovementTileRule() });
            var events = result.Events.ToList();
            var roar = events.OfType<CombatRoarEvent>().Single();
            Assert.That(roar.BossId, Is.EqualTo(new EntityId(1)));
            Assert.That(events.IndexOf(roar), Is.InRange(
                events.IndexOf(events.OfType<CombatTerrainShatterLandingEvent>().Single()) + 1,
                events.IndexOf(events.OfType<CombatTerrainShatterCliffEvent>().Single()) - 1));
            Assert.That(roar.Attack.Value.Knockbacks.Single(push => push.TargetId == bystander.EntityId).Stop,
                Is.EqualTo(AttackKnockbackStop.Blocked));
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [Test]
        public void CenterShieldAbsorbsDamageAndPreservesTheThornHeartContact()
        {
            var seed = EnemyInput(heart: true);
            var original = seed.Characters.Single(c => c.EntityId == new EntityId(1));
            var source = new EffectOriginKey(EffectOwnerKind.Trait, original.EntityId.Value, (int)TraitKey.Vanguard, "shield");
            var shielded = original.WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { new ShieldStatus(source, 30, true, 0) }));
            var input = seed.WithWorld(seed.State, seed.Characters.Select(c => c.EntityId == shielded.EntityId ? shielded : c).ToArray(),
                seed.Main, seed.SoulCounts, seed.Souls, seed.EnvironmentBindings);
            var result = TailBossPatternCalculator.AfterTurnStart(Start(input), Rules);
            var final = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == shielded.EntityId);
            Assert.That(final.Health, Is.EqualTo(shielded.Health));
            Assert.That(final.TraitEffects.ActiveShieldTotal, Is.EqualTo(20));
            Assert.That(result.Events.OfType<CombatArtifactEvent>().Single(e => e.Reflection != null).Reflection.StruckAllyId,
                Is.EqualTo(shielded.EntityId));
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void OnlyCenterReflectsAndReflectedBossDeathStopsLaterPatternWork(bool playerAtCenter, bool lethalReflection)
        {
            var seed = EnemyInput(centerOwner: playerAtCenter ? Owner.Player : Owner.Enemy, heart: true,
                bossHp: lethalReflection ? 3 : 100);
            var result = TailBossPatternCalculator.AfterTurnStart(Start(seed), Rules);
            var artifact = result.Events.OfType<CombatArtifactEvent>().SingleOrDefault(e => e.Reflection != null);
            if (playerAtCenter)
                Assert.That(artifact?.Reflection.StruckAllyId, Is.EqualTo(new EntityId(1)));
            else
                Assert.That(artifact, Is.Null);

            var final = CombatCommandComposition.Project(result);
            var shatter = result.Events.OfType<CombatTerrainShatterEvent>().Single();
            Assert.That(shatter.Center, Is.EqualTo(Center));
            if (lethalReflection)
            {
                Assert.That(result.Outcome.IsStageEnded, Is.True);
                Assert.That(final.State.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Finished));
                Assert.That(result.Events.OfType<CombatTerrainShatterLandingEvent>(), Is.Empty);
                Assert.That(result.Events.OfType<CombatTerrainShatterCliffEvent>(), Is.Empty);
                Assert.That(final.Characters.Single(c => c.OwnedId == seed.MainId).Health.CurrentHealth, Is.EqualTo(100));
            }
            else
            {
                Assert.That(final.Characters.Single(c => c.OwnedId == seed.MainId).Health.CurrentHealth, Is.LessThan(100));
                var occupant = final.Characters.Single(c => c.EntityId == new EntityId(1));
                Assert.That(occupant.Anchor, Is.Not.EqualTo(Center));
                if (!playerAtCenter) Assert.That(occupant.Health.CurrentHealth, Is.EqualTo(100));
            }
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoLandingFallsAndDamageKilledCenterSkipsLanding(bool lethalDamage)
        {
            var floor = State(8, 8);
            var blockedRing = TerrainShatterGeometry.LandingCells(floor, Array.Empty<CharacterCombatFacts>(),
                EnvironmentSemanticBindings.Empty, Center).Select((cell, index) =>
                    new StaticTerrainFact(index + 1, cell, StaticTerrainKind.Wall, true, new[] { Owner.Player, Owner.Enemy })).ToArray();
            var seed = EnemyInput(terrain: blockedRing, centerHp: lethalDamage ? 1 : 100);
            var result = TailBossPatternCalculator.AfterTurnStart(Start(seed), Rules);
            var final = CombatCommandComposition.Project(result);
            Assert.That(final.Characters.Single(c => c.EntityId == new EntityId(1)).Health.IsDead, Is.True);
            Assert.That(final.State.EnvironmentProgress.RandomState, Is.EqualTo(seed.State.EnvironmentProgress.RandomState));
            Assert.That(result.Events.OfType<CombatFallEvent>().Count(), Is.EqualTo(lethalDamage ? 0 : 1));
            Assert.That(result.Events.OfType<CombatTerrainShatterCliffEvent>().Single().Final.Cell, Is.EqualTo(Center));
            CombatChangeEvidenceReader.ReadAll(result);
            TerrainShatterEvidenceValidator.Validate(result);
            if (!lethalDamage)
            {
                var landing = result.Events.OfType<CombatTerrainShatterLandingEvent>().Single();
                Assert.That(landing.Candidates, Is.Empty);
                var stripped = CombatCommandComposition.WithEvents(result, result.Events.Where(e => e != landing).ToArray());
                Assert.Throws<InvalidOperationException>(() => TerrainShatterEvidenceValidator.Validate(stripped));
            }
        }

        [Test]
        public void PreviewDoesNotAdvancePatternAndRepeatedCalculationUsesTheSameSeed()
        {
            var seed = EnemyInput();
            var start = Start(seed);
            var forecast = typeof(CombatCommandInput).GetMethod("ForSkillForecast", BindingFlags.Instance | BindingFlags.NonPublic);
            var observer = Start((CombatCommandInput)forecast.Invoke(seed, new object[] { new PlayerSkillRequest(Array.Empty<CellCoord>()) }));
            Assert.That(TailBossPatternCalculator.AfterTurnStart(observer, Rules), Is.SameAs(observer));
            var first = TailBossPatternCalculator.AfterTurnStart(start, Rules);
            var second = TailBossPatternCalculator.AfterTurnStart(start, Rules);
            Assert.That(first.Events.OfType<CombatTerrainShatterLandingEvent>().Single().Destination,
                Is.EqualTo(second.Events.OfType<CombatTerrainShatterLandingEvent>().Single().Destination));
            Assert.That(first.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(second.FinalState.EnvironmentProgress.RandomState));
            Assert.That(seed.State.EnvironmentProgress.RandomState, Is.EqualTo(42));
        }

        private static CombatCommandTransition Start(CombatCommandInput input) => CombatTurnCalculator.BeginControllerTurn(input, Rules);

        [Test]
        public void HunterSelectionAtTurnStartFeedsTheShatterLandingRandomDraw()
        {
            var secondEnemy = CombatCommandTestData.Character(33, EntityKey.Unit_Demon, new CellCoord(7, 6), Owner.Enemy);
            var input = TraitCombatFixtures.Equip(EnemyInput(additional: new[] { secondEnemy }), EntityKey.Unit_Akimbo,
                new HunterTraitSpec(2, 3));
            var result = TailBossPatternCalculator.AfterTurnStart(Start(input), Rules);
            var hunter = result.Events.OfType<CombatEffectsEvent>().Single(e =>
                e.Traits.Any(t => t.TraitActivationKind == TraitActivationKind.HunterTargetSelected));
            var landing = result.Events.OfType<CombatTerrainShatterLandingEvent>().Single();
            Assert.That(landing.ExpectedRandomState, Is.Not.EqualTo(input.State.EnvironmentProgress.RandomState));
            Assert.DoesNotThrow(() => TerrainShatterEvidenceValidator.Validate(result));
            var withoutDraw = new CombatEffectsEvent(hunter.Traits, hunter.Categories);
            var forged = CombatCommandComposition.WithEvents(result, result.Events.Select(e =>
                ReferenceEquals(e, hunter) ? withoutDraw : e).ToArray());
            Assert.Throws<InvalidOperationException>(() => TerrainShatterEvidenceValidator.Validate(forged));
        }

        private static StaticTerrainFact[] WallsExcept(CellCoord open) =>
            TerrainShatterGeometry.LandingCells(State(8, 8), Array.Empty<CharacterCombatFacts>(),
                EnvironmentSemanticBindings.Empty, Center).Where(cell => cell != open)
                .Select((cell, index) => new StaticTerrainFact(index + 1, cell, StaticTerrainKind.Wall, true,
                    new[] { Owner.Player, Owner.Enemy })).ToArray();

        private static CombatCommandInput EnemyInput(Owner centerOwner = Owner.Player, bool heart = false, int bossHp = 100,
            MovementTileFact[] terrain = null, int centerHp = 100, StructureCombatFacts structure = null, bool centerOccupied = true,
            CharacterCombatFacts[] additional = null, ThornBombSnapshot bomb = null, bool immune = false,
            StageGimmickState gimmick = null, StageGimmickSpec gimmickSpec = null, MineSourceFact mine = null, bool centerRoar = false)
        {
            var seed = CombatCommandTestData.Input(empty: true);
            var center = CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo,
                centerOccupied ? Center : new CellCoord(3, 4), centerOwner)
                .WithHealth(new HealthStateSnapshot(centerHp, 100));
            if (centerRoar)
                center = CombatCommandTestData.With(center, traits: new TraitStatusSnapshot[]
                    { new RoarTraitStatusSnapshot(0, 1), new KnockbackTraitStatusSnapshot(1) });
            var main = CombatCommandTestData.Character(10, EntityKey.Unit_MainCharacter, new CellCoord(4, 4), Owner.Player, main: true);
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(7, 7), Owner.Enemy)
                .WithHealth(new HealthStateSnapshot(bossHp, 100));
            var ground = terrain ?? Array.Empty<MovementTileFact>();
            var environment = new MovementEnvironmentFacts(mine == null ? ground : ground.Append(mine).ToArray());
            var bindings = new EnvironmentSemanticBindings(ground.Select(t => t.Id).ToArray(),
                mine == null ? Array.Empty<long>() : new[] { mine.Id },
                Array.Empty<EntityId>());
            var state = new CombatCommandState(8, 8, CombatFlowPhase.Automatic,
                structure == null ? Array.Empty<StructureCombatFacts>() : new[] { structure },
                new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.StartingEnemy, 1), environment,
                EnvironmentProgressFacts.Initial(environment, 42), objective: BattleObjective.DesignatedBoss(BossId),
                gimmicks: gimmick == null ? null : new StageGimmickStateSet(new[] { gimmick }),
                tailBossPattern: new TailBossPatternState(BossId, TailBossPatternPhase.Warning, Center, 1, true, 1),
                thornBombs: bomb == null ? null : new ThornBombStateSet(2, new[] { bomb }));
            var battle = new CombatBattleFacts(8, 42, 2, 0, Array.Empty<CharacterInstanceId>(), 0,
                gimmicks: gimmickSpec == null ? null : new[] { gimmickSpec }, tailBossPatternSpec: Spec);
            var characters = new[] { center, main, boss }.Concat(additional ?? Array.Empty<CharacterCombatFacts>()).ToArray();
            var profiles = seed.Profiles.Select(profile => immune && profile.Definition.Key == center.CharacterKey
                ? new CombatAttackProfile(new UnitSpec(center.CharacterKey, UnitRole.Regular, 1, 1, new[] { CellCoord.Zero }, 100,
                    MoveMethod.LiftAndPlace, 1, CategoryKey.Main, 1, 0, 1, Array.Empty<TraitSpec>(),
                    behavior: new UnitBehaviorSpec(true, true, true)), profile.Method)
                : profile).ToArray();
            if (centerRoar)
                profiles = profiles.Select(profile => profile.Definition.Key == center.CharacterKey
                    ? new CombatAttackProfile(CombatCommandTestData.Spec(center.CharacterKey, 5, CategoryKey.Main,
                        new RoarTraitSpec(1), new KnockbackTraitSpec(1)),
                        new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.All, TargetingSplash.None, 0))
                    : profile).ToArray();
            var owned = characters.Where(c => c.OwnedId.HasValue).Select(c =>
                new OwnedCharacterRecord(c.OwnedId.Value, c.CharacterKey, c.OwnershipRole.Value)).ToArray();
            return new CombatCommandInput(0, CombatCommandKind.StartControllerTurn, seed.ActorId, seed.Aim, state,
                characters, profiles, seed.Main, owned, owned.ToDictionary(c => c.Id, c => 0), seed.Souls,
                heart ? ThornHeartTestData.Heart() : seed.Artifacts, battle: battle, battleInstanceId: 1, environmentBindings: bindings,
                processingKind: CombatProcessingKind.Advance, expectedBattleInstanceId: 1, expectedControllerTurnSequence: 1);
        }
    }
}
