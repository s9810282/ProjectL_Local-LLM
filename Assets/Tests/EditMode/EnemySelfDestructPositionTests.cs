using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class EnemySelfDestructPositionTests
    {
        private static readonly CellCoord Landing = CellCoord.Right;
        private static readonly EnemyDecisionSettings Settings = EnemyDecisionReuseParityTests.Tuning(true);

        [TestCase(false, true)]
        [TestCase(true, false)]
        public void HolderAndDeathExplosionForecastShareOneSelfDestructRule(bool unavailable, bool armed)
        {
            // 자폭 위치 평가와 진영 끝 지형 예보의 사망 폭발 판정이 같은 규칙(쓸 수 있는 자폭)을 쓴다.
            // 전에는 예보만 가용성을 보지 않아, Core가 터뜨리지 않는 자폭도 폭발할 수 있다고 봤다.
            var input = CombatCommandTestData.Input();
            TraitStatusSnapshot status = new SelfDestructTraitStatusSnapshot(1);
            if (unavailable) status = status.WithAvailability("unavailable");
            var unit = CombatCommandTestData.With(input.Characters.Single(c => c.EntityId == input.ActorId),
                traits: new[] { status });
            Assert.That(EnemySelfDestructPosition.IsHolder(unit), Is.EqualTo(armed));
            Assert.That(TurnEndTerrainForecast.MayExplodeOnDeath(input.State, unit), Is.EqualTo(armed));
        }

        [TestCase(5, 250)]
        [TestCase(100, 60)]
        public void HolderAddsOnlyTheMovementValueBeforeAndAfterPruning(int hp, int expected)
        {
            var ordinary = Evaluate(Board(hp, false));
            var holder = Evaluate(Board(hp, true));
            Assert.That(holder.cheap - ordinary.cheap, Is.EqualTo(expected));
            Assert.That(holder.terms.Total - ordinary.terms.Total, Is.EqualTo(expected));
            Assert.That(holder.terms.SelfDestructPosition, Is.EqualTo(expected));
            if (hp == 5)
            {
                Assert.That(holder.terms.PlayerRisk, Is.EqualTo(-200));
                Assert.That(holder.action.Path?.Endpoint, Is.EqualTo(Landing));
                Assert.That(ordinary.action.Path?.Endpoint, Is.Not.EqualTo(Landing));
            }
        }

        [Test]
        public void UnusedReconstructionKeepsTheOrdinaryPreference()
        {
            Assert.That(Evaluate(Board(5, true, reconstruct: true)).terms.SelfDestructPosition, Is.EqualTo(60));
            Assert.That(Evaluate(Board(5, true, unavailable: true)).terms.SelfDestructPosition, Is.Zero);
        }

        [Test]
        public void OneFriendlyTwentyHpRecipientCancelsBothPlayerLosses()
        {
            var world = Board(5, true);
            var ally = CombatCommandTestData.Character(23, EntityKey.Unit_Demon, new CellCoord(1, 1), Owner.Enemy)
                .With(health: new HealthStateSnapshot(20, 20), actionUse: UnitActionUse.Attacked);
            ally = ally.With(stats: ally.Stats.With(traitStatuses: new TraitStatusSnapshot[] { new SelfDestructTraitStatusSnapshot(1) }));
            Assert.That(Evaluate(CombatCommandTestData.With(world, world.Characters.Append(ally).ToArray())).terms.SelfDestructPosition, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VentRollsChangeBlastVictimHpWithoutChangingThePlayerRisk(bool transported)
        {
            var world = Board(5, true);
            var far = new CellCoord(7, 7);
            world = CombatCommandTestData.With(world, world.Characters.Select(c => c.EntityId.Value == 10
                ? c.WithPlacement(c.Area, null, far, c.Rotation, new[] { far }) : c).ToArray());
            world = transported ? TurnEndTerrainForecastTests.PitBoard(world, Landing, new CellCoord(3, 0))
                : TurnEndTerrainForecastTests.PitBoard(world);
            var rolls = new[] { new FumaroleRoll(0, 0), new FumaroleRoll(90, 0), new FumaroleRoll(90, 0) };
            var tiles = new MovementEnvironmentFacts(world.State.Environment.Tiles.Select(t => t.Cell == new CellCoord(2, 1)
                ? new StaticTerrainFact(t.Id, t.Cell, StaticTerrainKind.Fumarole, true, new[] { Owner.Player, Owner.Enemy },
                    endOccupancy: TurnEndTerrainDefinition.ForFumarole(rolls)) : t).ToArray());
            world = world.WithWorld(world.State.With(environment: tiles), world.Characters, world.Main, world.SoulCounts, world.Souls, world.EnvironmentBindings);
            var result = Evaluate(world);
            Assert.That((result.terms.SelfDestructPosition, result.terms.PlayerRisk), Is.EqualTo((112L, -200L)));
        }

        [Test]
        public void EqualPositionsGiveNoBonusAndTheCentralHolderAttacks()
        {
            var world = Board(5, true, central: true);
            var result = Evaluate(world);
            Assert.That(result.terms.SelfDestructPosition, Is.Zero);
            Assert.That(result.action.Kind, Is.EqualTo(EnemyDecisionKind.Attack));
        }

        [Test]
        public void UnoccupiedDistantPitsDoNotRemoveAnOrdinaryBlastPosition()
        {
            var world = Board(5, true);
            var ally = CombatCommandTestData.Character(23, EntityKey.Unit_Demon, new CellCoord(7, 5), Owner.Enemy)
                .With(stats: world.Characters.Single(c => c.EntityId == world.ActorId).Stats);
            world = CombatCommandTestData.With(world, world.Characters.Append(ally).ToArray());
            var distantPits = TurnEndTerrainForecastTests.PitBoard(world, new CellCoord(7, 7), new CellCoord(6, 7));
            Assert.That(Evaluate(world).terms.SelfDestructPosition, Is.EqualTo(250));
            Assert.That(Evaluate(distantPits).terms.SelfDestructPosition, Is.EqualTo(250));
        }

        [TestCase(false, 125)]
        [TestCase(true, 250)]
        public void KnownExitsUseTheirOwnExposureAndExchangeOccupancy(bool exchange, int expected)
        {
            var world = Board(5, true);
            // 두 출구 중 하나는 표적 둘 옆이고 다른 하나는 멀다. 교환 시 출구의 표적은 진입 칸으로 옮겨진다.
            var pits = exchange ? new[] { Landing, new CellCoord(2, 0) }
                : new[] { Landing, new CellCoord(3, 0), new CellCoord(7, 7) };
            world = TurnEndTerrainForecastTests.PitBoard(world, pits);
            Assert.That(Evaluate(world).terms.SelfDestructPosition, Is.EqualTo(expected));
        }

        [Test]
        public void ReusedForecastPricesTheCurrentExchangeVictimsAcrossPartitions()
        {
            var world = TurnEndTerrainForecastTests.PitBoard(Board(5, true), Landing, new CellCoord(2, 0));
            var changed = CombatCommandTestData.With(world, world.Characters.Select(c => c.EntityId.Value == 1
                ? c.WithHealth(new HealthStateSnapshot(1, 20)) : c).ToArray());
            var cache = new EnemyDecisionSideCache();
            foreach (int slice in new[] { 1, 2, 31 })
                foreach (var board in new[] { world, changed })
                {
                    var cold = Evaluate(board, slice);
                    var warm = Evaluate(board, slice, cache);
                    Assert.That((warm.action, warm.terms.Total), Is.EqualTo((cold.action, cold.terms.Total)));
                    Assert.That(warm.terms.SelfDestructPosition, Is.EqualTo(board == world ? 250 : 225));
                }
            Assert.That(cache.ForecastHits, Is.Positive);
        }

        [Test]
        public void UnknownExitOddsAndCertainFallsEarnNoPositionCredit()
        {
            var world = Board(5, true);
            var visible = new[] { Owner.Enemy };
            var pits = HighGroundMovementTests.TerrainInput(world, new StaticTerrainFact(71, Landing, StaticTerrainKind.Quicksand, true, visible),
                new StaticTerrainFact(72, new CellCoord(3, 0), StaticTerrainKind.Quicksand, true, visible));
            Assert.That(Evaluate(pits).terms.SelfDestructPosition, Is.Zero);
            var actor = world.Characters.Single(c => c.EntityId == world.ActorId);
            var forecast = EnemyActionCandidateTests.MakeForecast(world);
            var arrival = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Landing);
            var scorer = EnemySelfDestructPosition.FromHold(world, actor, forecast.Evaluate(actor, Array.Empty<CellCoord>(), CellCoord.Zero), default, null);
            Assert.That(scorer.MoveDelta(world, actor, Landing, arrival, new EnemyThreatField.Exposure(50, default, true),
                null, true, false), Is.Zero);
        }

        [Test]
        public void EdgeBlastCountsOneMultiCellVictimAndChargesFriendlyStructure()
        {
            var world = Board(5, true);
            var units = world.Characters.Select(c => c.EntityId.Value == 1
                ? c.WithPlacement(c.Area, null, new CellCoord(7, 7), c.Rotation, new[] { new CellCoord(7, 7) })
                : c.Owner == Owner.Player ? c.WithPlacement(c.Area, null, c.Anchor, c.Rotation,
                    new[] { new CellCoord(2, 0), new CellCoord(2, 1) }) : c).ToArray();
            world = CombatCommandTestData.With(world, units);
            long Value(CombatCommandInput board)
            {
                var actor = board.Characters.Single(c => c.EntityId == board.ActorId);
                var forecast = EnemyActionCandidateTests.MakeForecast(board);
                var scorer = EnemySelfDestructPosition.FromHold(board, actor, forecast.Evaluate(actor, Array.Empty<CellCoord>(), CellCoord.Zero), default, null);
                return scorer.MoveDelta(board, actor, Landing, forecast.Evaluate(actor, Array.Empty<CellCoord>(), Landing),
                    new EnemyThreatField.Exposure(50, default, true), null, false, false);
            }
            Assert.That(Value(world), Is.EqualTo(187));
            var structure = CellEnvironmentTestData.Structure(21, 10, new CellCoord(1, 1));
            Assert.That(Value(CombatCommandTestData.With(world, state: world.State.With(structures: new[] { structure }))), Is.Zero);
        }

        [Test]
        public void LargeBoardNonHolderDecisionCounts()
        {
            var input = EnemyAiBenchmarkFixtures.Build("G16", 1);
            var watch = Stopwatch.StartNew();
            using var session = new EnemyDecisionSession(input, EnemyAiBenchmarkFixtures.Rules, Settings);
            EnemyUtilityDecisionTests.Drain(session);
            watch.Stop();
            TestContext.WriteLine($"G16 moves={session.Diagnostics.GeneratedMoves} previews={session.Diagnostics.PreviewCalls} work={session.Diagnostics.WorkUnits} ms={watch.Elapsed.TotalMilliseconds:F1}");
        }

        private static (long cheap, EnemyScoreTerms terms, EnemyDecision action) Evaluate(CombatCommandInput input, int slice = 31,
            EnemyDecisionSideCache cache = null)
        {
            var unit = input.Characters.Single(c => c.EntityId == input.ActorId);
            var context = new EnemyDecisionContext(input, Settings);
            using var candidates = new EnemyActionCandidates(context, unit, EnemyActionCandidateTests.MakeForecast(input));
            while (!candidates.IsComplete) candidates.Step();
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(input, EnemyAiBenchmarkFixtures.Rules, Settings, diagnostics, cache);
            EnemyUtilityDecisionTests.Drain(session, slice);
            var record = diagnostics.GetActorRecord(0);
            return (candidates.CheapScores.Single(c => c.cell == Landing).score,
                record.Candidates.Single(c => c.Action.Path?.Endpoint == Landing).Terms, session.Decision);
        }

        private static CombatCommandInput Board(int hp, bool holder, bool reconstruct = false, bool unavailable = false, bool central = false)
        {
            var input = EnemyHazardForecastTests.Input(Array.Empty<StageGimmickSpec>()).WithActor(new EntityId(2));
            var method = new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.Single, TargetingSplash.None, 0);
            var profiles = input.Profiles.Select(p =>
            {
                var s = p.Definition;
                bool enemy = s.Key == EntityKey.Unit_Demon;
                var traits = enemy && holder ? new TraitSpec[] { new SelfDestructTraitSpec(1) } : Array.Empty<TraitSpec>();
                if (enemy && reconstruct) traits = traits.Append(new ReconstructionTraitSpec(1)).ToArray();
                return new CombatAttackProfile(new UnitSpec(s.Key, s.Role, 1, 1, new[] { CellCoord.Zero },
                    enemy ? 100 : 20, s.MoveMethod, 1, s.CategoryKey, 10, 0, 100, traits, s.OwnerEligibility,
                    behavior: new UnitBehaviorSpec(true, !enemy || central, false)), method);
            }).ToArray();
            var units = input.Characters.Where(c => c.Owner == Owner.Player || c.EntityId == input.ActorId).Select(c =>
            {
                bool enemy = c.Owner == Owner.Enemy;
                var at = enemy ? (central ? new CellCoord(1, 1) : CellCoord.Zero) : new CellCoord(2, c.EntityId.Value == 1 ? 1 : 0);
                var traits = enemy && holder ? new TraitStatusSnapshot[] { new SelfDestructTraitStatusSnapshot(1) } : Array.Empty<TraitStatusSnapshot>();
                if (enemy && unavailable) traits[0] = traits[0].WithAvailability("unavailable");
                if (enemy && reconstruct) traits = traits.Append(new ReconstructionTraitStatusSnapshot(1, false)).ToArray();
                return c.WithPlacement(c.Area, null, at, c.Rotation, new[] { at }).With(
                    health: new HealthStateSnapshot(enemy ? hp : 20, enemy ? 100 : 20),
                    stats: c.Stats.With(moveRange: 1, appointRange: 1, attackPower: 10, traitStatuses: traits));
            }).ToArray();
            return CombatCommandTestData.With(input, units, profiles: profiles, main: new MainCharacterPersistentState(20, 20, 1));
        }
    }
}
