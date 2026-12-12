"""새 룰 tac 위의 여러 턴 계획(MT): 적 턴이 시작할 때 앞으로 세 턴의 명령을 적고, 룰이 이번 턴의 명령으로 모든 유닛을 움직인다.

설계와 판정 선 docs/2026-12-11-commander-multi-turn-plan-design.md. 룰의 계산(sim/tac_ai.py)과 지금 지휘관(sim/tac_cmd.py)은 고치지 않는다.

한 턴의 명령
  P1 … P4   그 상대를 노린다. 맞히는 수가 있는 유닛은 그 가운데 룰의 최고점을 둔다. 없는 유닛은 룰대로 두되 다가가는 걸음과
            다음 턴의 값은 그 상대만 본다(다른 상대를 칠 수 있으면 친다). 그 상대에게 갈 길이 없는 유닛은 룰 그대로 둔다
  hold      대열을 좁히며 지킨다. 앞줄의 유닛은 제자리에서 버티고, 나머지는 앞줄을 넘지도 물러나지도 않으면서 우리 유닛 쪽으로 붙는다.
            그 칸에서 칠 수 있으면 친다(2026-12-11 사용자 눈 점검 뒤에 wait를 대신한다)
  wait      아무도 움직이지 않는다. 지금 칸에서 칠 수 있으면 친다. 첫 눈 점검에 쓴 것이고 정해 둔 계획(fix)에만 남아 있다
  (없음)    기준 룰 그대로. 두 순서의 답이 이번 턴부터 갈렸거나 못 읽었거나, 노리던 상대가 턴 도중에 쓰러진 뒤
  어느 명령이든 상대 메인을 잡는 수가 있으면 룰처럼 그것을 둔다.

계획을 쓰는 이
  llm              LLM. 상대와 명령을 적는 순서를 뒤집어 두 번 묻고, 두 답이 함께 말한 앞부분만 계획으로 친다
  rule             같은 꼴의 계획을 쓰는 조건문(설계 §6의 네 줄). 노리던 상대를 기억한다
  fix:<명령-명령-…>  정해 둔 계획을 그대로 지킨다(어휘 확인용). 마지막 명령은 끝까지 이어지고, 쓰러진 상대는 건너뛴다

코드는 계획을 대신 지켜 주지 않는다. llm의 계획이 다음 턴에 이어졌다면 LLM이 그 명령을 다시 적은 것이다.
이름: tac:plan:llm, tac:plan:rule, tac:plan:fix:P4-P4-P1.
"""

from __future__ import annotations

from collections import Counter
import hashlib
import json
from pathlib import Path

from .analysis import distance_field
from .rules import EndTurn
from .state import ActionUse, BattleState, Unit
from .tac_ai import Option, TacPolicy, _Context, _manhattan, class_reach
from .tac_cmd import ORDERS, PROMPTS, situation
from .targeting import Side

PROMPT_FILE = "battle.plan.v1.txt"
HOLD = "hold"
WAIT = "wait"                         # 첫 눈 점검의 제자리 명령. LLM과 조건문 계획에는 보이지 않는다
CLOSE_STEP = 100                      # 대열 좁히기: 다른 우리 유닛까지의 걸음 평균이 한 걸음 줄 때의 값 ‰(룰의 전진 한 걸음 값과 같다, 조정하지 않음)
LENGTH = 3                            # 계획의 길이(적 턴)
LOG_KEPT = 3                          # 화면에 보이는 지난 적 턴 수
WRITERS = ("llm", "rule", "fix")


# ---------------------------------------------------------------- 상대의 이름과 화면 (설계 §5.1)
def foe_ids(state: BattleState, side: Side) -> dict[int, str]:
    """상대 유닛 번호 → P1, P2, …. 쓰러진 유닛도 세므로 이름은 판 내내 바뀌지 않는다."""
    return {u.uid: f"P{place}" for place, u in enumerate(
        sorted((u for u in state.units.values() if u.side is side.other), key=lambda u: u.uid), 1)}


def target_rows(policy: TacPolicy, state: BattleState) -> list[dict]:
    """살아 있는 상대마다: 이번 턴에 칠 수 있는 우리 유닛 수, 모두 치면 쓰러지나, 칠 수 있는 칸까지의 가장 적은 걸음.
    이번 턴에 행동할 수 있는 우리 유닛만 센다. policy는 명령이 없는 상태(기준 룰)여야 한다."""
    side = policy.side
    names = foe_ids(state, side)
    reaches = class_reach(state, side.other)
    best: dict[int, dict[int, int]] = {uid: {} for uid in names}        # 상대 → 우리 유닛 → 가장 큰 피해
    steps: dict[int, list[int]] = {uid: [] for uid in names}
    for unit in sorted(state.living(side), key=lambda u: u.uid):
        if unit.use is not ActionUse.AVAILABLE and unit.use is not ActionUse.MOVED:
            continue                                                    # 이번 턴에 막 나온 증원은 아직 행동하지 못한다
        context = _Context(policy, state, unit, reaches)
        for target, cells in context.steps.items():
            if unit.cell in cells:
                steps[target].append(cells[unit.cell])
        for option in policy.options(context):
            if not option.allowed:
                continue
            for target, damage, _ in option.facts["hits"]:
                if target in best:
                    best[target][unit.uid] = max(best[target].get(unit.uid, 0), damage)
    rows = []
    for uid, name in names.items():
        unit = state.units[uid]
        if not unit.alive:
            continue
        rows.append({"id": name, "kind": "main" if unit.is_main else unit.defn.category.name.lower(), "hp": unit.hp,
                     "maxHp": unit.max_hp, "canHit": len(best[uid]), "canKill": sum(best[uid].values()) >= unit.hp,
                     "steps": min(steps[uid], default=None)})
    return rows


def render(view: dict, targets: list[dict], memory: dict | None, order: str = "fwd") -> tuple[str, list[str]]:
    """(화면 글자, 적을 수 있는 명령). 뒤집은 순서는 상대와 명령을 적는 순서만 뒤집는다."""
    orders = [row["id"] for row in targets] + [HOLD]
    if order == "rev":
        targets, orders = targets[::-1], orders[::-1]
    text = json.dumps({"situation": view, "targets": targets, "memory": memory, "orders": orders},
                      ensure_ascii=False, separators=(",", ":"))
    return text, orders


# ---------------------------------------------------------------- 답 (설계 §5.2)
def plan_schema(orders: list[str]) -> dict:
    return {"type": "object",
            "properties": {"aim": {"type": "string", "maxLength": 160},
                           "plan": {"type": "array", "items": {"type": "string", "enum": list(orders)},
                                    "minItems": LENGTH, "maxItems": LENGTH}},
            "required": ["aim", "plan"]}


def read_plan(raw: str, orders: list[str]) -> tuple[list[str] | None, str, str]:
    """(계획, 한 문장, 오류 종류). 형식을 강제해도 코드에서 다시 본다. 오류 종류 ""는 통과다."""
    try:
        data = json.loads(raw)
    except (json.JSONDecodeError, TypeError):
        return None, "", "parse"
    if not isinstance(data, dict):
        return None, "", "parse"
    plan = data.get("plan")
    if not isinstance(plan, list) or len(plan) != LENGTH or any(step not in orders for step in plan):
        return None, "", "plan"
    aim = data.get("aim")
    return plan, aim if isinstance(aim, str) else "", ""


def agreed(first: list[str], second: list[str]) -> list[str]:
    """두 순서의 답이 함께 말한 앞부분."""
    found = []
    for a, b in zip(first, second):
        if a != b:
            break
        found.append(a)
    return found


class PlanAsker:
    """한 화면을 두 순서로 묻는 길. 정책과 측정 도구(기억을 지운 물음, 다른 계획을 끼운 물음)가 같이 쓴다."""

    def __init__(self, runner=None, cache="shared", prompt: str = PROMPT_FILE):
        # LLM 단계의 파일을 고치지 않고 불러 쓴다. LLM을 쓰지 않는 설정은 이 파일 없이 돈다
        from .llm_policy import AnswerCache, shared_runner
        from .tac_llm import _CACHES, cache_path
        raw = (PROMPTS / prompt).read_bytes()
        self.prompt, self.system, self.system_sha256 = prompt, raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
        self.runner = runner if runner is not None else shared_runner()
        if cache == "shared":
            path = cache_path(self.runner.identity)
            cache = _CACHES.setdefault(str(path), AnswerCache(path))
        self.cache, self._key = cache, AnswerCache.key

    def ask(self, view: dict, targets: list[dict], memory: dict | None, order: str) -> dict:
        """한 순서의 답. plan이 None이면 못 읽었거나 답이 없다(error)."""
        text, orders = render(view, targets, memory, order)
        schema = plan_schema(orders)
        key = self._key(self.runner.identity, self.system, text, schema)
        saved = self.cache.get(key) if self.cache is not None else None
        reply = {"ok": True, "content": saved["content"], "ms": None} if saved is not None \
            else self.runner.ask(self.system, text, schema)
        plan, aim, kind = None, "", "" if reply["ok"] else reply.get("kind", "request")
        if not kind:
            plan, aim, kind = read_plan(reply["content"], orders)
        if not kind and saved is None and self.cache is not None:
            self.cache.put(key, reply["content"], {"ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                                                   "tokensPredicted": reply.get("tokensPredicted")})
        return {"order": order, "plan": plan, "aim": aim, "error": kind, "errorDetail": reply.get("error", ""),
                "user": text, "content": reply.get("content"), "ms": reply.get("ms"), "wallMs": reply.get("wallMs"),
                "tokensEvaluated": reply.get("tokensEvaluated"), "tokensPredicted": reply.get("tokensPredicted"),
                "cached": saved is not None, "key": key}

    def both(self, view: dict, targets: list[dict], memory: dict | None) -> tuple[list[str], str, list[dict]]:
        """(함께 말한 계획, 어떻게, 두 답). 어떻게 = adopted | disagree | error."""
        answers = []
        for order in ORDERS:
            answers.append(self.ask(view, targets, memory, order))
            if answers[-1]["plan"] is None:
                return [], "error", answers
        plan = agreed(answers[0]["plan"], answers[1]["plan"])
        return plan, "adopted" if plan else "disagree", answers


# ---------------------------------------------------------------- 조건문 계획 (설계 §6. 재기 전에 고정)
def rule_plan(view: dict, targets: list[dict], held: str | None) -> list[str]:
    """1. 노리던 상대가 살아 있고 이번 턴에 칠 수 있으면 계속 노린다. 2. 아니면 메인을 칠 수 있을 때 메인을 노린다.
    3. 아니면 우리 유닛이 가장 많이 함께 칠 수 있는 상대를 노린다(같으면 남은 체력이 적은 쪽).
    4. 칠 수 있는 상대가 없으면, 우리 유닛 절반 넘게가 다음 상대 턴에 닿을 때는 자리를 지키고(hold) 아니면 가장 가까운 상대를 노린다.
    둘째 · 셋째 칸: 노리는 상대를 이번 턴에 잡을 수 있으면 메인, 아니면 같은 상대. 자리를 지키는 턴의 다음은 가장 가까운 상대."""
    rows = {row["id"]: row for row in targets}
    main = next((row for row in targets if row["kind"] == "main"), None)
    hittable = [row for row in targets if row["canHit"] > 0]
    nearest = min(targets, key=lambda row: (row["steps"] is None, row["steps"] or 0, row["id"]))
    if held in rows and rows[held]["canHit"] > 0:
        chosen = rows[held]
    elif main is not None and main["canHit"] > 0:
        chosen = main
    elif hittable:
        chosen = min(hittable, key=lambda row: (-row["canHit"], row["hp"], row["id"]))
    elif view["nextPlayerTurn"]["reachable"] * 2 > view["own"]["units"]:
        return [HOLD] + [nearest["id"]] * (LENGTH - 1)
    else:
        chosen = nearest
    after = main["id"] if chosen["canKill"] and main is not None else chosen["id"]
    return [chosen["id"]] + [after] * (LENGTH - 1)


# ---------------------------------------------------------------- 정책
class TacPlanPolicy(TacPolicy):
    """턴마다 세 턴짜리 계획을 적고 첫 명령을 두는 정책. 후보 · 점수 식 · 조건 · 유닛 순서 · 이기는 수는 룰 그대로다."""

    def __init__(self, writer: str, *, fixed: list[str] | None = None, side: Side = Side.ENEMY, label: str | None = None,
                 runner=None, cache="shared"):
        if writer not in WRITERS:
            raise ValueError(f"모르는 계획을 쓰는 이: {writer}")
        if (writer == "fix") != bool(fixed):
            raise ValueError("정해 둔 계획은 fix에만, 하나 이상 준다")
        if fixed and any(step not in (HOLD, WAIT) and not (step[:1] == "P" and step[1:].isdigit()) for step in fixed):
            raise ValueError(f"모르는 명령이 있습니다: {fixed}")
        self.writer, self.fixed = writer, list(fixed or [])
        self.asker = PlanAsker(runner, cache) if writer == "llm" else None
        self.step: str | None = None             # 이번 턴의 명령(None = 기준 룰)
        self.turns: list[dict] = []              # 실행 폴더가 없을 때(시험)만 여기에 쌓는다
        self.requests: list[dict] = []
        default = f"tac:plan:{writer}" + (":" + "-".join(self.fixed) if self.fixed else "")
        super().__init__(None, side, label or default)

    # ---- 판과 실행 폴더 ----
    def begin_battle(self, seed: int) -> None:
        super().begin_battle(seed)
        self.step = None
        self._target: int | None = None          # 이번 턴에 노리는 상대의 유닛 번호
        self._front = 0                          # 턴이 시작할 때 상대에게 가장 가까운 우리 유닛의 걸음(hold의 앞줄)
        self._plan_round = None
        self._count = -1                         # 이번이 몇 번째 적 턴인가(0부터)
        self.plan: list[str] = []                # 들고 있는 계획
        self._plan_at = self._plan_made = 0      # 그 계획을 적은 적 턴(번째)과 라운드
        self.log: list[dict] = []                # 지난 적 턴들의 기록(화면에 보이는 꼴)
        self._fallen: list[str] = []             # 쓰러진 상대
        self._held: str | None = None            # 조건문 계획이 노리던 상대
        self._own: set[int] = set()              # 지난 적 턴이 시작할 때 살아 있던 우리 유닛
        self._alive: tuple[int, int] | None = None
        self._foe_hp: dict[int, int] = {}        # 이번 적 턴이 시작할 때 상대의 체력
        self.plan_stats = Counter()
        self.errors = Counter()
        self.llm_ms = 0

    def attach_run(self, out: Path, stage: str, player: str) -> None:
        super().attach_run(out, stage, player)
        path = self._out / "tac_plan_run.json"
        known = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
        if self.name not in known:
            known[self.name] = self.describe()
            path.write_bytes((json.dumps(known, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))

    def describe(self) -> dict:
        info = {"writer": self.writer, "fixed": self.fixed or None, "length": LENGTH, "logKept": LOG_KEPT}
        if self.writer == "rule":
            info["ruleText"] = rule_plan.__doc__
        if self.asker is not None:
            info.update(orders=list(ORDERS), prompt=self.asker.prompt, promptSha256=self.asker.system_sha256,
                        runner=getattr(self.asker.runner, "identity", None), answer="aim+plan")
        return info

    def battle_summary(self) -> dict:
        summary = super().battle_summary()
        summary["plan"] = {key: self.plan_stats[key] for key in
                           ("turns", "adopted", "disagree", "error", "rule", "fix", "foe", "hold", "wait", "none", "requests", "cached")}
        summary["plan"]["errors"] = dict(self.errors)
        summary["plan"]["llm_seconds"] = round(self.llm_ms / 1000, 3)
        return summary

    def _write(self, name: str, row: dict, memory: list) -> None:
        if self._out is None:
            memory.append(row)
            return
        with (self._out / name).open("a", encoding="utf-8", newline="\n") as handle:
            handle.write(json.dumps(row, ensure_ascii=False) + "\n")

    # ---- 적 턴의 처음과 끝 ----
    def act(self, state: BattleState):
        if state.turn_side is self.side and self._plan_round != state.round:
            self._plan_round = state.round
            self._begin_turn(state)
        action = super().act(state)
        if isinstance(action, EndTurn):
            self._close_turn(state)
        return action

    def memory(self) -> dict | None:
        """화면에 보이는 기억: 들고 있는 계획이 이번 턴과 다음 턴에 적어 둔 명령, 쓰러진 상대, 지난 적 턴들의 기록. 첫 턴은 없음."""
        if not self.log:
            return None
        left = self.plan[self._count - self._plan_at:]
        plan = {"madeAtRound": self._plan_made, "thisTurn": left[0], "nextTurn": left[1] if len(left) > 1 else None} \
            if left else None
        return {"plan": plan, "fallen": list(self._fallen), "log": self.log[-LOG_KEPT:]}

    def _begin_turn(self, state: BattleState) -> None:
        if self.step in (HOLD, WAIT):
            self._could = False                  # 명령으로 멈춘 턴은 대치가 아니다(룰의 대치 깨기가 세지 않게 한다)
        self.step = self._target = None          # 화면은 기준 룰로 읽는다
        self._done = set()                       # 지난 턴에 둔 유닛의 표시를 지운다(룰도 이 라운드의 첫 수에서 지운다)
        self._count += 1
        own = {u.uid for u in state.living(self.side)}
        if self.log:
            self.log[-1]["ownLost"] = len(self._own - own)
        players = len(state.living(self.side.other))
        lost = (0, 0) if self._alive is None else (max(0, self._alive[0] - len(own)), max(0, self._alive[1] - players))
        self._own, self._alive = own, (len(own), players)
        self._foe_hp = {u.uid: u.hp for u in state.living(self.side.other)}
        names = foe_ids(state, self.side)
        self._fallen = [name for uid, name in names.items() if not state.units[uid].alive]
        view, targets = situation(self, state, *lost), target_rows(self, state)
        memory = self.memory()
        forecast = memory["plan"]["thisTurn"] if memory is not None and memory["plan"] is not None else None
        plan, how, detail = self._write_plan(state, view, targets, memory)
        if plan:
            self.plan, self._plan_at, self._plan_made = plan, self._count, state.round
        self.step = plan[0] if plan else None
        self._target = next((uid for uid, name in names.items() if name == self.step), None)
        depth = distance_field(state, [u.cell for u in state.living(self.side.other)])
        self._front = min((depth[u.cell] for u in state.living(self.side) if u.cell in depth), default=0)
        self.log.append({"round": state.round, "order": self.step or "none", "ownLost": 0, "hits": []})
        self.plan_stats["turns"] += 1
        self.plan_stats[how] += 1
        self.plan_stats["none" if self.step is None else self.step if self.step in (HOLD, WAIT) else "foe"] += 1
        self._write("tac_plan.jsonl", {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name, "round": state.round,
            "turn": self._count, "situation": view, "targets": targets, "memory": memory, "forecast": forecast,
            "step": self.step, "plan": plan, "how": how, **detail}, self.turns)

    def _close_turn(self, state: BattleState) -> None:
        names = foe_ids(state, self.side)
        self.log[-1]["hits"] = [{"id": names[uid], "hpBefore": before, "hpAfter": max(0, state.units[uid].hp)}
                                for uid, before in sorted(self._foe_hp.items()) if state.units[uid].hp < before]

    def _write_plan(self, state: BattleState, view: dict, targets: list[dict], memory: dict | None) -> tuple[list, str, dict]:
        """(계획, 어떻게, 기록에 더할 것). 빈 계획이면 이번 턴은 기준 룰로 둔다."""
        if self.writer == "fix":
            alive = {row["id"] for row in targets} | {HOLD, WAIT}
            return [step for step in self.fixed[min(self._count, len(self.fixed) - 1):] if step in alive], "fix", {}
        if self.writer == "rule":
            plan = rule_plan(view, targets, self._held)
            self._held = plan[0] if plan[0] != HOLD else self._held
            return plan, "rule", {}
        plan, how, answers = self.asker.both(view, targets, memory)
        for answer in answers:
            self.plan_stats["cached" if answer["cached"] else "requests"] += 1
            self.llm_ms += answer["wallMs"] or answer["ms"] or 0
            if answer["error"]:
                self.errors[answer["error"]] += 1
            self._write("tac_plan_requests.jsonl", {
                "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name, "round": state.round,
                "prompt": self.asker.prompt, **answer}, self.requests)
        return plan, how, {"picks": [answer["plan"] for answer in answers], "aims": [answer["aim"] for answer in answers]}

    # ---- 명령을 두는 자리 (설계 §3) ----
    def _aimed(self, state: BattleState) -> int | None:
        """지금 노리는 상대. 턴 도중에 쓰러졌으면 없다."""
        return self._target if self._target is not None and state.units[self._target].alive else None

    def options(self, context: _Context) -> list[Option]:
        target = self._aimed(context.state)
        if target is not None and context.unit.cell in context.steps.get(target, {}):
            context.steps = {target: context.steps[target]}      # 다가가는 걸음과 다음 턴의 값은 그 상대만 본다
        return super().options(context)

    def choose(self, state: BattleState, unit: Unit, options: list[Option], rule: Option) -> Option:
        if rule.win:
            return rule
        if self.step == WAIT:
            return min((o for o in options if o.path is None), key=Option.order)
        if self.step == HOLD:
            return self._close_ranks(state, unit, options)
        target = self._aimed(state)
        if target is None:
            return rule
        on_it = [o for o in options if any(hit[0] == target for hit in o.facts["hits"])]
        return min(on_it, key=Option.order) if on_it else rule

    def _close_ranks(self, state: BattleState, unit: Unit, options: list[Option]) -> Option:
        """대열 좁히기. 앞줄(상대에게 가장 가까운 걸음)의 유닛은 제자리다. 나머지가 설 수 있는 칸은 제자리와, 앞줄보다 가깝지 않고
        지금보다 멀지 않은 칸(가장 가까운 상대까지의 걸음)이면서 상대 유닛들까지의 거리 합(가로 + 세로)도 늘지 않는 칸이다. 걸음만 보면
        옆으로 돌면서 뒤로 빠지는 칸이 남아 물러나는 것처럼 보인다.
        점수 = 룰의 점수에서 전진을 빼고, 다른 우리 유닛까지의 걸음 평균이 줄어든 만큼을 더한 것."""
        depth = distance_field(state, [u.cell for u in state.living(self.side.other)])
        here = depth.get(unit.cell)
        foes = [u.cell for u in state.living(self.side.other)]

        def away(cell) -> int:
            return sum(_manhattan(cell, foe) for foe in foes)

        ranks = [field for field in (distance_field(state, [u.cell]) for u in state.living(self.side)
                                     if u.uid != unit.uid and u.use is not ActionUse.DEFERRED) if unit.cell in field]

        def closed(option: Option) -> int:
            """줄어든 걸음의 평균 × 값(내림). 닿을 길이 없는 우리 유닛은 세지 않는다."""
            return CLOSE_STEP * sum(field[unit.cell] - field.get(option.cell, field[unit.cell]) for field in ranks) // len(ranks) \
                if ranks else 0

        pool = [o for o in options if o.path is None
                or (here is not None and here > self._front and o.cell in depth
                    and self._front <= depth[o.cell] <= here and away(o.cell) <= away(unit.cell))]
        def order(option: Option) -> tuple:
            _, quiet, shared, _, moved, *rest = option.order()
            return (-(option.total - option.terms["advance"] + closed(option)), quiet, moved, shared, *rest)

        return min(pool, key=order)               # 점수가 같으면 움직이지 않는다(까닭 없이 옆으로 걷지 않게)


# ---------------------------------------------------------------- 이름
def planner_from_name(name: str, side: Side = Side.ENEMY, runner=None, cache="shared") -> TacPlanPolicy:
    """tac:plan:llm | tac:plan:rule | tac:plan:fix:<명령-명령-…>."""
    tokens = name.split(":")
    if tokens[:2] == ["tac", "plan"]:
        if tokens[2:] == ["llm"]:
            return TacPlanPolicy("llm", side=side, label=name, runner=runner, cache=cache)
        if tokens[2:] == ["rule"]:
            return TacPlanPolicy("rule", side=side, label=name)
        if len(tokens) == 4 and tokens[2] == "fix" and tokens[3]:
            return TacPlanPolicy("fix", fixed=tokens[3].split("-"), side=side, label=name)
    raise ValueError(f"모르는 여러 턴 계획 이름: {name} (tac:plan:llm, tac:plan:rule, tac:plan:fix:<명령-명령-…>)")
