using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.ThornBombs;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossAttackSelectionTests
    {
        private static readonly CellCoord Tail = new CellCoord(3, 3);
        private static readonly CellCoord Anchor = new CellCoord(4, 2);
        private static readonly EntityId BossId = new EntityId(20);
        private static CharacterCombatFacts Boss()
        {
            var owner = CombatCommandTestData.Character(BossId.Value, EntityKey.Unit_Demon, Anchor, Owner.Enemy);
            return owner.WithPlacement(owner.Area, null, Anchor, Rotation4.R0, (from y in Enumerable.Range(2, 3)
                from x in Enumerable.Range(4, 3) select new CellCoord(x, y)).ToArray());
        }

        private static TailBossPatternState Pattern(TailBossPatternPhase phase) => new TailBossPatternState(
            BossId, phase, phase == TailBossPatternPhase.Exposed ? Tail : (CellCoord?)null);

        private static CombatCommandInput Encounter(CombatCommandInput seed, TailBossPatternPhase phase)
        {
            var boss = Boss();
            var offsets = boss.OccupiedCells.Select(c => c - Anchor).ToArray();
            var definition = new UnitSpec(boss.CharacterKey, UnitRole.Regular, 3, 3, offsets, 100, MoveMethod.LiftAndPlace,
                1, CategoryKey.Main, 0, 0, 0, Array.Empty<TraitSpec>(), UnitOwnerEligibility.EnemyOnly,
                behavior: new UnitBehaviorSpec(false, false, true, true), killReward: UnitKillRewardSpec.Excluded);
            var profiles = seed.Profiles.Select(p => p.Definition.Key == boss.CharacterKey ?
                new CombatAttackProfile(definition, p.Method) : p).ToArray();
            var state = new CombatCommandState(8, 8, seed.State.Phase, seed.State.Structures, seed.State.Turn,
                environment: seed.State.Environment, environmentProgress: seed.State.EnvironmentProgress,
                objective: BattleObjective.DesignatedBoss(BossId), playerSkill: seed.State.PlayerSkill, tailBossPattern: Pattern(phase));
            var battle = new CombatBattleFacts(8, 42, 2, 0, Array.Empty<CharacterInstanceId>(), 0,
                tailBossPatternSpec: new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80 }, Array.Empty<int>(), false, 4, 1));
            return new CombatCommandInput(seed.Number, seed.Kind, seed.ActorId, seed.Aim, state, seed.Characters.Append(boss).ToArray(),
                profiles, seed.Main, seed.Owned, seed.SoulCounts, seed.Souls, seed.Artifacts, battle: battle,
                battleInstanceId: seed.BattleInstanceId, membership: seed.Membership, environmentBindings: seed.EnvironmentBindings,
                expectedBattleInstanceId: seed.ExpectedBattleInstanceId, expectedControllerTurnSequence: seed.ExpectedControllerTurnSequence,
                playerSkillRequest: seed.PlayerSkillRequest, playerSkillSource: seed.PlayerSkillSource);
        }

        [TestCase(TailBossPatternPhase.Exposed, true)]
        [TestCase(TailBossPatternPhase.AwaitWarning, false)]
        public void RangeAndContinuationUseTheSelectedPart(TailBossPatternPhase phase, bool available)
        {
            var seed = CombatCommandTestData.Input(aim: AttackAim.ForCell(Tail), empty: true);
            var input = Encounter(seed, phase);
            var range = CombatAttackQueries.Range(input);
            Assert.That(range.Succeeded, Is.True, range.FailureReason.ToString());
            Assert.That(range.AttackAims.ToArray().Any(aim => aim.Cell == Tail), Is.EqualTo(available));
            var walls = new WallGeometry(Array.Empty<WallRun>());
            AttackSelectionEvaluation continuation = null;
            foreach (var _ in CombatAttackQueries.ContinuationSelectionSteps(input, input.Characters[0], input.Profiles[0],
                BossId, input.State.Environment, walls, new AttackElevation(Array.Empty<CellCoord>()),
                result => continuation = result, AttackContactPart.Tail)) { }
            Assert.That(continuation.FailureReason, Is.EqualTo(available ? AttackFailureReason.None : AttackFailureReason.InvalidPrimaryTarget));
            if (available) Assert.That(continuation.Selection.SelectedPart, Is.EqualTo(AttackContactPart.Tail));
        }

        [Test]
        public void MagicBulletBendKeepsSeparateImpactsAndIncomingDirectionsOnOneOwner()
        {
            var seed = MagicBulletTestData.Input(new[] { Tail, new CellCoord(4, 3) }, center: new CellCoord(3, 1), attack: 20, cap: 2);
            var input = Encounter(seed, TailBossPatternPhase.Exposed);
            var attack = PowderBlossomFixture.Attacks(PowderBlossomFixture.Calculate(input)).Single();
            var contacts = attack.Hits.Single(h => h.TargetId == BossId).Contacts;
            Assert.That(contacts.Select(c => c.Part), Is.EqualTo(new[] { AttackContactPart.Tail, AttackContactPart.Body }));
            Assert.That(attack.ImpactCells[0], Is.EqualTo(Tail));
            Assert.That(attack.ImpactCells[1], Is.EqualTo(new CellCoord(4, 3)));
            Assert.That(attack.IncomingDirections[0], Is.EqualTo(CellCoord.Up));
            Assert.That(attack.IncomingDirections[1], Is.EqualTo(CellCoord.Right));
            Assert.That(attack.ProjectilePath.Last(), Is.EqualTo(attack.ImpactCells[1]));
        }

        [Test]
        public void BentProjectileReportsBothDamageStagesOnTheSharedOwner()
        {
            var attack = BentProjectile(out _);
            var hit = attack.Hits.Single(h => h.TargetId == BossId);
            Assert.That(hit.Contacts.Select(c => c.ReadDamage().Value.FinalDamage), Is.EqualTo(new[] { 20, 15 }));
            Assert.That(attack.DamageByRecipient[BossId].FinalDamage, Is.EqualTo(hit.TargetHealthBefore - hit.TargetHealthAfter));
        }

        private static CombatCommandInput ExposedWithTrait(TraitSpec trait, TraitStatusSnapshot status, CellCoord aim)
        {
            var seed = CombatCommandEffectTests.ActorEffect(trait, status, CategoryKey.Cannon);
            seed = CombatCommandTestData.With(seed, characters: seed.Characters.Where(c => c.Owner == Owner.Player).ToArray());
            return CombatCommandTestData.FreshCommand(Encounter(seed, TailBossPatternPhase.Exposed),
                CombatCommandKind.Attack, aim: AttackAim.ForCell(aim));
        }

        [Test]
        public void ImpactCenterOnTailDoesNotPushTheOwner()
        {
            var input = ExposedWithTrait(new ImpactBoltTraitSpec(1), new ImpactBoltTraitStatusSnapshot(1), Tail);
            var result = ImpactBoltTests.Run(input).Attack.Value;
            Assert.That(result.Hits.ToArray().Single().Contacts.First().Part, Is.EqualTo(AttackContactPart.Tail));
            Assert.That(result.Knockbacks.Any(k => k.TargetId == BossId), Is.False);
        }

        [Test]
        public void TailPrimaryWithBodySplashAttachesOneBomb()
        {
            var input = ExposedWithTrait(new ThornBombTraitSpec(50), new ThornBombTraitStatusSnapshot(50), Tail);
            var result = ImpactBoltTests.Run(input);
            var bomb = result.Events.OfType<CombatThornBombAttachedEvent>().Single().Bomb;
            Assert.That(result.Attack.Value.Hits.ToArray().Single().Contacts.Count, Is.EqualTo(2));
            Assert.That(bomb.TargetId, Is.EqualTo(BossId));
            Assert.That(result.FinalState.ThornBombs.Bombs.Single(), Is.SameAs(bomb));
            Assert.That(bomb.TailExposureSequence, Is.EqualTo(input.State.TailBossPattern.ExposureSequence));
            Assert.That(bomb.DueControllerTurnSequence, Is.EqualTo(input.State.Turn.ControllerTurnSequence + 2));
            var preview = CombatCommandCalculator.Preview(input, Array.Empty<IMovementTileRule>(), out var projection);
            Assert.That(preview.ProjectedThornBombs.SameValues(result.FinalState.ThornBombs), Is.True);
            Assert.That(projection.FinalState.ThornBombs.SameValues(result.FinalState.ThornBombs), Is.True);
            Assert.DoesNotThrow(() => ThornBombPublicationPolicy.ValidatePlacement(result, CombatCommandComposition.Project(result).Characters));
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void BombFollowsOnlyItsOriginalExposure(bool exposed, bool laterExposure)
        {
            var farTail = new CellCoord(2, 5);
            var seed = Encounter(CombatCommandTestData.Input(empty: true), TailBossPatternPhase.Exposed);
            var pattern = new TailBossPatternState(BossId,
                exposed ? TailBossPatternPhase.Exposed : TailBossPatternPhase.AwaitWarning, exposed ? farTail : null,
                0, false, 1, exposed ? (laterExposure ? 1L : 0L) : null);
            var bomb = new ThornBombSnapshot(1, seed.ActorId, Owner.Player, BossId, CellCoord.Zero, 10, 100, 3, 0);
            var state = seed.State.With(tailBossPattern: pattern, thornBombs: new ThornBombStateSet(2, new[] { bomb }));
            var units = seed.Characters.Select(c => c.EntityId == BossId ? c : CombatCommandTestData.With(c,
                position: c.EntityId == seed.ActorId ? farTail - CellCoord.Right : Anchor - CellCoord.Up)).ToArray();
            var input = CombatCommandTestData.With(seed, characters: units, state: state);
            var rules = Array.Empty<IMovementTileRule>();
            var projection = TailBossPatternCalculator.ProjectEffects(input, rules);
            projection.ThornBombs.RecordAttackHit(1, BossId, BossId);
            foreach (var _ in projection.ThornBombs.ResolveSteps(projection, rules)) { }
            var explosion = projection.ThornBombs.Explosions.Single();
            bool atTail = exposed && !laterExposure;
            Assert.That(explosion.Center, Is.EqualTo(atTail ? farTail : Anchor));
            Assert.That(explosion.Hits.Select(h => h.TargetId), Is.EquivalentTo(new[] { BossId,
                atTail ? seed.ActorId : units.Single(c => c.EntityId != BossId && c.EntityId != seed.ActorId).EntityId }));
            Assert.That(explosion.Knockbacks.Any(k => k.TargetId == BossId), Is.False);
            var settled = projection.Complete();
            var published = CombatCommandComposition.Project(settled).Characters;
            Assert.DoesNotThrow(() => ThornBombPublicationPolicy.ValidatePlacement(settled, published));
            // 위치 검증만 분리한다. 정상 실행의 체력 근거는 원래 기폭 사건에 그대로 연결돼 있다.
            var actual = settled.Events.OfType<CombatThornBombDetonatedEvent>().Single();
            var wrongCenter = new CombatThornBombDetonatedEvent(actual.Bomb, atTail ? Anchor : farTail, actual.Trigger, actual.AttackGroup);
            var probe = new CombatCommandTransition(input, true, string.Empty, settled.Characters, settled.Field,
                settled.FinalState, settled.Outcome, events: new[] { wrongCenter });
            var error = Assert.Throws<InvalidOperationException>(() => ThornBombPublicationPolicy.ValidatePlacement(probe, published));
            Assert.That(error.Message, Does.Contain("폭심지"));
        }

        [Test]
        public void DifferentMatchupsHaveOnlyPerContactRatios()
        {
            var (plan, world, ledger) = CombatItemDirectDamageTests.Prepare(CombatCommandTestData.Input());
            ledger.BeginScope(plan, world);
            var receiver = plan.Input.Characters.First(c => c.Owner == Owner.Enemy).EntityId;
            void AddContact(int index, AttackContactPart part, CellCoord cell, TargetDamageBreakdown damage)
            {
                var hit = new DeliveredAttackHit(receiver, AttackTargetRole.Designated, damage.FinalDamage, 100,
                    plan.Actor.Anchor, part: part, cells: new[] { cell });
                var origin = new CombatDamageOrigin(plan.Actor.Anchor, plan.Actor.EntityId, plan.AttackGroup);
                ledger.RecordContact(receiver, hit, index, origin, hit.Cells);
                ledger.RecordDirectHit(receiver, index, damage, damage.FinalDamage);
            }
            AddContact(0, AttackContactPart.Tail, Tail, new TargetDamageBreakdown(10, 2, 1, 20, 14, 1, 13));
            AddContact(1, AttackContactPart.Body, Anchor, new TargetDamageBreakdown(12, 1, 2, 6, 5, 0, 5));
            ledger.CompleteDirectStage();
            ledger.CaptureHitHealth(world);
            var report = AttackResultFactory.CreatePlayerSkill(plan, ledger, 0, null, null);
            var total = report.DamageByRecipient[receiver];
            Assert.That((total.MatchupNumerator, total.MatchupDenominator), Is.EqualTo((0, 0)));
            Assert.That((total.DamageBeforeMatchup, total.DamageAfterMatchup, total.DamageAfterPhysicalDefense,
                total.IncomingReduction, total.FinalDamage), Is.EqualTo((22, 26, 19, 1, 18)));
        }

        private static PlayerSkillAttackResult BentProjectile(out CellCoord shooter)
        {
            shooter = Tail - CellCoord.Up;
            var seed = MagicBulletTestData.Input(new[] { Tail, Tail + CellCoord.Right }, center: shooter, attack: 20, cap: 2);
            return PowderBlossomFixture.Attacks(PowderBlossomFixture.Calculate(Encounter(seed, TailBossPatternPhase.Exposed))).Single();
        }

        private static PlayerSkillAttackResult CopyProjectile(PlayerSkillAttackResult attack,
            IReadOnlyList<CellCoord> path, IReadOnlyDictionary<int, CellCoord> directions,
            IReadOnlyDictionary<int, CellCoord> impacts) =>
            new(attack.ActorId, attack.AttackOrdinal, attack.AttackGroup, path, attack.Hits,
                projectilePath: path, incomingDirections: directions, impactCells: impacts);

        [TestCase("swapped")]
        [TestCase("firstDirection")]
        [TestCase("bendDirection")]
        [TestCase("missing")]
        [TestCase("orphan")]
        public void ProjectileReportRejectsMismatchedContactEvidence(string change)
        {
            var attack = BentProjectile(out var shooter);
            Assert.That(attack.ProjectilePath[0], Is.EqualTo(shooter + CellCoord.Up));
            var impacts = attack.ImpactCells.ToDictionary(pair => pair.Key, pair => pair.Value);
            var directions = attack.IncomingDirections.ToDictionary(pair => pair.Key, pair => pair.Value);
            switch (change)
            {
                case "swapped":
                    (impacts[0], impacts[1]) = (impacts[1], impacts[0]);
                    (directions[0], directions[1]) = (directions[1], directions[0]);
                    break;
                case "firstDirection": directions[0] = CellCoord.Right; break;
                case "bendDirection": directions[1] = CellCoord.Up; break;
                case "missing": impacts.Remove(0); directions.Remove(0); break;
                case "orphan": impacts.Add(2, impacts[1]); directions.Add(2, directions[1]); break;
            }
            Assert.Throws<ArgumentException>(() => CopyProjectile(attack, attack.ProjectilePath, directions, impacts));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RevisitedContactUsesFirstEntryIntoFootprint(bool includeShooter)
        {
            var attack = BentProjectile(out var shooter);
            var body = Tail + CellCoord.Right;
            // 공용 결과 계약에서 같은 칸으로 돌아오는 경로를 구성한다.
            var loop = new[] { Tail, body, body + CellCoord.Up, Tail + CellCoord.Up, Tail };
            var path = includeShooter ? new[] { shooter }.Concat(loop).ToArray() : loop;
            Assert.DoesNotThrow(() => CopyProjectile(attack, path, attack.IncomingDirections, attack.ImpactCells));

            var directions = attack.IncomingDirections.ToDictionary(pair => pair.Key, pair => pair.Value);
            directions[0] = CellCoord.Down;
            Assert.Throws<ArgumentException>(() => CopyProjectile(attack, path, directions, attack.ImpactCells));
        }

        [Test]
        public void LaterBodyCellCannotReplaceFirstBodyImpact()
        {
            var attack = BentProjectile(out _);
            var later = attack.ImpactCells[1] + CellCoord.Right;
            var path = attack.ProjectilePath.Append(later).ToArray();
            var impacts = attack.ImpactCells.ToDictionary(pair => pair.Key, pair => pair.Value);
            impacts[1] = later;
            Assert.Throws<ArgumentException>(() => CopyProjectile(attack, path, attack.IncomingDirections, impacts));
        }

        [Test]
        public void GenericAreaHitAndProjectileWithoutContactsKeepTheirExistingConstructors()
        {
            var actor = new EntityId(1);
            Assert.DoesNotThrow(() => new PlayerSkillAttackResult(actor, 0, 1, new[] { Tail },
                new[] { new AttackHitResult(BossId, 100, 95) }));
            Assert.DoesNotThrow(() => new PlayerSkillAttackResult(actor, 0, 1, Array.Empty<CellCoord>(),
                Array.Empty<AttackHitResult>(), projectilePath: new[] { Tail, Tail + CellCoord.Right }));
        }

        [Test]
        public void ImmuneSweepUsesTailRowAndPreservesOwnerAnchor()
        {
            var method = new TargetingMethodSpec(TargetingShape.ForwardRectangle, TargetingChoiceMode.Direction,
                TargetingSplash.None, 0, width: 1);
            var seed = DeadHandTestData.Input(Array.Empty<CellCoord>(), active: true, method: method);
            var outcome = DeadHandTestData.Sweep(Encounter(seed, TailBossPatternPhase.Exposed)).Sweep.Targets.Single();
            Assert.That(outcome.ContactCell, Is.EqualTo(Tail));
            Assert.That(outcome.Stop, Is.EqualTo(AttackSweepStop.Immune));
            Assert.That(outcome.FinalAnchor, Is.EqualTo(Anchor));
        }

        [Test]
        public void TailPrimaryKeepsSeparateBodySplashAndItsFootprint()
        {
            var boss = Boss();
            var selection = new AttackCellSelection(Tail, new[] { Tail }, boss.OccupiedCells.ToArray());
            var hits = AttackTargetResolver.CollectContacts(selection, new[] { boss }, Array.Empty<StructureCombatFacts>(),
                Pattern(TailBossPatternPhase.Exposed));
            Assert.That(hits.Select(h => (h.Key, h.Part, h.Value)), Is.EqualTo(new[] {
                (BossId, AttackContactPart.Tail, AttackTargetRole.Primary),
                (BossId, AttackContactPart.Body, AttackTargetRole.Additional) }));
            Assert.That(hits[0].OccupiedCells, Is.EqualTo(new[] { Tail }));
            Assert.That(hits[1].OccupiedCells, Is.EqualTo(boss.OccupiedCells));
        }

        [TestCase(TailBossPatternPhase.Exposed, 2)]
        [TestCase(TailBossPatternPhase.AwaitWarning, 1)]
        public void EqualRolesDeduplicateEachPartAndPutBodyFirst(TailBossPatternPhase phase, int count)
        {
            var boss = Boss();
            var mask = new AttackCellSelection(null, boss.OccupiedCells.Append(Tail).ToArray(), Array.Empty<CellCoord>());
            var hits = AttackTargetResolver.CollectContacts(mask, new[] { boss, boss }, Array.Empty<StructureCombatFacts>(), Pattern(phase));
            Assert.That(hits.Length, Is.EqualTo(count));
            Assert.That(hits[0].Part, Is.EqualTo(AttackContactPart.Body));
            Assert.That(hits.All(h => h.Value == AttackTargetRole.Designated), Is.True);
        }

        [Test]
        public void PiercingAimedAtBodyKeepsEarlierTailAsEffectInPreviewAndResult()
        {
            var seed = PiercingShotTestData.Input(cap: 2);
            seed = CombatCommandTestData.With(seed, characters: seed.Characters.Where(c => c.Owner == Owner.Player).ToArray());
            var input = Encounter(seed, TailBossPatternPhase.Exposed);
            var rules = Array.Empty<IMovementTileRule>();
            var preview = CombatCommandCalculator.Preview(input, rules, out _);
            var transition = CombatCommandCalculator.Calculate(input, rules);
            Assert.That(transition.Accepted, Is.True, transition.Reason);
            var expected = new[] { (AttackContactPart.Tail, AttackTargetRole.Effect), (AttackContactPart.Body, AttackTargetRole.Primary) };
            Assert.That(transition.Attack.Value.Hits.ToArray().Single().Contacts.Select(c => (c.Part, c.Role)), Is.EqualTo(expected));
            Assert.That(preview.Targets.ToArray().Single(t => t.IsDirectHit).Contacts.Select(c => (c.Part, c.Role)), Is.EqualTo(expected));
        }

        [Test]
        public void WallBetweenTailAndBodyBlocksOnlyLaterPiercingContact()
        {
            var origin = new CellCoord(1, 3);
            var input = WallMovementTests.WithWalls(CombatCommandTestData.Input(empty: true),
                WallStateLifecycleTests.Wall(71, new CellCoord(4, 3)));
            var walls = WallGeometryBuilder.Build(input.State.BoardWidth, input.State.BoardHeight,
                input.State.Environment, input.EnvironmentBindings, input.State.WallBlocking);
            var boss = Boss();
            boss = boss.WithPlacement(boss.Area, null, Anchor + CellCoord.Right, Rotation4.R0,
                boss.OccupiedCells.Select(c => c + CellCoord.Right).ToArray());
            var trace = PierceTargetCollector.CollectSingle(origin, Tail, new[] { origin }, 8, 8,
                new[] { boss }, Array.Empty<StructureCombatFacts>(), Array.Empty<StructureCombatFacts>(),
                default, walls, new AttackElevation(Array.Empty<CellCoord>()), AttackOcclusionSpec.Default,
                Pattern(TailBossPatternPhase.Exposed));
            Assert.That(trace.ContactEncounters.Single().Contact.Part, Is.EqualTo(AttackContactPart.Tail));
            Assert.That(trace.StopReason, Is.EqualTo(PiercingShotStopReason.Wall));
            Assert.That(trace.BlockedContacts.Single().Contact, Is.EqualTo(new CellCoord(5, 3)));
        }

        [Test]
        public void PiercingContactsFollowSpatialOrderThroughMultipleBodyCells()
        {
            var origin = new CellCoord(1, 3);
            var trace = PierceTargetCollector.CollectSingle(origin, Tail, new[] { origin }, 8, 8,
                new[] { Boss() }, Array.Empty<StructureCombatFacts>(), Array.Empty<StructureCombatFacts>(),
                default, new WallGeometry(Array.Empty<WallRun>()), new AttackElevation(Array.Empty<CellCoord>()),
                AttackOcclusionSpec.Default, Pattern(TailBossPatternPhase.Exposed));
            Assert.That(trace.ContactEncounters.Select(e => (e.Contact.Key, e.Contact.Part, e.Cell)), Is.EqualTo(new[] {
                (BossId, AttackContactPart.Tail, Tail), (BossId, AttackContactPart.Body, new CellCoord(4, 3)) }));
        }
    }
}
