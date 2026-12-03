"""턴 계획 AI(빔 탐색). 설계 docs/2026-11-13-turn-planner-design.md §3.

진영 공통이다. 한 턴 동안 우리 유닛들의 행동 묶음(누가 먼저, 어디로, 누구를)을 찾고, 부를 때마다 하나씩 돌려준다.
- 노드 = (판, 아직 안 움직인 유닛, 지금까지 행동). 단계마다 남은 유닛의 후보 행동을 적용하고 V로 매겨 상위 K개만 남긴다.
- 후보: 공격이 있는 조합은 모두, 이동만 하는 것은 도달 표로 고른 상위 몇 개. 그중 V 상위 N개만 확장한다.
- 예측 모드: 계획용 판은 난수를 고정 씨앗으로 다시 맞춘다. 실행 중 결과가 예측과 다르면 다시 계획한다.
- 2단 평가(설계 docs/2026-11-13-planner-engine-reply-design.md R3): 시작 판과 단계마다 남긴 판을 모아, 빠른 V 상위
  M개를 깊은 평가(다음 턴 추정을 엔진 응수로)로 다시 매겨 고른다. M = 0이면 빠른 V 1등(옛 동작).
- 빔 다양성(설계 docs/2026-11-13-planner-beam-diversity-design.md D1·D2): 켜면 단계마다 결과 열쇠(우리 유닛이 선 칸만
  뺀 판)가 같은 판은 빠른 V 상위 몇 개만 빔에 남긴다. 끄면(0) 옛 동작.
- 행동 규칙(설계 docs/2026-11-18-enemy-playstyle-knobs-design.md PK6, `:i`): 켜면 계획을 고를 때, 아직 행동하지 않은
  유닛마다 그 유닛 전력 × 값만큼 계획 값에서 뺀다. 그래서 유닛은 "행동해서 보는 손해가 그 값보다 클 때"만 제자리에
  있고, 아니면 그 성격의 판 값(V)이 가장 좋게 보는 행동을 한다. 판 값 자체(V)는 바꾸지 않는다. 끄면(0) 옛 동작.
- 승리 대상 노림(설계 docs/2026-11-14-planner-goal-pressure-design.md): V의 G1·G2는 evaluate.py가 더한다.
  여기서는 이동만 하는 후보 점수에 G1의 유닛 하나 몫을 더한다(P5). 끄면(0) 옛 동작.
- 동점 깨기(설계 docs/2026-12-01-first-move-sensitive-measurement-design.md MS2, `:c1`, 플레이어 전용): 켜면 계획을 고르는
  순간 가장 좋은 값이 둘 이상이면(차이 TIE_EPSILON 이하) 그중 하나를 판 씨앗·라운드·진영·계획 번호로 만든 따로 된 난수로
  고른다. 판 씨앗은 판 시작 알림(`begin_battle`)으로 받는다. 끄면(0) 먼저 모은 것(옛 동작).
- 성격 세팅(설계 docs/2026-12-02-enemy-personas-role-and-rush-design.md, `:j`·`:u`·`:x`·`:h`·`:z`): 판 값 항은 evaluate.py가
  더한다. 빠른 판 값에만 들므로 한 턴 더 보기(`:l1`)와 함께만 받는다(계획 TP-2·TP-13). 끄면(0) 옛 동작.
- 의도 층(설계 docs/2026-12-03-enemy-intent-layer-prototype-design.md, 낱말 토큰 `:rush`): intent.py가 턴 시작에 국면을 정하고
  유닛의 후보를 국면의 규칙으로 거른다. 판 값과 탐색은 그대로다. 없으면 `act`·`_candidates`는 옛 길을 그대로 탄다.
"""

from __future__ import annotations

from dataclasses import dataclass, field, replace
import random
import time

from .analysis import Option, attack_destinations, simulate, unit_options
from .evaluate import Evaluator, PlannerConfig
from .intent import INTENT_NAMES, is_word_token, make_intent
from .policy import Policy
from .rules import EndTurn
from .state import ActionUse, BattleState, Unit
from .targeting import Side


def planner_from_name(side: Side, name: str) -> "PlannerPolicy":
    """이름으로 계획 AI를 만든다:
    plan{K}[:f{겁}][:o{기회}][:n{유닛당 후보}][:r{다시 매김}][:d{결과마다 빔 수}][:g{승리 대상 걸음}][:t{함께 닿음}]
        [:m{이동 + 공격 도착 칸 수}][:q{응수 도착 칸 수}][:l{한 턴 더 보기}][:s{살아 있음}][:a{걸음 포화}][:w{자산 비율}][:k{걸음 로그}][:p{자기 보존}][:i{행동 규칙}]
        [:v{걸음 벌점 대상 고정 0|1}][:b{기회 모으기 0|1}][:y{다친 유닛 살리기}][:c{동점 깨기 0|1, 플레이어만}]
        [:j{뭉침}][:u{홀로 노출}][:x{역할 배수 0~1}][:h{전열}][:z{별동대}](성격 세팅, :l1과 함께만)
        [:rush](의도 층 — 글자만으로 된 두 글자 이상 토큰은 낱말 토큰이다. 글자 토큰은 늘 숫자가 붙는다)
        [:e{모으기 상한 턴 수}](`:rush`와 함께만. 없으면 2 = 설계 값 — 계획 docs/2026-12-03-enemy-intent-layer-prototype-plan.md §7.4)
    (예: plan4 = 다시 매김 4, plan4:r0 = 다시 매김 끔(옛 동작), plan4:d1 = 빔 다양성 켬, plan4:f0.8:o0.3:r8,
    plan4:g1:t0.5 = 승리 대상 노림 켬 — 설계 docs/2026-11-14-planner-goal-pressure-design.md,
    plan4:g1:m3:q2 = 이동 + 공격 도착 칸 거름 — 설계 docs/2026-11-18-planner-candidate-pruning-design.md,
    plan4:g1:l1 = 한 턴 더 보기 — 설계 docs/2026-11-18-planner-two-turn-lookahead-design.md,
    plan8:c1 = 플레이어 동점 깨기를 씨앗으로 — 설계 docs/2026-12-01-first-move-sensitive-measurement-design.md MS2,
    plan4:g1:l1:i0.25:v1:b1:j1:u1 = 집단 돌입형, …:x1:h1:z1 = 역할 정적형 — 설계 docs/2026-12-02-enemy-personas-role-and-rush-design.md,
    plan4:g1:l1:i0.25:v1:b1:rush = 집단 돌입형을 의도 층으로 — 설계 docs/2026-12-03-enemy-intent-layer-prototype-design.md)."""
    head, *rest = name.split(":")
    values = {"beam": int(head[4:] or PlannerConfig().beam)}
    for part in rest:
        if is_word_token(part):     # 낱말 토큰은 글자 표보다 먼저 읽는다(`rush`의 r은 다시 매김이 아니다)
            if part not in INTENT_NAMES:
                raise ValueError(f"모르는 의도 층 {part}(있는 것: {', '.join(INTENT_NAMES)}): {name}")
            if "intent" in values:
                raise ValueError(f"의도 층은 하나만 씁니다: {name}")
            values["intent"] = part
            continue
        key = {"f": "fear", "o": "opportunity", "n": "per_unit", "r": "rerank", "d": "distinct",
               "g": "goal_step", "t": "goal_together", "m": "move_attack_cells",
               "q": "reply_move_attack_cells", "l": "lookahead", "s": "survival", "a": "approach",
               "w": "ratio", "k": "log_approach", "p": "preserve", "i": "must_act",
               "v": "step_anchor", "b": "pooled_chance", "y": "preserve_hurt", "c": "seeded_ties",
               "j": "cohesion", "u": "lone_exposure", "x": "role_weight", "h": "front_line", "z": "detachment",
               "e": "gather_cap"}.get(part[:1])
        if key is None:
            raise ValueError(f"모르는 계획 AI 설정: {part} "
                             "(f겁, o기회, n유닛당 후보, r다시 매김, d빔 다양성, g승리 대상 걸음, t함께 닿음, "
                             "m이동 + 공격 도착 칸, q응수 도착 칸, l한 턴 더 보기, s살아 있음, a걸음 포화, w자산 비율, k걸음 로그, p자기 보존, i행동 규칙, "
                             "v걸음 벌점 대상 고정, b기회 모으기, y다친 유닛 살리기, c동점 깨기, "
                             "j뭉침, u홀로 노출, x역할 배수, h전열, z별동대, e모으기 상한)")
        integer = key in ("per_unit", "rerank", "distinct", "move_attack_cells", "reply_move_attack_cells", "lookahead",
                          "approach", "log_approach", "step_anchor", "pooled_chance", "seeded_ties", "gather_cap")
        values[key] = int(part[1:]) if integer else float(part[1:])
    if values.get("rerank", 0) < 0:
        raise ValueError(f"다시 매김 수는 0 이상이어야 합니다: {name}")
    if values.get("distinct", 0) < 0:
        raise ValueError(f"빔 다양성 수는 0 이상이어야 합니다: {name}")
    if values.get("goal_step", 0) < 0 or values.get("goal_together", 0) < 0:
        raise ValueError(f"승리 대상 노림 값은 0 이상이어야 합니다: {name}")
    if values.get("move_attack_cells", 0) < 0 or values.get("reply_move_attack_cells", 0) < 0:
        raise ValueError(f"도착 칸 수는 0 이상이어야 합니다: {name}")
    if any(values.get(k, 0) < 0 for k in ("survival", "approach", "ratio", "log_approach", "preserve", "must_act",
                                          "preserve_hurt")):
        raise ValueError(f"곡선·성격 항목 값은 0 이상이어야 합니다: {name}")
    if values.get("ratio", 0) > 1:
        raise ValueError(f"자산 비율 몫은 1 이하여야 합니다: {name}")
    if values.get("approach", 0) > 0 and values.get("log_approach", 0) > 0:
        raise ValueError(f"걸음 포화(a)와 걸음 로그(k)는 함께 쓸 수 없습니다: {name}")
    if values.get("lookahead", 0) not in (0, 1):
        raise ValueError(f"한 턴 더 보기는 0 또는 1이어야 합니다: {name}")
    if values.get("step_anchor", 0) not in (0, 1) or values.get("pooled_chance", 0) not in (0, 1):
        raise ValueError(f"판 값 고치기(v·b)는 0 또는 1이어야 합니다: {name}")
    if values.get("seeded_ties", 0) not in (0, 1):
        raise ValueError(f"동점 깨기(c)는 0 또는 1이어야 합니다: {name}")
    if values.get("seeded_ties", 0) and side is Side.ENEMY:
        raise ValueError(f"동점 깨기(c)는 플레이어 계획 AI에만 씁니다(적은 Core 판과 같은 차례로 깬다): {name}")
    persona = ("cohesion", "lone_exposure", "role_weight", "front_line", "detachment")
    if any(values.get(k, 0) < 0 for k in persona):
        raise ValueError(f"성격 세팅 값(j·u·x·h·z)은 0 이상이어야 합니다: {name}")
    if values.get("role_weight", 0) > 1:
        raise ValueError(f"역할 배수(x)는 1 이하여야 합니다: {name}")
    if any(values.get(k, 0) > 0 for k in persona) and values.get("lookahead", 0) != 1:
        raise ValueError(f"성격 세팅 값(j·u·x·h·z)은 한 턴 더 보기(l1)와 함께만 씁니다(성격 세팅 계획 TP-2): {name}")
    if "gather_cap" in values and not values.get("intent"):
        raise ValueError(f"모으기 상한(e)은 의도 층 rush와 함께만 씁니다: {name}")
    if values.get("gather_cap", 0) < 0:
        raise ValueError(f"모으기 상한(e)은 0 이상이어야 합니다: {name}")
    config = PlannerConfig(**values)
    prefix = "enemy" if side is Side.ENEMY else "player"
    return PlannerPolicy(side, config, name=f"{prefix}-{name}")


TIE_EPSILON = 1e-6    # 계획 값이 이만큼 이하로 다르면 같은 값(동점)으로 본다(MS-0: 실제 동점은 정확히 같고, 다른 값은 0.5 이상 다르다)


def tie_seed(battle_seed: int, state: BattleState, side: Side, plan_number: int) -> int:
    """동점 깨기 난수의 씨앗(판 씨앗·라운드·진영·이 정책의 계획 번호). 전투 난수·판 미리보기 난수와 따로다.
    문자열 hash는 프로세스마다 달라 쓰지 않는다."""
    side_index = 0 if side is Side.PLAYER else 1
    mixed = ((battle_seed * 1_000_003 + state.round) * 2 + side_index) * 1_000_033 + plan_number
    return (mixed ^ 0x5DEECE66D) & 0xFFFFFFFF


def prediction_seed(state: BattleState, side: Side) -> int:
    """계획용 판의 고정 씨앗(라운드·진영·다음 ID). 문자열 hash는 프로세스마다 달라(PYTHONHASHSEED) 쓰지 않는다.
    설계 planner-engine-reply Q-R4."""
    side_index = 0 if side is Side.PLAYER else 1
    return ((state.round * 2 + side_index) * 1_000_003 + state.next_id) & 0xFFFFFFFF


def signature(state: BattleState) -> tuple:
    """같은 판인지: 산 유닛의 자리·HP·행동 단계·보호막, 구조물 HP, 무너진 칸 수."""
    units = tuple(sorted((u.uid, u.cell, u.hp, u.use.value, u.shield) for u in state.units.values() if u.alive))
    structures = tuple(sorted((s.sid, s.hp) for s in state.structures.values()))
    return units, structures, len(state.cliffs), state.outcome


def result_key(state: BattleState, side: Side) -> tuple:
    """같은 결과인지: 판 서명에서 그 진영 유닛의 칸만 뺀 것(설계 planner-beam-diversity D1).
    상대 유닛의 칸은 남긴다(넉백·끌어오기로 어디로 보냈는지는 다른 결과다)."""
    units = tuple(sorted((u.uid, None if u.side is side else u.cell, u.hp, u.use.value, u.shield)
                         for u in state.units.values() if u.alive))
    structures = tuple(sorted((s.sid, s.hp) for s in state.structures.values()))
    return units, structures, len(state.cliffs), state.outcome


@dataclass
class _Node:
    state: BattleState
    remaining: frozenset
    steps: list = field(default_factory=list)      # [(행동, 그 뒤 판 서명)]
    value: float = 0.0


@dataclass
class PlanStats:
    plans: int = 0
    replans: int = 0
    nodes: int = 0          # 매긴 판 수
    seconds: float = 0.0    # 계획 전체(깊은 평가 포함)
    reranks: int = 0        # 다시 매긴 계획 수(후보가 둘 이상일 때만)
    deep_evals: int = 0     # 깊은 평가 수
    flips: int = 0          # 다시 매김이 빠른 V 1등과 다른 계획을 고른 수
    deep_seconds: float = 0.0
    beam_steps: int = 0     # 빔 단계 수(남긴 판이 있는 단계)
    beam_nodes: int = 0     # 빔에 남긴 판 수(단계 합)
    beam_results: int = 0   # 그중 결과 열쇠가 다른 것의 수(단계 합) — 빔 다양성 지표
    ties: int = 0           # 계획을 고를 때 가장 좋은 값이 둘 이상이었던 수(동점 깨기를 끈 때도 센다)
    tie_changes: int = 0    # 그중 동점 깨기가 먼저 모은 것과 다른 것을 고른 수


class PlannerPolicy(Policy):
    def __init__(self, side: Side, config: PlannerConfig = PlannerConfig(), name: str | None = None):
        self.side = side
        self.config = config
        self.name = name or f"{'enemy' if side is Side.ENEMY else 'player'}-plan-k{config.beam}"
        self.stats = PlanStats()
        self._plan: list = []
        self._turn_key = None
        self._battle_seed: int | None = None
        self.last_plan: dict = {}
        self.intent = make_intent(config.intent, side, config.gather_cap)     # 의도 층(없으면 None = 옛 동작)

    def begin_battle(self, seed: int) -> None:
        """판 시작: 판 씨앗을 기억한다(동점 깨기용). 의도 층이 있으면 국면 기억을 지운다."""
        self._battle_seed = seed
        if self.intent is not None:
            self.intent.reset()

    def act(self, state: BattleState):
        if state.turn_side is not self.side:
            raise ValueError(f"{self.name}: 지금은 {state.turn_side.value} 턴입니다")
        key = (state.round, state.turn_side)
        expected = self._plan[0][1] if self._plan else None
        if key != self._turn_key:
            self._turn_key = key
            if self.intent is not None:     # 턴 시작에 한 번: 국면·집결 칸·주 대상 순서(같은 턴의 다시 계획은 그대로 쓴다)
                self.intent.begin_turn(state, self.config)
            self._plan = self._make_plan(state)
        elif self._plan and expected != signature(state):
            self.stats.replans += 1
            self._plan = self._make_plan(state)
        if not self._plan:
            return EndTurn()
        action, _, _ = self._plan.pop(0)
        return action

    # ---------------------------------------------------------------- 계획
    def _make_plan(self, state: BattleState) -> list:
        """[(행동, 행동 전 판 서명, 행동 뒤 판 서명)]. 실행 때 행동 전 서명이 다르면 다시 계획한다."""
        config = self.config
        if config.seeded_ties and self._battle_seed is None:
            raise ValueError(f"{self.name}: 동점 깨기(c1)는 판 씨앗이 필요합니다(판 시작 알림 begin_battle을 먼저 부르세요)")
        started = time.perf_counter()
        self.stats.plans += 1
        seed = prediction_seed(state, self.side)
        root = state.clone()
        root.rng = random.Random(seed)
        evaluator = Evaluator(root, config, self.side)
        movable = frozenset(u.uid for u in root.living(self.side) if u.use in (ActionUse.AVAILABLE, ActionUse.MOVED))
        start = _Node(root, movable, [], evaluator.value(root, self.side))
        best = start
        pool = [start]                      # 다시 매김 후보: 시작 판 + 단계마다 남긴 판(서명이 같으면 처음 것)
        seen = {signature(root)}
        frontier = [start]
        while frontier:
            children: dict[tuple, _Node] = {}
            for node in frontier:
                if node.state.outcome is not None:   # 계획 안에서 전투가 끝난 판은 더 펼치지 않는다
                    continue
                for uid in sorted(node.remaining):
                    unit = node.state.units[uid]
                    if not unit.alive:
                        continue
                    for option, after, value in self._candidates(node.state, unit, evaluator):
                        steps = node.steps + [(a, s) for a, s in self._step_signatures(node.state, option)]
                        child = _Node(after, node.remaining - {uid}, steps, value)
                        key = signature(after)
                        if key not in children or children[key].value < value:
                            children[key] = child
            ranked = sorted(children.values(), key=lambda n: -n.value)
            frontier = self._keep(ranked)
            if frontier:
                self.stats.beam_steps += 1
                self.stats.beam_nodes += len(frontier)
                self.stats.beam_results += len({result_key(n.state, self.side) for n in frontier})
            for node in frontier:
                key = signature(node.state)
                if key not in seen:
                    seen.add(key)
                    pool.append(node)
            # 깊이가 같은 판은 남은 유닛 수가 같아 행동 규칙 벌점도 거의 같다. 깊이끼리 견줄 때 벌점을 뺀 값으로 본다.
            if frontier and self._plan_value(frontier[0]) > self._plan_value(best):
                best = frontier[0]
            if frontier and frontier[0].state.outcome is not None:
                break
        fast_best = best           # 빠른 V 1등(다시 매김을 끄면 이것을 둔다)
        deep = self._rerank(pool, evaluator, seed, state) if config.rerank_count > 0 else None
        if deep is not None:
            best = deep[0]
        else:                      # 빠른 V 길: 모은 판 중 계획 값이 빠른 V 1등과 같은 것(모은 차례)이 동점 묶음
            best_value = self._plan_value(fast_best)
            tied = [n for n in pool if abs(self._plan_value(n) - best_value) <= TIE_EPSILON]
            best = self._choose(tied, fast_best, state)
        self.stats.seconds += time.perf_counter() - started
        self.last_plan = {"value": fast_best.value, "start": start.value, "actions": len(best.steps),
                          "breakdown": evaluator.breakdown(best.state, self.side)}
        if deep is not None:
            self.last_plan.update({"chosenValue": best.value, "deep": deep[1], "flipped": deep[2]})
        # 실행용: 각 행동의 "행동 전 판 서명"(첫 행동은 지금 판)
        plan = []
        before = signature(state)
        for action, after_signature in best.steps:
            plan.append((action, before, after_signature))
            before = after_signature
        return plan

    def idle_cost(self, node: _Node) -> float:
        """행동 규칙(PK6): 이 판에서 아직 이동도 공격도 하지 않은 우리 유닛마다 유닛 전력(공격력 × 최대HP, 메인은 × 메인 배수)
        × must_act. 이번 턴에 이미 이동한 유닛(MOVED)과 죽은 유닛은 세지 않는다. 끄면 0."""
        rate = self.config.must_act
        if rate <= 0:
            return 0.0
        total = 0.0
        for uid in node.remaining:
            unit = node.state.units.get(uid)
            if unit is None or not unit.alive or unit.use is not ActionUse.AVAILABLE:
                continue
            power = unit.attack * unit.max_hp
            total += rate * (power * self.config.main_weight if unit.is_main else power)
        return total

    def _plan_value(self, node: _Node) -> float:
        """계획을 고를 때의 값: 빠른 판 값 − 행동 규칙 벌점."""
        return node.value - self.idle_cost(node)

    def _keep(self, ranked: list[_Node]) -> list[_Node]:
        """빠른 V 순으로 줄 선 자식에서 빔에 남길 K개. 빔 다양성을 켜면 결과 열쇠마다 최대 distinct개
        (같은 열쇠 안에서는 빠른 V가 큰 것, 같으면 먼저 나온 것). 설계 planner-beam-diversity D2."""
        beam, limit = self.config.beam, self.config.distinct
        if limit <= 0:
            return ranked[:beam]
        kept, counts = [], {}
        for node in ranked:
            key = result_key(node.state, self.side)
            if counts.get(key, 0) >= limit:
                continue
            counts[key] = counts.get(key, 0) + 1
            kept.append(node)
            if len(kept) == beam:
                break
        return kept

    def _rerank(self, pool: list[_Node], evaluator: Evaluator, seed: int,
                state: BattleState) -> tuple[_Node, dict, bool] | None:
        """빠른 V 상위 M개를 깊은 평가로 다시 매겨 (고른 판, 그 깊은 평가 내역, 빠른 V 1등과 다른가).
        후보가 하나뿐이면 None. 고르기는 `_pick_deep`(동점이면 먼저 모은 것, 동점 깨기를 켜면 씨앗으로)."""
        top = sorted(pool, key=lambda n: -self._plan_value(n))[:self.config.rerank_count]
        if len(top) < 2:
            return None
        started = time.perf_counter()
        chosen, chosen_breakdown = self._pick_deep(self._deep_ranked(top, evaluator, seed), state)
        self.stats.reranks += 1
        self.stats.deep_evals += len(top)
        flipped = chosen is not top[0]
        self.stats.flips += flipped
        self.stats.deep_seconds += time.perf_counter() - started
        return chosen, chosen_breakdown, flipped

    def _deep_ranked(self, top: list[_Node], evaluator: Evaluator, seed: int) -> list[tuple[_Node, dict]]:
        """후보마다 (판, 깊은 평가 내역)을 깊은 값이 큰 차례로. 같으면 모은 차례(정렬이 안정적이다).
        1등은 옛 규칙("더 클 때만 바꿈")과 같다. 고르기와 첫 수 탐침(sim/opening_probe.py)이 함께 쓴다."""
        scored = []
        for node in top:
            breakdown = evaluator.deep_breakdown(node.state, self.side, seed)
            idle = self.idle_cost(node)
            if idle:     # 행동 규칙: 깊은 평가 값에서도 같은 벌점을 뺀다(끄면 옛 내역 그대로)
                breakdown = dict(breakdown, idleCost=idle, total=breakdown["total"] - idle)
            scored.append((node, breakdown))
        return sorted(scored, key=lambda item: -item[1]["total"])

    def _pick_deep(self, ranked: list[tuple[_Node, dict]], state: BattleState) -> tuple[_Node, dict]:
        """깊은 평가 순위 목록에서 둘 것: 1등과 같은 값(차이 TIE_EPSILON 이하)이 동점 묶음."""
        best_total = ranked[0][1]["total"]
        tied = [item for item in ranked if best_total - item[1]["total"] <= TIE_EPSILON]
        return self._choose(tied, ranked[0], state)

    def _choose(self, tied: list, default, state: BattleState):
        """동점 묶음에서 하나: 끄면 default(먼저 모은 것), 켜면 동점 깨기 난수로. 묶음이 둘 이상이면 통계에 센다."""
        if len(tied) < 2:
            return default
        self.stats.ties += 1
        if not self.config.seeded_ties:
            return default
        rng = random.Random(tie_seed(self._battle_seed, state, self.side, self.stats.plans))
        chosen = tied[rng.randrange(len(tied))]
        self.stats.tie_changes += chosen is not default
        return chosen

    def _step_signatures(self, state: BattleState, option: Option):
        """옵션의 행동마다 (행동, 그 뒤 판 서명)."""
        current = state
        for action in option.actions():
            current = simulate(current, [action])
            yield action, signature(current)

    def _candidates(self, state: BattleState, unit: Unit, evaluator: Evaluator):
        """유닛 하나의 확장 후보: 공격 조합 전부 + 이동만 상위 move_only개 → V 상위 per_unit개."""
        if self.intent is not None:
            return self._intent_candidates(state, unit, evaluator)
        config = self.config
        attacks, moves = [], []
        # 속도 개선 SP1: 이동 + 공격은 빠른 점수 상위 도착 칸에서만 만든다(끄면 None = 옛 동작)
        attack_cells = Evaluator.best_cells(
            attack_destinations(state, unit) if config.move_attack_cells > 0 else [],
            lambda cell: evaluator.move_attack_score(state, unit, cell), config.move_attack_cells)
        for option in unit_options(state, unit, attack_cells=attack_cells):
            (attacks if option.attack is not None else moves).append(option)
        if moves:
            moves.sort(key=lambda o: -self._quick_move_score(state, unit, o, evaluator))
            moves = moves[:config.move_only]
        scored = []
        for option in attacks + moves:
            after = simulate(state, option.actions())
            self.stats.nodes += 1
            scored.append((option, after, evaluator.value(after, self.side)))
        scored.sort(key=lambda item: -item[2])
        return scored[:config.per_unit]

    def _intent_candidates(self, state: BattleState, unit: Unit, evaluator: Evaluator):
        """의도 층이 있을 때의 후보. 만들고 매기는 방법은 `_candidates`와 같고, 이동만 하는 후보를 상위 move_only개로
        자르기 **전에** 국면의 규칙으로 거른다(설계 §1). 모으는 턴에는 공격 후보를 만들지 않는다(G1)."""
        config, intent = self.config, self.intent
        if intent.gathering:
            attack_cells = set()        # 이동 + 공격을 만들지 않는다(제자리 공격은 아래에서 버린다)
        else:
            attack_cells = Evaluator.best_cells(
                attack_destinations(state, unit) if config.move_attack_cells > 0 else [],
                lambda cell: evaluator.move_attack_score(state, unit, cell), config.move_attack_cells)
        attacks, moves = [], []
        for option in unit_options(state, unit, attack_cells=attack_cells):
            (attacks if option.attack is not None else moves).append(option)
        scored = []
        if intent.gathering:
            moves = intent.gather_moves(state, unit, moves, evaluator)
        else:
            for option in attacks:      # 공격 후보는 옛 길에서도 모두 엔진으로 돌린다. 돌린 판으로 주 대상을 맞혔는지 본다
                after = simulate(state, option.actions())
                self.stats.nodes += 1
                scored.append((option, after, evaluator.value(after, self.side)))
            scored, moves = intent.rush_options(state, unit, scored, moves)
        if moves:
            moves = sorted(moves, key=lambda o: -self._quick_move_score(state, unit, o, evaluator))[:config.move_only]
        for option in moves:
            after = simulate(state, option.actions())
            self.stats.nodes += 1
            scored.append((option, after, evaluator.value(after, self.side)))
        scored.sort(key=lambda item: -item[2])
        return scored[:config.per_unit]

    def _quick_move_score(self, state: BattleState, unit: Unit, option: Option, evaluator: Evaluator) -> float:
        """이동만 하는 후보를 엔진 없이 빠르게: 그 칸에서의 다음 턴 기회 − 겁 × 그 칸에서 맞을 피해
        − 그 칸의 G1 몫(승리 대상 걸음을 켰을 때, 설계 goal-pressure P5).
        성격 세팅 손잡이를 켰으면 판 값과 같은 성격 항을 유닛 하나 몫으로 건다(성격 세팅 계획 §7.5, 12-02 사용자 결정):
        기회 × 역할 기회 배수, 맞을 피해 × 겁 배수(홀로 노출·역할), RIDER 거리는 별동대 대상, 그리고 전열 + 별동대 기회 − 뭉침."""
        cell = option.move.path[-1]
        moved = replace(unit, cell=cell)
        targets = evaluator._targets(state, self.side)
        _, _, gain = evaluator._best_strike(state, moved, targets, own=True)
        loss = evaluator.danger_loss(state, unit, cell)
        persona = self.config.persona_on
        if gain == 0:   # 칠 대상이 없으면 가까워지는 쪽(거리 대상은 판 값과 같은 것: VF1을 켜면 잡은 대상의 칸도)
            step_targets = evaluator.step_targets(state, self.side)
            if persona:
                step_targets = evaluator.move_step_targets(state, moved, self.side, step_targets)
            field = evaluator._distance_field(state, step_targets)
            gain = -self.config.step_penalty * self.config.step_units(field.get(cell, 99))
        elif persona:
            gain *= evaluator.chance_weight(unit)
        if persona:
            loss *= evaluator.fear_weight(state, moved, self.side)
        score = self.config.opportunity * gain - self.config.fear * loss
        if self.config.goal_step > 0:
            score -= evaluator.goal_penalty(state, moved, cell, evaluator.win_targets(state, self.side))
        if persona:
            score += evaluator.persona_move_share(state, moved, self.side)
        return score
