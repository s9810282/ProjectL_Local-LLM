using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>조준 하나가 맞히는 대상 하나(시뮬레이터 <c>rules.Hit</c>). 유닛이거나 구조물이다.</summary>
    internal readonly struct TacHit
    {
        internal CharacterCombatFacts Unit { get; }
        internal StructureCombatFacts Structure { get; }
        /// <summary>대상의 역할: 주 칸 · 지정 칸 · 번짐(추가) 칸.</summary>
        internal AttackTargetRole Role { get; }
        /// <summary>적용 비율 %. 번짐 대상만 그 유닛의 번짐 비율이고 나머지는 100이다.</summary>
        internal int Percent { get; }
        /// <summary>상성 앞의 피해(공통 피해). 관통이면 조우 순번의 감쇠가 들어 있다.</summary>
        internal int BaseDamage { get; }
        /// <summary>지형 보정을 판정하는 피해 출발 칸: 번짐은 주 칸, 나머지는 공격자 칸.</summary>
        internal CellCoord? Origin { get; }
        internal bool IsUnit => Unit != null;
        internal int Id => IsUnit ? Unit.EntityId.Value : Structure.EntityId.Value;

        internal TacHit(CharacterCombatFacts unit, StructureCombatFacts structure, AttackTargetRole role, int percent, int baseDamage,
            CellCoord? origin)
        {
            Unit = unit;
            Structure = structure;
            Role = role;
            Percent = percent;
            BaseDamage = baseDamage;
            Origin = origin;
        }
    }

    /// <summary>고를 수 있는 조준 하나와 그 조준이 맞히는 대상들(시뮬레이터 <c>legal_attacks</c>의 한 줄).</summary>
    internal sealed class TacShot
    {
        internal AttackAim Aim { get; }
        /// <summary>도발당한 유닛이면 이 조준이 맞히는 도발 유닛. 아니면 비어 있다.</summary>
        internal EntityId TauntSource { get; }
        internal IReadOnlyList<TacHit> Hits { get; }

        internal TacShot(AttackAim aim, EntityId tauntSource, IReadOnlyList<TacHit> hits)
        {
            Aim = aim;
            TauntSource = tauntSource;
            Hits = hits;
        }
    }

    /// <summary>
    /// 세션 하나(결정 하나)가 받은 판을 읽는 곳(설계 FP4·FP5). 게임 규칙에는 "둘 수 있는 수", "그 조준이 맞히는 대상", 피해 식만 묻고
    /// 판을 미리 돌려 보지 않는다(엔진으로 이동이나 공격을 정산하지 않는다).
    /// 환경은 게임 AI와 같이 결정하는 편에게 보이는 것(<see cref="MovementEnvironmentFacts.VisibleTo"/>)이다. 벽 형상만 공개 지형 원본에서 만든다
    /// (게임의 공격 범위 조회 <see cref="CombatAttackQueries.Range"/>와 같다).
    /// 한 세션 동안만 쓴다. 한 스레드에서만 부른다.
    /// </summary>
    internal sealed class TacBoard
    {
        private readonly CombatEffectEngine _engine = new CombatEffectEngine();
        private readonly TargetDamagePipeline _pipeline =
            new TargetDamagePipeline(new CategoryMatchupResolver(CategoryMatchupSpec.CreateDefault()));
        private readonly Dictionary<int, CharacterCombatFacts> _units = new Dictionary<int, CharacterCombatFacts>();
        private readonly Dictionary<int, StructureCombatFacts> _structureById = new Dictionary<int, StructureCombatFacts>();
        private readonly HashSet<CellCoord> _structureCells = new HashSet<CellCoord>();
        private readonly HashSet<CellCoord> _closed = new HashSet<CellCoord>();
        private readonly HashSet<CellCoord> _collapsing = new HashSet<CellCoord>();
        private readonly Dictionary<(CellCoord start, CellCoord end), bool> _blocks = new Dictionary<(CellCoord, CellCoord), bool>();
        private readonly Dictionary<int, EntityId[]> _taunters = new Dictionary<int, EntityId[]>();
        private readonly Dictionary<int, List<TacShot>> _standing = new Dictionary<int, List<TacShot>>();
        private readonly CellCoord[] _opponentCells;

        internal CombatCommandInput Input { get; }
        /// <summary>결정하는 편.</summary>
        internal Owner Side { get; }
        /// <summary>결정하는 편에게 보이는 환경.</summary>
        internal MovementEnvironmentFacts Environment { get; }
        /// <summary>벽 형상(공격 가림과 같은 것). 시뮬레이터 <c>board.walls</c>.</summary>
        internal WallGeometry Walls { get; }
        internal AttackElevation Elevation { get; }
        /// <summary>결정하는 편의 필드에 산 유닛, 번호 순(시뮬레이터 <c>state.living(side)</c>).</summary>
        internal IReadOnlyList<CharacterCombatFacts> Own { get; }
        /// <summary>상대 편의 필드에 산 유닛, 번호 순.</summary>
        internal IReadOnlyList<CharacterCombatFacts> Opponents { get; }
        /// <summary>살아 있는 구조물, 번호 순(시뮬레이터 <c>state.structures</c>의 산 것).</summary>
        internal IReadOnlyList<StructureCombatFacts> Structures { get; }

        internal TacBoard(CombatCommandInput input, Owner side)
        {
            Input = input ?? throw new ArgumentNullException(nameof(input));
            if (side != Owner.Player && side != Owner.Enemy) throw new ArgumentOutOfRangeException(nameof(side));
            Side = side;
            var state = input.State;
            Environment = state.Environment.VisibleTo(side);
            Walls = WallGeometryBuilder.Build(state.BoardWidth, state.BoardHeight, state.Environment, input.EnvironmentBindings,
                state.WallBlocking);
            Elevation = AttackElevation.From(Environment, input.EnvironmentBindings);
            foreach (var character in input.Characters) _units[character.EntityId.Value] = character;
            Own = Living(input, side);
            Opponents = Living(input, Other(side));
            _opponentCells = Opponents.SelectMany(u => u.OccupiedCells).ToArray();
            Structures = state.Structures.Where(s => !s.IsDestroyed).OrderBy(s => s.EntityId.Value).ToArray();
            foreach (var structure in state.Structures) _structureById[structure.EntityId.Value] = structure;
            foreach (var structure in Structures)
                foreach (var cell in structure.OccupiedCells) _structureCells.Add(cell);
            // 걸어 들어갈 수 없는 지형: 벽 + 받침 없는 낭떠러지(시뮬레이터 state.blocks_entry, PlannerEvaluator.Closed와 같은 나열).
            foreach (var cell in EnvironmentTerrainRules.VoluntaryBlockedCellSteps(Environment, input.EnvironmentBindings))
                if (cell.HasValue) _closed.Add(cell.Value);
            // 다음 진입에 무너지는 약한 지반(시뮬레이터 TacPolicy.collapses). 게임 AI가 착지 칸을 거를 때 쓰는 것과 같은 판정이다
            // (EnemyActionCandidates.CollectCollapseLandings).
            foreach (var tile in Environment.Tiles)
                if (tile.Active && !tile.IsMine && WeakGroundCalculator.CollapsesOnNextEntry(tile, input.EnvironmentBindings))
                    _collapsing.Add(tile.Cell);
        }

        // ---------------------------------------------------------------- 사실
        internal static Owner Other(Owner side) => side == Owner.Enemy ? Owner.Player : Owner.Enemy;

        /// <summary>필드에 살아 있는 유닛인가(계획 AI의 <see cref="PlannerEvaluator.OnField"/>와 같은 뜻).</summary>
        internal static bool OnField(CharacterCombatFacts c) =>
            c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead && c.Anchor.HasValue;

        internal static CharacterCombatFacts[] Living(CombatCommandInput board, Owner side) =>
            board.Characters.Where(c => c.Owner == side && OnField(c)).OrderBy(c => c.EntityId.Value).ToArray();

        internal static bool IsMain(CharacterCombatFacts c) => c.OwnershipRole == CharacterOwnershipRole.Main;

        /// <summary>병종(시뮬레이터 <c>defn.category</c>): 지금 전투 병종이다.</summary>
        internal static CategoryKey Category(CharacterCombatFacts c) => c.Stats.Category.Key;

        /// <summary>도약 특성이 있나(시뮬레이터 <c>has_trait(unit, "Leap")</c>).</summary>
        internal static bool HasLeap(CharacterCombatFacts c) => TraitStatusScan.Has(c.Stats.TraitStatuses, TraitKey.Leap);

        /// <summary>
        /// 구조물의 편. 시뮬레이터에는 중립이 없고 맞대 보기 도구(<c>tools/core_compare.py build_state</c>)는 플레이어 것이 아닌 구조물을
        /// 모두 적 편으로 읽는다. 같은 판을 같게 읽으려고 같은 규칙을 쓴다.
        /// </summary>
        internal static Owner SideOf(StructureCombatFacts structure) => structure.Owner == Owner.Player ? Owner.Player : Owner.Enemy;

        internal static int Chebyshev(CellCoord a, CellCoord b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        internal static int Manhattan(CellCoord a, CellCoord b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

        internal bool Inside(CellCoord cell) => Input.State.IsInside(cell);

        /// <summary>일반 이동이 못 들어가는 지형인가: 벽 · 받침 없는 낭떠러지(시뮬레이터 <c>state.blocks_entry</c>).</summary>
        internal bool BlocksEntry(CellCoord cell) => _closed.Contains(cell);

        /// <summary>살아 있는 구조물이 차지한 칸인가.</summary>
        internal bool IsStructure(CellCoord cell) => _structureCells.Contains(cell);

        /// <summary>다음 진입에 무너지는 약한 지반인가(조건 F2).</summary>
        internal bool Collapses(CellCoord cell) => _collapsing.Contains(cell);

        /// <summary>그 번호의 유닛(이 판의 사실). 없으면 null.</summary>
        internal CharacterCombatFacts Find(int id) => _units.TryGetValue(id, out var unit) ? unit : null;

        /// <summary>그 번호의 구조물(이 판의 사실). 없으면 null. 화면 글자(<see cref="TacScreen"/>)가 맞는 구조물의 체력을 읽는다.</summary>
        internal StructureCombatFacts FindStructure(int id) => _structureById.TryGetValue(id, out var structure) ? structure : null;

        /// <summary>
        /// 지금 공격할 수 있나(시뮬레이터 <c>rules.can_attack</c>): 행동 사용이 남았고, 기본 공격을 하는 유닛이고, 공격 제한(무장 해제 등)이 없다.
        /// 계획 AI의 후보 만들기(<see cref="PlannerCandidates.EnemySteps"/>)와 같은 조건이다.
        /// </summary>
        internal static bool CanAttack(CombatCommandInput board, CharacterCombatFacts unit) =>
            (unit.ActionUse == UnitActionUse.Available || unit.ActionUse == UnitActionUse.Moved) &&
            UnitBehaviorRules.CanBasicAttack(board, unit) && !CombatActionAdmission.IsAttackRestricted(unit);

        /// <summary>
        /// 함께 맞음에서 우리 다른 유닛의 자리가 정해졌나(시뮬레이터 <c>weight_of</c>의 settled). 이미 둔 유닛인지는 부르는 쪽이 본다.
        /// </summary>
        internal bool IsSettled(CharacterCombatFacts other) =>
            other.ActionUse != UnitActionUse.Available || !UnitBehaviorRules.CanMoveVoluntarily(Input, other) ||
            other.Stats.MoveRange <= 0 || CombatActionAdmission.IsMovementRestricted(other);

        // ---------------------------------------------------------------- 자리만 옮긴 판
        /// <summary>
        /// 유닛의 자리만 그 칸으로 옮긴 판(시뮬레이터 <c>_relocated</c>, 설계 FP5). 진입 효과도 이동 정산도 없다.
        /// 옮긴 유닛은 이동을 마친 것으로 둔다(행동 사용 <see cref="UnitActionUse.Moved"/>). 다른 유닛과 판 상태는 그대로다.
        /// 만드는 방식은 계획 AI의 도달 표(<see cref="PlannerEvaluator.Reach"/>)와 같다.
        /// </summary>
        internal CombatCommandInput Relocated(CharacterCombatFacts unit, CellCoord cell, out CharacterCombatFacts moved)
        {
            moved = CombatMovementCalculator.MoveTo(unit, cell).With(actionUse: UnitActionUse.Moved);
            var characters = new CharacterCombatFacts[Input.Characters.Count];
            for (int i = 0; i < characters.Length; i++)
                characters[i] = Input.Characters[i].EntityId == unit.EntityId ? moved : Input.Characters[i];
            return Input.WithWorld(Input.State, characters, Input.Main, Input.SoulCounts, Input.Souls, Input.EnvironmentBindings);
        }

        // ---------------------------------------------------------------- 피해
        /// <summary>
        /// 피해 식에 넣는 공통 피해: 유닛의 기본 공격력이다(시뮬레이터 <c>estimate</c>·<c>options</c>가 <c>unit.attack</c>을 넘긴다).
        /// 특성 보정(제자리 사격 등)과 유물·상태의 공격력 보정은 넣지 않는다. 게임의 공통 피해
        /// (<see cref="CombatAttackCalculator.CommonAttackDamage"/>)를 쓰면 제자리 사격 유닛의 값이 시뮬레이터와 갈린다.
        /// </summary>
        internal static int Common(CharacterCombatFacts attacker) => attacker.Stats.AttackPower;

        /// <summary>
        /// 피해 어림(시뮬레이터 <c>estimate</c>): 공격력 × 병종 상성 × 방어 × 지형, 번짐이면 번짐 비율. 지형 판정 출발 칸은 공격자의 지금 칸이다.
        /// world는 맞는 유닛이 선 판이다(자리만 옮긴 판이면 그 판).
        /// </summary>
        internal int Estimate(CombatCommandInput world, CharacterCombatFacts attacker, CharacterCombatFacts victim, int percent)
        {
            var role = percent >= 100 ? AttackTargetRole.Primary : AttackTargetRole.Additional;
            return Damage(world, attacker, victim, null, Common(attacker), role, percent, attacker.Anchor);
        }

        /// <summary>조준이 맞힌 대상 하나가 받는 피해(시뮬레이터 <c>hit_damage(..., mark=False)</c>).</summary>
        internal int HitDamage(CombatCommandInput world, CharacterCombatFacts attacker, TacHit hit) =>
            Damage(world, attacker, hit.Unit, hit.Structure, hit.BaseDamage, hit.Role, hit.Percent, hit.Origin);

        /// <summary>
        /// Core 피해 식을 그대로 부른다(계획 AI의 <c>PlannerEvaluator.ComputeDamage</c>와 같은 입구, 기억 없음).
        /// 이 식에는 사냥꾼의 표식(약점 노출) 증폭이 없다: 표식은 피해 적용 단계(<c>CombatDamageApplication</c>)가 따로 곱한다.
        /// 그래서 시뮬레이터의 <c>mark=False</c>와 같은 뜻이다(평가식 맞추기 설계 AL3).
        /// </summary>
        private int Damage(CombatCommandInput world, CharacterCombatFacts attacker, CharacterCombatFacts victim,
            StructureCombatFacts structure, int common, AttackTargetRole role, int percent, CellCoord? origin)
        {
            var result = victim != null
                ? CombatDamageCalculator.Attack(world, _engine, _pipeline, attacker, victim, common, role, percent, origin, null,
                    Environment)
                : CombatDamageCalculator.Attack(world, _engine, _pipeline, attacker, null, common, role, percent, origin, null,
                    Environment, targetHealth: structure.Health);
            return Math.Max(0, result.FinalDamage);
        }

        // ---------------------------------------------------------------- 조준과 맞는 대상
        /// <summary>그 유닛을 도발한 유닛들(게임 AI의 <see cref="TauntTargeting"/>). 세션의 판에서 한 번 구해 자리만 옮긴 판에도 쓴다.</summary>
        internal EntityId[] Taunters(CharacterCombatFacts unit)
        {
            int id = unit.EntityId.Value;
            if (_taunters.TryGetValue(id, out var found)) return found;
            // 자리만 옮긴 유닛을 넘겨받아도 세션의 판에 선 그 유닛으로 묻는다(계획 AI의 후보 만들기와 같다).
            found = TauntTargeting.Sources(Input, Find(id) ?? unit).Select(s => s.EntityId).ToArray();
            _taunters.Add(id, found);
            return found;
        }

        /// <summary>그 유닛이 지금 칸에서 고를 수 있는 조준(세션의 판 그대로). 한 번 구해 다시 쓴다.</summary>
        internal List<TacShot> StandingShots(CharacterCombatFacts unit)
        {
            if (_standing.TryGetValue(unit.EntityId.Value, out var found)) return found;
            found = Shots(Input, unit);
            _standing.Add(unit.EntityId.Value, found);
            return found;
        }

        /// <summary>
        /// world에서 me가 고를 수 있는 조준과 그 조준이 맞히는 대상(시뮬레이터 <c>can_attack</c> + <c>legal_attacks</c>의 <c>plan.hits</c>).
        /// 입구는 계획 AI의 <see cref="PlannerCandidates.Aims"/>와 같다: 조준 목록은 게임의 공격 범위 조회, 대상은 지정 판정
        /// (<see cref="CombatAttackQueries.Selection"/>)과 전달(<see cref="CombatAttackDelivery.Resolve"/>)이 답한다.
        /// 맞는 대상이 없는 조준과 제 편만 맞는 조준은 뺀다(끌어오기 유닛은 남긴다). 도발당했으면 도발 유닛을 맞히는 조준만 남긴다
        /// (시뮬레이터에는 도발이 없다. 게임 규칙을 따른다).
        /// </summary>
        internal List<TacShot> Shots(CombatCommandInput world, CharacterCombatFacts me)
        {
            var found = new List<TacShot>();
            if (!CanAttack(world, me)) return found;
            var query = world.WithActor(me.EntityId);
            var range = CombatCommandCalculator.GetAttackRange(query);
            if (!range.Succeeded) return found;
            var profile = CombatCommandCalculator.RequiredProfile(world, me);
            var preparation = CombatAttackQueries.PrepareSelection(query, me, profile, Environment);
            var taunters = Taunters(me);
            bool pulls = HasPull(profile);
            foreach (var aim in range.AttackAims.ToArray())
            {
                var hits = Resolve(query, me, profile, aim, preparation);
                if (hits == null || hits.Count == 0) continue;
                if (taunters.Length == 0)
                {
                    if (pulls || hits.Any(hit => !IsOwnSide(me, hit))) found.Add(new TacShot(aim, default, hits));
                    continue;
                }
                var source = EntityId.Empty;
                foreach (var hit in hits)
                    if (hit.IsUnit && Array.IndexOf(taunters, hit.Unit.EntityId) >= 0)
                    {
                        source = hit.Unit.EntityId;
                        break;
                    }
                if (!source.IsEmpty) found.Add(new TacShot(aim, source, hits));
            }
            return found;
        }

        /// <summary>
        /// 그 유닛이 그 칸에 서면 맞힐 수 있는 상대 유닛의 번호(시뮬레이터 <c>_hits</c>를 칸 하나에서 모든 상대에 대해 한 번에 묻는다).
        /// "다음 턴에 여기서 칠 수 있나"라서 유닛의 공격 제한과 행동 사용은 보지 않는다: 행동 입장 검사가 있는 공격 범위 조회 대신
        /// 조준 후보(<see cref="CombatAttackQueries.AimsThatCanHit"/>, 게임 AI의 추적이 쓰는 것)와 지정 판정을 바로 부른다.
        /// 시뮬레이터는 대상마다 "대상 칸 + 번짐 칸"을 조준해 보는데, 그 대상을 맞히는 조준은 모두 그 안에 있으므로 같은 답이다.
        /// </summary>
        internal HashSet<int> Struck(CharacterCombatFacts unit, CombatAttackProfile profile, CellCoord cell)
        {
            var found = new HashSet<int>();
            if (_opponentCells.Length == 0) return found;
            var world = Relocated(unit, cell, out var mover).WithActor(unit.EntityId);
            var aims = CombatAttackQueries.AimsThatCanHit(world, mover, profile, _opponentCells, Environment);
            if (aims.Count == 0) return found;
            var preparation = CombatAttackQueries.PrepareSelection(world, mover, profile, Environment);
            foreach (var aim in aims)
            {
                var hits = Resolve(world, mover, profile, aim, preparation);
                if (hits == null) continue;
                foreach (var hit in hits)
                    if (hit.IsUnit && hit.Unit.Owner != unit.Owner) found.Add(hit.Id);
            }
            return found;
        }

        /// <summary>제 편(우리 유닛 · 우리 구조물)을 맞히는가(조건 F1).</summary>
        internal static bool IsOwnSide(CharacterCombatFacts me, TacHit hit) =>
            hit.IsUnit ? hit.Unit.Owner == me.Owner : SideOf(hit.Structure) == me.Owner;

        /// <summary>
        /// 조준 하나를 게임 규칙으로 판정해 맞는 대상을 돌려준다. 받아들여지지 않는 조준이면 null이다.
        /// 대상의 역할 · 비율 · 피해 출발 칸은 게임의 전달이 정한다(일반 공격: 번짐 대상만 번짐 비율과 주 칸, 나머지는 100%와 공격자 칸).
        /// </summary>
        private List<TacHit> Resolve(CombatCommandInput world, CharacterCombatFacts actor, CombatAttackProfile profile, AttackAim aim,
            CombatAttackQueries.SelectionPreparation preparation)
        {
            var evaluation = CombatAttackQueries.Selection(world, actor, profile, aim, Environment, Walls, Elevation,
                preparation: preparation, prepareSweep: false);
            if (evaluation == null || evaluation.FailureReason != AttackFailureReason.None || evaluation.Selection == null) return null;
            var delivery = CombatAttackDelivery.Resolve(world, actor, profile, evaluation.Selection, Common(actor), Walls, Elevation);
            var hits = new List<TacHit>(delivery.Hits.Count);
            foreach (var hit in delivery.Hits)
            {
                int id = hit.TargetId.Value;
                if (_units.TryGetValue(id, out var unit))
                    hits.Add(new TacHit(unit, null, hit.Role, hit.AppliedPercent, hit.BaseDamage, hit.ImpactOrigin));
                else if (_structureById.TryGetValue(id, out var structure))
                    hits.Add(new TacHit(null, structure, hit.Role, hit.AppliedPercent, hit.BaseDamage, hit.ImpactOrigin));
            }
            return hits;
        }

        /// <summary>끌어오기 유닛은 제 편을 옮기기만 하는 조준도 남긴다(계획 AI의 <c>PlannerCandidates.HasPull</c>과 같다).</summary>
        private static bool HasPull(CombatAttackProfile profile)
        {
            foreach (var trait in profile.Definition.Traits.Span)
                if (trait.TraitKey == TraitKey.Pull) return true;
            return false;
        }

        // ---------------------------------------------------------------- 벽 가림
        /// <summary>
        /// 두 칸 가운데를 잇는 선분이 벽 내부를 지나는가(시뮬레이터 <c>walls.blocks</c>). 고지대와 유닛의 벽 넘김은 보지 않는다.
        /// 벽 조각은 게임의 벽 형상(<see cref="WallGeometry"/>)이고 선분 판정은 공격 가림(<see cref="AttackOcclusionResolver"/>)이 쓰는
        /// <see cref="WallSegmentClipper.IntersectsPart"/> 그대로다. 조각 하나라도 겹치면 막힌 것이다.
        /// 감싼 사각형 밖의 선분은 조각을 묻지 않고 넘긴다(답이 바뀌지 않는 거름). 답은 세션 동안 기억한다.
        /// </summary>
        internal bool Blocks(CellCoord start, CellCoord end)
        {
            if (Walls.Runs.Count == 0) return false;
            var key = (start, end);
            if (_blocks.TryGetValue(key, out bool known)) return known;
            const long ticks = WallBlockingSpec.TicksPerTile;
            long left = Math.Min(start.X, end.X) * ticks, right = Math.Max(start.X, end.X) * ticks;
            long bottom = Math.Min(start.Y, end.Y) * ticks, top = Math.Max(start.Y, end.Y) * ticks;
            bool blocked = false;
            foreach (var run in Walls.Runs)
            {
                if (right < run.XMin || left > run.XMax || top < run.YMin || bottom > run.YMax) continue;
                foreach (var part in run.Parts)
                {
                    if (right < part.XMin || left > part.XMax || top < part.YMin || bottom > part.YMax) continue;
                    if (!WallSegmentClipper.IntersectsPart(start, end, part, out _)) continue;
                    blocked = true;
                    break;
                }
                if (blocked) break;
            }
            _blocks.Add(key, blocked);
            return blocked;
        }

        // ---------------------------------------------------------------- 걸음 지도
        /// <summary>
        /// sources에서 퍼뜨린 걸음 수(시뮬레이터 <c>_walk</c>). 도약 유닛은 구조물만 막는다(유닛 · 벽 · 낭떠러지를 넘는다).
        /// 그 밖은 벽 · 낭떠러지 · 구조물과 blocked(상대 유닛이 선 칸, 자리가 정해진 제 편이 선 칸)가 막는다.
        /// blocked가 null이면 유닛을 지나가는 거리다(시뮬레이터 <c>analysis.distance_field</c>, 자리 항의 거리).
        /// </summary>
        internal Dictionary<CellCoord, int> Walk(IEnumerable<CellCoord> sources, bool leap, HashSet<CellCoord> blocked)
        {
            var dist = new Dictionary<CellCoord, int>();
            var queue = new Queue<CellCoord>();
            foreach (var cell in sources)
            {
                if (!Inside(cell) || dist.ContainsKey(cell)) continue;
                dist.Add(cell, 0);
                queue.Enqueue(cell);
            }
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                int steps = dist[cell] + 1;
                foreach (var (dx, dy) in TacValues.Cardinal)
                {
                    var next = new CellCoord(cell.X + dx, cell.Y + dy);
                    if (dist.ContainsKey(next) || !Inside(next) || _structureCells.Contains(next)) continue;
                    if (!leap && (_closed.Contains(next) || (blocked != null && blocked.Contains(next)))) continue;
                    dist.Add(next, steps);
                    queue.Enqueue(next);
                }
            }
            return dist;
        }
    }
}
