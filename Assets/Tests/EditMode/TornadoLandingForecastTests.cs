using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    /// <summary>
    /// 토네이도 날림을 런타임 착지 규칙의 균등 분포로 평가하는지 본다(토네이도 착지 예보 설계 TL1~TL4·TL8, 계획 T2·T3·T5).
    /// 고정 상황은 <see cref="EnemyCombinedHazardAssessmentTests.Input"/>이다: 8×8 판, 행위자 2가 (4,3), 다음 적 진영 끝(경계 5)의
    /// 토네이도 순회가 (1,1)→(2,2)→(3,3)→(4,4)이고, 낙석 경고 칸은 행위자 칸이다.
    /// </summary>
    public sealed class TornadoLandingForecastTests
    {
        private static readonly CellCoord Center = new(1, 1);
        private static readonly CellCoord Sweep = new(3, 3);
        private static readonly CombatAssessmentGap ThrowGaps = CombatAssessmentGap.UnknownPosition | CombatAssessmentGap.RandomOutcome;

        [Test]
        public void SweepOnSafeBoardIsBoundedByTheLandingSet()
        {
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado());
            var actor = Actor(input);
            var risk = Forecast(input).Evaluate(actor, Array.Empty<CellCoord>(), Sweep);
            Assert.That(LandingCount(input, actor, Sweep), Is.GreaterThan(0));
            Assert.That(risk.Gaps & ThrowGaps, Is.EqualTo(ThrowGaps));
            Assert.That(risk.KnownHpLoss, Is.Zero);
            Assert.That(risk.PossibleHpLoss, Is.Zero);
            Assert.That(risk.ScoredHpLoss, Is.EqualTo(HazardLoss.Of(0)));
            Assert.That(risk.Evidence.Any(f => f.Key == StageGimmickKey.Tornado && f.Cell == Sweep), Is.True);
        }

        [Test]
        public void OneWarnedRockfallLandingIsExpectedNotWorst()
        {
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RockfallGimmickSpec());
            var actor = Actor(input);
            var forecast = Forecast(input);
            // 낙석 경고 칸은 행위자의 원래 칸이다. 날린 뒤 그 칸은 비어 착지 후보가 된다.
            int rock = forecast.Evaluate(actor, Array.Empty<CellCoord>(), actor.Anchor.Value).PossibleHpLoss;
            Assert.That(rock, Is.GreaterThan(0));
            int count = LandingCount(input, actor, Sweep);
            var risk = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep);
            Assert.That(risk.KnownHpLoss, Is.Zero);
            Assert.That(risk.PossibleHpLoss, Is.EqualTo(rock));
            Assert.That(risk.ScoredHpLoss, Is.EqualTo(new HazardLoss(rock, count)));
            Assert.That(risk.Evidence.Select(f => f.Key).Distinct(), Is.EqualTo(new[] { StageGimmickKey.Tornado, StageGimmickKey.Rockfall }));
        }

        [Test]
        public void EntryContactUsesTheSameLandingSet()
        {
            var swept = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RockfallGimmickSpec());
            var entered = EnemyCombinedHazardAssessmentTests.WithStorm(swept, TornadoGimmickPhase.Warning, 8);
            var actor = Actor(swept);
            var sweep = Forecast(swept).Evaluate(actor, Array.Empty<CellCoord>(), Center);
            var endpoint = new CellCoord(2, 1);
            var entry = Forecast(entered).Evaluate(actor, new[] { Center, endpoint }, endpoint);
            Assert.That(entry.Gaps & ThrowGaps, Is.EqualTo(ThrowGaps));
            Assert.That((entry.KnownHpLoss, entry.PossibleHpLoss, entry.ScoredHpLoss),
                Is.EqualTo((sweep.KnownHpLoss, sweep.PossibleHpLoss, sweep.ScoredHpLoss)));
            Assert.That(entry.ScoredHpLoss, Is.EqualTo(new HazardLoss(sweep.PossibleHpLoss, LandingCount(swept, actor, Center))));
            // 날림 칸만 경로로 넘겨도(후보 빔의 넘김, 계획 TP-4) 같은 값이다. 종점은 날림 뒤 위치를 바꾸지 않는다.
            var thrownOnly = Forecast(entered).Evaluate(actor, new[] { Center }, new CellCoord(5, 5));
            Assert.That((thrownOnly.KnownHpLoss, thrownOnly.PossibleHpLoss, thrownOnly.ScoredHpLoss),
                Is.EqualTo((entry.KnownHpLoss, entry.PossibleHpLoss, entry.ScoredHpLoss)));
        }

        [Test]
        public void LavaKeepsTheUnboundedRule()
        {
            var input = EnemyHazardForecastTests.Input(new StageGimmickSpec[] { new LavaChainGimmickSpec(new CellCoord(6, 0), 3, 1, 1) })
                .WithActor(new EntityId(2));
            input = CombatCommandTestData.With(input, state: input.State.With(gimmicks: input.State.Gimmicks.Replace(
                new LavaChainGimmickState(new StageGimmickId(1), new CellCoord(6, 0), 5, true, new CellCoord(0, 1)))));
            var actor = Actor(input);
            var onPath = Forecast(input).Evaluate(actor, Array.Empty<CellCoord>(), new CellCoord(6, 2));
            Assert.That(onPath.PossibleHpLoss, Is.EqualTo(actor.Health.CurrentHealth));
            Assert.That(onPath.ScoredHpLoss, Is.EqualTo(HazardLoss.Of(actor.Health.CurrentHealth)));
            Assert.That(onPath.Gaps & CombatAssessmentGap.UnknownPosition, Is.EqualTo(CombatAssessmentGap.UnknownPosition));
        }

        [Test]
        public void ImmuneActorIsNotRelocated()
        {
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RailwayGimmickSpec(5, 2));
            var profiles = input.Profiles.Select(p =>
            {
                if (p.Definition.Key != EntityKey.Unit_Demon) return p;
                var d = p.Definition;
                return new CombatAttackProfile(new UnitSpec(d.Key, d.Role, d.FootprintWidth, d.FootprintHeight,
                    d.FootprintLocalCells.ToArray(), d.MaxHealth, d.MoveMethod, d.AttackRange, d.CategoryKey,
                    d.AttackPower, d.PhysicalDefense, d.Priority, d.Traits.ToArray(), d.OwnerEligibility,
                    behavior: new UnitBehaviorSpec(true, true, true)), p.Method);
            }).ToArray();
            input = CombatCommandTestData.With(input, profiles: profiles);
            var actor = Actor(input);
            var forecast = Forecast(input);
            var risk = forecast.Evaluate(actor, Array.Empty<CellCoord>(), new CellCoord(2, 2));
            Assert.That(risk.Gaps & ThrowGaps, Is.EqualTo(CombatAssessmentGap.None));
            Assert.That(risk.KnownHpLoss, Is.EqualTo(actor.Health.CurrentHealth));
            Assert.That(risk.ScoredHpLoss, Is.EqualTo(HazardLoss.Of(risk.PossibleHpLoss)));
            Assert.That(forecast.EntryRelocates(actor, Center), Is.False);
        }

        [Test]
        public void GateIsFalseWithoutTornado()
        {
            var input = EnemyCombinedHazardAssessmentTests.Input(new RailwayGimmickSpec(5, 2), new RockfallGimmickSpec());
            var forecast = Forecast(input);
            var actor = Actor(input);
            Assert.That(forecast.HasRelocation, Is.False);
            Assert.That(forecast.MayRelocate(actor, new[] { actor.Anchor.Value, new CellCoord(3, 3) }, new CellCoord(3, 3)), Is.False);
            var diagnostics = new EnemyDecisionDiagnostics();
            using var session = new EnemyDecisionSession(input, EnemyAiBenchmarkFixtures.Rules, EnemyDecisionSettings.Default, diagnostics);
            EnemyUtilityDecisionTests.Drain(session);
            Assert.That(diagnostics.LandingBasePasses, Is.Zero);
            Assert.That(diagnostics.Landings.Outcomes, Is.Zero);
            Assert.That(diagnostics.UnpreparedLandings, Is.Zero);
        }

        [Test]
        public void ProbedAndInlineGiveTheSameExposure()
        {
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RockfallGimmickSpec());
            var actor = Actor(input);
            var forecast = Forecast(input);
            Assert.That(forecast.HasRelocation, Is.True);
            Assert.That(forecast.MayRelocate(actor, Array.Empty<CellCoord>(), Sweep), Is.True);

            // 돌려 보기(계획 TP-16): 빠진 착지 결과는 평가 안에서 계산하지 않고 따로 한 단계씩 만든다.
            var probed = new HazardLandingMemo(input);
            Drive(forecast.PrepareBaseSteps(probed));
            Assert.That(probed.BasePasses, Is.EqualTo(1));
            HazardExposure fromProbe = default;
            int steps = Drive(HazardLandingMemo.ProbeSteps(probed,
                () => fromProbe = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: probed)));
            Assert.That(probed.Outcomes, Is.GreaterThan(0));
            Assert.That(steps, Is.GreaterThanOrEqualTo(probed.Outcomes), "착지 결과 하나마다 적어도 한 단계");
            Assert.That(probed.Unprepared, Is.Zero);

            var cold = new HazardLandingMemo(input);
            var fromCold = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: cold);
            Assert.That(cold.Unprepared, Is.GreaterThan(0));
            var unshared = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep);
            foreach (var other in new[] { fromCold, unshared })
                Assert.That((other.KnownHpLoss, other.PossibleHpLoss, other.ScoredHpLoss, other.Gaps),
                    Is.EqualTo((fromProbe.KnownHpLoss, fromProbe.PossibleHpLoss, fromProbe.ScoredHpLoss, fromProbe.Gaps)));
            Assert.That(probed.Outcomes, Is.EqualTo(cold.Outcomes), "돌려 보기는 평가가 읽는 결과만 만든다");
        }

        [Test]
        public void HoldAttacksAndLethalityShareOneLandingPass()
        {
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RockfallGimmickSpec());
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == input.ActorId
                ? CombatCommandTestData.With(c, position: Sweep) : c).ToArray());
            var actor = Actor(input);
            var forecast = Forecast(input);
            var landings = new HazardLandingMemo(input);
            Drive(forecast.PrepareBaseSteps(landings));
            // 제자리 대기·제자리 공격 둘·치명 판정이 모두 같은 칸의 같은 날림을 읽는다. 첫 평가만 착지 결과를 만든다.
            HazardExposure first = default;
            Drive(HazardLandingMemo.ProbeSteps(landings, () => first = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: landings)));
            int outcomes = landings.Outcomes;
            int relocations = landings.Relocations;
            for (int i = 0; i < 3; i++)
            {
                HazardExposure again = default;
                int steps = Drive(HazardLandingMemo.ProbeSteps(landings,
                    () => again = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: landings)));
                Assert.That(steps, Is.Zero, "다시 읽는 평가는 단계를 더하지 않는다");
                Assert.That((again.KnownHpLoss, again.PossibleHpLoss, again.ScoredHpLoss),
                    Is.EqualTo((first.KnownHpLoss, first.PossibleHpLoss, first.ScoredHpLoss)));
            }
            Assert.That(landings.BasePasses, Is.EqualTo(1));
            Assert.That(landings.Outcomes, Is.EqualTo(outcomes));
            Assert.That(landings.Relocations, Is.EqualTo(relocations));
            Assert.That(landings.Unprepared, Is.Zero);
        }

        [Test]
        public void SecondEndpointCostsOnlyAnAdjustment()
        {
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RockfallGimmickSpec());
            var actor = Actor(input);
            var forecast = Forecast(input);
            var landings = new HazardLandingMemo(input);
            Drive(forecast.PrepareBaseSteps(landings));
            HazardExposure first = default, second = default;
            Drive(HazardLandingMemo.ProbeSteps(landings, () => first = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: landings)));
            int outcomes = landings.Outcomes;
            Drive(HazardLandingMemo.ProbeSteps(landings,
                () => second = forecast.Evaluate(actor, Array.Empty<CellCoord>(), new CellCoord(2, 2), landings: landings)));
            Assert.That(landings.BasePasses, Is.EqualTo(1));
            // 다른 종점은 착지 집합을 다시 세지 않는다: 새로 만드는 결과는 앞 종점이 서 있던 칸(이제 착지 칸)과 대표 칸 정도다.
            Assert.That(landings.Outcomes - outcomes, Is.LessThanOrEqualTo(2));
            Assert.That(landings.Unprepared, Is.Zero);
            Assert.That(second.PossibleHpLoss, Is.EqualTo(first.PossibleHpLoss));
            Assert.That(second.ScoredHpLoss, Is.EqualTo(new HazardLoss(first.PossibleHpLoss, LandingCount(input, actor, new CellCoord(2, 2)))));
        }

        [Test]
        public void ProbeLeavesNoTraceWhenItStopsEarly()
        {
            // 빠진 결과에서 멈춘 실행은 버린다: 날림 합친 결과(relocation 기억)는 끝까지 돈 실행에서만 남는다.
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RockfallGimmickSpec());
            var actor = Actor(input);
            var forecast = Forecast(input);
            var landings = new HazardLandingMemo(input);
            Drive(forecast.PrepareBaseSteps(landings));
            int runs = 0;
            HazardExposure probed = default;
            Drive(HazardLandingMemo.ProbeSteps(landings, () =>
            {
                runs++;
                probed = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: landings);
            }));
            Assert.That(runs, Is.GreaterThan(1), "빠진 결과에서 한 번 이상 멈췄다가 다시 돌았다");
            var inline = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep);
            Assert.That((probed.KnownHpLoss, probed.PossibleHpLoss, probed.ScoredHpLoss, probed.Gaps, probed.Evidence.Count),
                Is.EqualTo((inline.KnownHpLoss, inline.PossibleHpLoss, inline.ScoredHpLoss, inline.Gaps, inline.Evidence.Count)));
        }

        [Test]
        public void ArrivalTilesComeFromTheDecisionInput()
        {
            // 진영 캐시는 지뢰 같은 도착 규칙 타일을 읽기 집합에서 비교하지 않는다. 예보를 다시 써도 착지 칸의 도착 규칙은 이번 결정의 입력을 따라야 한다.
            var plain = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado());
            var mine = MineEnvironmentTests.Mine(500, 1, 10, hidden: true, cell: new CellCoord(6, 6));
            var environment = new MovementEnvironmentFacts(new MovementTileFact[] { mine });
            var mined = plain.WithWorld(plain.State.With(environment: environment,
                    environmentProgress: EnvironmentProgressFacts.Initial(environment, 37)),
                plain.Characters, plain.Main, plain.SoulCounts, plain.Souls,
                new EnvironmentSemanticBindings(Array.Empty<long>(), new[] { mine.Id }, Array.Empty<EntityId>()));
            var actor = Actor(plain);
            var forecast = Forecast(mined);
            var withMine = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: new HazardLandingMemo(mined));
            var cleared = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: new HazardLandingMemo(plain));
            Assert.That(withMine.KnownHpLoss, Is.Zero);
            Assert.That(withMine.PossibleHpLoss, Is.EqualTo(actor.Health.CurrentHealth));
            Assert.That(withMine.Gaps & CombatAssessmentGap.UnsupportedEffect, Is.EqualTo(CombatAssessmentGap.UnsupportedEffect));
            Assert.That(cleared.PossibleHpLoss, Is.Zero);
        }

        [Test]
        public void ActorOnSweepPathStillAttacksWhenItsActionIsEstimated()
        {
            // 1124 사례(설계 §1.3): 순회 경로 위 적이 이웃 플레이어를 칠 수 있는데, 날림이 체력 전부를 잃을 수 있다고 보여 도망쳤다.
            // 행위자는 가로세로 1칸만 치고 1칸만 걷는다: 이번 차례에 칠 수 있는 곳은 지금 칸(순회 경로)뿐이라, 비키면 치지 못한다.
            var input = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado());
            input = CombatCommandTestData.With(input, characters: input.Characters
                .Where(c => c.Owner == Owner.Player || c.EntityId == input.ActorId)
                .Select(c => c.EntityId == input.ActorId
                    ? CombatCommandTestData.With(c, position: Sweep).With(stats: c.Stats.With(moveRange: 1, appointRange: 1, attackPower: 40))
                    : c.EntityId.Value == 1 ? CombatCommandTestData.With(c, position: new CellCoord(2, 3)) : c).ToArray(),
                profiles: input.Profiles.Select(p => p.Definition.Key != EntityKey.Unit_Demon ? p : new CombatAttackProfile(p.Definition,
                    new TargetingMethodSpec(TargetingShape.CardinalLine, TargetingChoiceMode.Single, TargetingSplash.None, 0))).ToArray());
            input = TraitCombatFixtures.Equip(input, EntityKey.Unit_MainCharacter, new KillChainAttackTraitSpec());
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(input, EnemyAiBenchmarkFixtures.Rules, EnemyDecisionSettings.Default, diagnostics);
            EnemyUtilityDecisionTests.Drain(session);
            var trace = diagnostics.GetActorRecord(0);
            string terms = "hold: " + trace.HoldTerms + " | " +
                string.Join(" | ", trace.Candidates.Select(c => c.Action.Kind + " " + (c.Action.Path?.Endpoint.ToString() ?? "-") + " " + c.Terms));
            // 이번 차례에 친다: 지금 치거나, 순회 경로 밖으로 비킨 뒤 이어서 친다(후속 공격이 있는 이동). 날려지면 다음 턴 공격을 잃어(설계 TL5)
            // 비켜서 치는 쪽이 낫다. 옛 규칙의 실패는 날림이 체력 전부를 잃을 수 있다고 보여, 치지 않고 도망친 것이다.
            var sweep = new[] { Center, new CellCoord(2, 2), Sweep, new CellCoord(4, 4) };
            var chosen = trace.Candidates.First(c => c.Action.Equals(session.Decision));
            bool strikesThisTurn = session.Decision.Kind == EnemyDecisionKind.Attack ||
                session.Decision.Kind == EnemyDecisionKind.Move && chosen.Terms.Followup > 0 && !sweep.Contains(session.Decision.Path.Endpoint);
            Assert.That(strikesThisTurn, Is.True, terms);
            Assert.That(diagnostics.LandingBasePasses, Is.EqualTo(1));
            // 결정 세션의 모든 예보 평가는 돌려 보기 안에서 읽는다(계획 TP-16): 평가 안에서 새로 계산한 착지 결과가 없다.
            Assert.That(diagnostics.Landings.Outcomes, Is.GreaterThan(0));
            Assert.That(diagnostics.UnpreparedLandings, Is.Zero);
            var actual = CombatCommandCalculator.AdvancePrepared(input, session.Decision, EnemyAiBenchmarkFixtures.Rules);
            Assert.That(actual.Accepted, Is.True, actual.Reason);
        }

        // ── TL-b: 첫 배치·위협 평균·다음 턴(설계 TL5·TL6, 계획 T14) ──

        [Test]
        public void ThrowBeforePlayerTurnAveragesThreat()
        {
            var input = PlayersAndActor(EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado()));
            var actor = Actor(input);
            var exposure = Forecast(input).Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: new HazardLandingMemo(input));
            var threat = Threat(input);
            var weights = EnemyScoreWeights.From(EnemyDecisionSettings.Default);
            long risk = PlayerRisk(threat, actor, Sweep, exposure, weights);
            // 날림은 플레이어 차례 전이다: 위협은 착지 칸마다의 위협을 균등하게 평균한다.
            var cells = LandingCells(input, actor, Sweep);
            long sum = 0;
            foreach (var cell in cells) sum += Single(threat.Evaluate(actor, cell), weights);
            Assert.That(risk, Is.EqualTo(sum / cells.Count));
            Assert.That(risk, Is.Not.EqualTo(Single(threat.Evaluate(actor, Sweep), weights)), "시험 고정 상황이 끝 칸과 평균을 구별해야 한다.");
        }

        [Test]
        public void ThrowAtPlayerSideEndKeepsThreatAtEndpoint()
        {
            var input = PlayersAndActor(EnemyCombinedHazardAssessmentTests.WithStorm(
                EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado()), TornadoGimmickPhase.Warning, 6));
            var actor = Actor(input);
            var forecast = Forecast(input);
            Assert.That(forecast.Facts.Any(f => f.Key == StageGimmickKey.Tornado && f.BoundaryCount == 6 && f.Cell == Sweep), Is.True);
            var exposure = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: new HazardLandingMemo(input));
            var threat = Threat(input);
            var weights = EnemyScoreWeights.From(EnemyDecisionSettings.Default);
            // 날림은 플레이어 차례 뒤다: 플레이어의 첫 기회에는 끝 칸에 서 있다. 다음 자기 차례의 위치는 모른다.
            Assert.That(PlayerRisk(threat, actor, Sweep, exposure, weights), Is.EqualTo(Single(threat.Evaluate(actor, Sweep), weights)));
            Assert.That(exposure.NextStrikeUnavailable, Is.True);
        }

        [Test]
        public void ThrownUnitHasNoNextStrike()
        {
            var enemySideEnd = EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado());
            var playerSideEnd = EnemyCombinedHazardAssessmentTests.WithStorm(enemySideEnd, TornadoGimmickPhase.Warning, 6);
            var entry = EnemyCombinedHazardAssessmentTests.WithStorm(enemySideEnd, TornadoGimmickPhase.Warning, 8);
            var actor = Actor(enemySideEnd);
            Assert.That(Forecast(enemySideEnd).Evaluate(actor, Array.Empty<CellCoord>(), Sweep).AllowsNextStrikeEstimate, Is.False);
            Assert.That(Forecast(playerSideEnd).Evaluate(actor, Array.Empty<CellCoord>(), Sweep).AllowsNextStrikeEstimate, Is.False);
            Assert.That(Forecast(entry).Evaluate(actor, new[] { Center }, new CellCoord(2, 1)).AllowsNextStrikeEstimate, Is.False);
            Assert.That(Forecast(enemySideEnd).Evaluate(actor, Array.Empty<CellCoord>(), new CellCoord(6, 1)).AllowsNextStrikeEstimate, Is.True,
                "날리지 않는 칸은 다음 턴 공격을 그대로 센다.");
        }

        [Test]
        public void PitLandingExpandsToExits()
        {
            var first = new CellCoord(6, 6);
            var second = new CellCoord(6, 1);
            var input = TurnEndTerrainForecastTests.PitBoard(EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado()),
                first, second);
            var actor = Actor(input);
            var exposure = Forecast(input).Evaluate(actor, Array.Empty<CellCoord>(), Sweep, landings: new HazardLandingMemo(input));
            int count = LandingCount(input, actor, Sweep);
            var placements = exposure.FirstPlacement.Placements;
            Assert.That(placements, Is.Not.Null);
            // 한 모래지옥에 떨어지면 다른 모래지옥으로 나온다: 첫 배치는 나온 칸이고 무게는 그 착지의 1/|L|이다.
            foreach (var (pit, exit) in new[] { (first, second), (second, first) })
            {
                var atExit = placements.Where(p => p.Actor != null && p.Actor.Anchor == exit).ToArray();
                Assert.That(atExit, Has.Length.EqualTo(1), $"{pit} → {exit}");
                Assert.That(atExit[0].Numerator * count, Is.EqualTo(atExit[0].Denominator));
            }
        }

        [Test]
        public void SelfDestructHolderThrownKeepsZeroDelta()
        {
            var plain = PlayersAndActor(EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado()));
            var input = CombatCommandTestData.With(plain, characters: plain.Characters.Select(c => c.EntityId == plain.ActorId
                    ? c.With(stats: c.Stats.With(traitStatuses: new TraitStatusSnapshot[] { new SelfDestructTraitStatusSnapshot(1) })) : c).ToArray(),
                profiles: plain.Profiles.Select(p => p.Definition.Key != EntityKey.Unit_Demon ? p : new CombatAttackProfile(CombatCommandTestData.Spec(
                    p.Definition.Key, p.Definition.AttackPower, p.Definition.CategoryKey, new SelfDestructTraitSpec(1)), p.Method, p.OwnedId)).ToArray());
            var actor = Actor(input);
            Assert.That(EnemySelfDestructPosition.IsHolder(actor), Is.True);
            var forecast = Forecast(input);
            var landings = new HazardLandingMemo(input);
            var threat = Threat(input);
            var hold = forecast.Evaluate(actor, Array.Empty<CellCoord>(), actor.Anchor.Value, projectedWorld: input, captureOccupants: true,
                landings: landings);
            var holdThreat = threat.AtFirstPlacement(actor, actor.Anchor.Value, hold.FirstPlacement, out var holdPlacements);
            var position = EnemySelfDestructPosition.FromHold(input, actor, hold, holdThreat,
                threat.ForBlastOccupants(hold, holdPlacements));
            var thrown = forecast.Evaluate(actor, Array.Empty<CellCoord>(), Sweep, projectedWorld: input, captureOccupants: true, landings: landings);
            var thrownThreat = threat.AtFirstPlacement(actor, Sweep, thrown.FirstPlacement, out var thrownPlacements);
            // 착지 묶음에는 칸마다의 세계가 없어 폭발 위치 값을 모른다: 0으로 둔다(지금과 같다).
            Assert.That(position.MoveDelta(input, actor, Sweep, thrown, thrownThreat, threat.ForBlastOccupants(thrown, thrownPlacements), false, false),
                Is.Zero);
        }

        [Test]
        public void NoWalkIntoSweepPathForPosition()
        {
            // 1129 사례(설계 §1.3): 순회 경로 칸으로 걸어 들어가 다음 턴 공격 자리를 노렸다. 날려지는 칸에서는 다음 턴 공격을 세지 않는다.
            var input = PlayersAndActor(EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado()));
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == input.ActorId
                ? c.With(stats: c.Stats.With(attackPower: 40)) : c).ToArray());
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(input, EnemyAiBenchmarkFixtures.Rules, EnemyDecisionReuseParityTests.Tuning(true), diagnostics);
            EnemyUtilityDecisionTests.Drain(session);
            var sweep = new[] { Center, new CellCoord(2, 2), Sweep, new CellCoord(4, 4) };
            var record = diagnostics.GetActorRecord(0);
            var onSweep = record.Candidates.Where(c => c.Action.Kind == EnemyDecisionKind.Move && sweep.Contains(c.Action.Path.Endpoint)).ToArray();
            // 옛 규칙(TL-a까지)에서는 경로 칸 후보가 빔에 들어 다음 턴 공격 800을 받았다. 이제 저가 점수에서도 다음 턴 공격이 0이라
            // 빔에 들지 않을 수 있다. 들었다면 다음 턴 공격은 0이어야 한다.
            Assert.That(onSweep.Select(c => c.Terms.NextTurn), Is.All.Zero);
            Assert.That(session.Decision.Kind == EnemyDecisionKind.Move && sweep.Contains(session.Decision.Path.Endpoint), Is.False);
        }

        private static CombatCommandInput PlayersAndActor(CombatCommandInput input) =>
            CombatCommandTestData.With(input, characters: input.Characters.Where(c => c.Owner == Owner.Player || c.EntityId == input.ActorId).ToArray());

        private static long PlayerRisk(EnemyThreatField threat, CharacterCombatFacts actor, CellCoord endpoint, HazardExposure exposure,
            EnemyScoreWeights weights)
        {
            var at = threat.AtFirstPlacement(actor, endpoint, exposure.FirstPlacement, out var placements);
            return EnemyUtilityScorer.PlayerRisk(new EnemyScoreFacts(CombatAssessmentGap.None, playerThreat: at.EstimatedLossPermille,
                playerThreatLethal: at.IsLethal, placementThreats: placements), weights);
        }

        private static long Single(EnemyThreatField.Exposure threat, EnemyScoreWeights weights) =>
            threat.IsLethal ? weights.DeathTradePermille : weights.ThreatPercent * threat.EstimatedLossPermille / 100;

        private static EnemyThreatField Threat(CombatCommandInput input)
        {
            using var builder = new EnemyThreatField.Builder(new EnemyDecisionContext(input, EnemyDecisionSettings.Default));
            int remaining = 100_000;
            while (!builder.IsComplete && remaining-- > 0) builder.Step();
            Assert.That(builder.IsComplete, Is.True);
            return builder.Build();
        }

        private static System.Collections.Generic.IReadOnlyList<CellCoord> LandingCells(CombatCommandInput input, CharacterCombatFacts unit,
            CellCoord standing) =>
            TornadoCalculator.GroupedLandingCandidates(CombatCommandTestData.With(input, characters: input.Characters.Select(c =>
                c.EntityId == unit.EntityId ? CombatMovementCalculator.MoveTo(c, standing) : c).ToArray()), unit.EntityId);

        // 런타임 착지 후보 수다: 유닛을 그 칸에 세운 세계에서 런타임 규칙(GroupedLandingCandidates)을 그대로 부른다.
        private static int LandingCount(CombatCommandInput input, CharacterCombatFacts unit, CellCoord standing)
        {
            var moved = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == unit.EntityId
                ? CombatMovementCalculator.MoveTo(c, standing) : c).ToArray());
            return TornadoCalculator.GroupedLandingCandidates(moved, unit.EntityId).Count;
        }

        private static int Drive(System.Collections.Generic.IEnumerable<int> steps)
        {
            int count = 0;
            foreach (var _ in steps) Assert.That(++count, Is.LessThan(100000));
            return count;
        }

        private static CharacterCombatFacts Actor(CombatCommandInput input) => input.Characters.Single(c => c.EntityId == input.ActorId);

        private static StageHazardForecast Forecast(CombatCommandInput input)
        {
            using var builder = new StageHazardForecast.Builder(input);
            return EnemyHazardForecastTests.Finish(builder);
        }
    }
}
