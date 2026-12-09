"""룰의 바닥 안에서 고르는 이를 갈아 끼우는 적 정책(LLM 단계).

설계 docs/2026-12-04-llm-unit-choice-design.md, 계획 docs/2026-12-04-llm-unit-choice-plan.md(TP-1~TP-13, §7.2·§7.3).

세 층
  바닥       게임 AI 복제의 두 거르기 그대로다(죽는 칸을 버리고, 제자리보다 낫지 않은 후보를 버린다).
  허용 범위   바닥을 지난 후보 가운데 복제 점수가 최고점 − Δ 이상인 것.
  고르기     범위에 하나면 그것, 둘 이상이면 고르는 이에게 묻는다.

고르는 이
  rand                         무작위. 판 씨앗과 화면 글자로 난수를 만든다(같은 화면에는 같은 것을 고른다).
  t0, t60                      범위 안 후보를 위협 회피 0% / 60%로 다시 점수 매겨 최고점. 동점은 복제와 같은 칸 순서.
  llm:reckless, llm:cautious   성격 지시문을 받은 LLM. 두 순서로 물어 답이 같으면 그 후보, 다르면 룰의 선택.
바닥 없는 설정(제자리 + 후보 전체에서 고른다): pick:rand, llm(중립 지시문, 한 순서).

화면(LLM에게 주는 글)
  복제가 점수에 쓰는 사실과 같은 것만, 점수가 아닌 날것으로 준다. 점수·가중치·룰의 선택·좌표는 주지 않는다.
  화면에 적히는 사실이 글자까지 같은 후보는 하나로 묶어 보인다(좌표가 없어 LLM은 그 둘을 가를 수 없다).
  묶음이 골라지면 그 안에서 룰 점수가 가장 높은 후보를 둔다(동점은 칸 순서).

이름: band<Δ>:rand, band<Δ>:t0, band<Δ>:t60, band<Δ>:llm:reckless, band<Δ>:llm:cautious, pick:rand, llm.
실행기: 게임이 쓸 LlamaLib(core_port/llm_probe의 물음 받기 모드). 설정은 config/llm_runner.json.
"""

from __future__ import annotations

import atexit
from collections import Counter
from dataclasses import dataclass
import hashlib
import json
import os
from pathlib import Path
import queue
import random
import subprocess
import threading
import time

from .game_ai import EngagementField, GameAIPolicy, Scored, terms
from .rules import Attack, common_damage, resolve_attack, self_destruct_damage, surrounding_cells
from .state import BattleState, Unit

ROOT = Path(__file__).resolve().parents[1]
PROMPTS = ROOT / "prompts"
RUNNER_CONFIG = ROOT / "config" / "llm_runner.json"
CACHE_DIR = ROOT / "results" / "llm_cache"
# 성격 지시문(계획 §7.5): 무모는 v2(Q-C1: 성격 단락을 화면의 필드 말로 구체적으로), 신중은 v3(Q-C2: 줄을 셋으로 줄임).
# 앞 판(v1, 신중 v2)은 가름 실험에 쓴 그대로 둔다.
PROMPT_FILES = {"reckless": "battle.persona.v2.reckless.txt", "cautious": "battle.persona.v3.cautious.txt",
                None: "battle.neutral.v1.txt"}
ORDERS = ("fwd", "rev")              # 정해진 순서, 그것을 뒤집은 순서(TP-8)
REPLY_MARK = "@@LLM "                # 확인 프로그램이 답 줄 앞에 붙이는 표시
START_TIMEOUT_S = 180                # 모델을 올리는 시간까지


# ---------------------------------------------------------------- 화면 (TP-5~TP-8)
@dataclass
class Group:
    """화면에서 후보 하나로 보이는 묶음. members가 비어 있으면 제자리다."""
    facts: dict                      # 화면에 적는 사실(id 빼고)
    members: list                    # 이 사실로 보이는 후보들(Scored)
    threat: int                      # 끝나는 칸에서 맞을 수 있는 가장 센 한 방(성격 지표 C1)
    dies: bool
    steps: int | None                # 끝나는 칸에서 공격 칸까지의 걸음(성격 지표 C2). 모르면 None
    order: tuple = ()

    @property
    def hold(self) -> bool:
        return not self.members

    @property
    def best(self) -> Scored | None:
        """묶음 안에서 둘 후보: 룰 점수가 가장 높은 것, 동점은 칸 순서."""
        return min(self.members, key=lambda o: (-o.total, o.intent())) if self.members else None


@dataclass
class View:
    header: dict                     # self, players, allies
    groups: list                     # 정해진 순서: 제자리 → 공격(조준 칸 순) → 이동(도착 칸 순)

    def render(self, order: str = "fwd") -> tuple[str, list[int]]:
        """(화면 글자, 보이는 순서대로의 묶음 번호). 별칭 c1, c2…는 보이는 순서대로 붙는다."""
        indexes = list(range(len(self.groups)))
        if order == "rev":
            indexes.reverse()
        candidates = [{"id": f"c{place + 1}", **self.groups[index].facts} for place, index in enumerate(indexes)]
        text = json.dumps({**self.header, "candidates": candidates}, ensure_ascii=False, separators=(",", ":"))
        return text, indexes


def _labels(state: BattleState, actor: Unit) -> tuple[dict, dict, list, list]:
    """번호: 플레이어 유닛 P1…, 우리 다른 유닛 A1…(둘 다 유닛 번호 순), 행동 유닛 self, 구조물 HQ1…(우리)·PS1…(상대)."""
    players = sorted(state.living(actor.side.other), key=lambda u: u.uid)
    allies = sorted((u for u in state.living(actor.side) if u.uid != actor.uid), key=lambda u: u.uid)
    units = {u.uid: f"P{i}" for i, u in enumerate(players, 1)}
    units.update({u.uid: f"A{i}" for i, u in enumerate(allies, 1)})
    units[actor.uid] = "self"
    structures, own, other = {}, 0, 0
    for structure in sorted(state.structures.values(), key=lambda s: s.sid):
        if not structure.alive:
            continue
        if structure.side is actor.side:
            own += 1
            structures[structure.sid] = f"HQ{own}"
        else:
            other += 1
            structures[structure.sid] = f"PS{other}"
    return units, structures, players, allies


def _estimate(world: BattleState, attacker: Unit, aim, units: dict, structures: dict) -> tuple[list, list, bool]:
    """복제의 어림(rough_benefit)과 같은 계산을 HP로 적는다: 공통 피해 × 적용 비율, 지금 HP까지.
    (상대가 잃는 것, 우리 편이 잃는 것, 상대 메인이 0이 되나). 처치·방어·상성은 세지 않는다."""
    plan = resolve_attack(world, attacker, aim)
    common = common_damage(attacker)
    hits, losses, main_falls = [], [], False
    for hit in sorted(plan.hits, key=lambda h: (h.kind != "unit", h.target)):
        target = world.units[hit.target] if hit.kind == "unit" else world.structures[hit.target]
        lost = max(0, min(common * hit.percent // 100, target.hp))
        name = units[hit.target] if hit.kind == "unit" else structures[hit.target]
        entry = {"target": name, "hpBefore": target.hp, "hpAfter": target.hp - lost}
        if target.side is attacker.side:
            losses.append(entry)
        else:
            hits.append(entry)
            main_falls |= hit.kind == "unit" and target.is_main and target.hp - lost <= 0
    return hits, losses, main_falls


def build_view(decision, actor: Unit, field: EngagementField | None, hold: Scored | None, listed: list,
               blast: bool = True) -> View:
    """유닛 하나의 화면. listed = 보일 후보, hold = 제자리도 후보로 보일 때(바닥 없는 설정)만 준다.
    복제가 어림으로 본 결정(정밀 미리보기가 막힌 결정)에만 쓴다. 지금 편성에서는 늘 그렇다(TP-7)."""
    state = decision.state
    units, structures, players, allies = _labels(state, actor)
    header = {
        "self": {"unit": actor.name, "kind": actor.defn.category.name.lower(), "hp": actor.hp, "maxHp": actor.max_hp},
        "players": [{"n": units[u.uid], "unit": u.name, "main": u.is_main, "hp": u.hp, "maxHp": u.max_hp}
                    for u in players],
        "allies": [{"n": units[u.uid], "unit": u.name, "hp": u.hp, "maxHp": u.max_hp} for u in allies],
    }
    known = field is not None and not field.truncated
    origin = actor.cell
    bomb = blast and self_destruct_damage(actor) is not None

    def steps(cell):
        return field.costs.get(cell) if known else None

    def place(facts: dict, cell) -> tuple[int, bool]:
        """끝나는 칸에서 보는 사실(모든 후보 공통): 다음 플레이어 턴의 가장 센 한 방, 다음 턴에 칠 수 있나, 자폭 둘레."""
        damage = decision.threat.get(cell, 0)
        dies = damage > 0 and damage >= actor.hp
        facts["nextPlayerTurn"] = {"maxHit": damage, "hpAfter": max(0, actor.hp - damage), "dies": dies}
        if field is not None:
            facts["canStrikeNextTurn"] = field.next_turn(cell) > 0
        if bomb:
            around = surrounding_cells(cell)
            near = [u for u in state.living() if u.uid != actor.uid and u.cell in around]
            facts["blastIfKilledHere"] = {"players": sum(u.side is not actor.side for u in near),
                                          "allies": sum(u.side is actor.side for u in near)}
        return damage, dies

    groups: list[Group] = []
    if hold is not None:
        facts = {"action": "wait"}
        damage, dies = place(facts, origin)
        groups.append(Group(facts, [], damage, dies, steps(origin)))
    seen: dict[str, Group] = {}
    for option in sorted(listed, key=Scored.intent):
        if option.kind == "attack":
            hits, losses, main_falls = _estimate(state, actor, option.action.aim, units, structures)
            facts = {"action": "attack", "estimate": True, "hits": hits, "allyLosses": losses,
                     "self": {"hpAfter": actor.hp}, "battle": "enemy_wins" if main_falls else "continues"}
            cell = origin
        else:
            cell = option.endpoint
            after = None
            if field is not None and field.is_attack_position(cell):
                moved = decision._relocated(actor, cell)
                found, aim = decision._followup_aim(moved, actor.uid, field)
                if found:
                    hits, losses, _ = _estimate(moved, moved.units[actor.uid], aim, units, structures)
                    after = {"estimate": True, "hits": hits, "allyLosses": losses}
            # 이동한 칸 수는 적지 않는다(Q-F2, 2026-12-04): 복제의 점수에 없는 구별이라, 나머지 사실이 같은 이동은 하나로 묶인다.
            facts = {"action": "move",
                     "stepsToAttackCell": {"before": steps(origin), "after": steps(cell)}, "attackAfterMove": after}
        damage, dies = place(facts, cell)
        key = json.dumps(facts, ensure_ascii=False, sort_keys=True)
        if key in seen:
            seen[key].members.append(option)
        else:
            seen[key] = Group(facts, [option], damage, dies, steps(cell))
            groups.append(seen[key])
    return View(header, groups)


# ---------------------------------------------------------------- 답의 형식과 읽기 (TP-10, TP-11)
def answer_schema(aliases: list[str], reason: bool = False) -> dict:
    """응답 형식. 측정에서는 점수와 선택만 받는다(§7.2). reason = 결정 시각화용으로 이유 문장까지 받을 때."""
    count = len(aliases)
    properties = {"scores": {"type": "array", "items": {"type": "integer", "minimum": 0, "maximum": 10},
                             "minItems": count, "maxItems": count},
                  "choice": {"type": "string", "enum": list(aliases)}}
    required = ["scores", "choice"]
    if reason:
        properties["reason"] = {"type": "string", "maxLength": 80}
        required.append("reason")
    return {"type": "object", "properties": properties, "required": required}


def read_answer(raw: str, aliases: list[str]) -> tuple[list | None, str | None, str]:
    """(점수, 고른 별칭, 오류 종류). 형식을 강제해도 코드에서 다시 본다. 오류 종류 ""는 통과다."""
    try:
        data = json.loads(raw)
    except (json.JSONDecodeError, TypeError):
        return None, None, "parse"
    if not isinstance(data, dict):
        return None, None, "parse"
    scores = data.get("scores")
    if (not isinstance(scores, list) or len(scores) != len(aliases)
            or not all(type(x) is int and 0 <= x <= 10 for x in scores)):
        return None, None, "scores"
    if data.get("choice") not in aliases:
        return scores, None, "choice"
    return scores, data["choice"], ""


# ---------------------------------------------------------------- 실행기와 저장한 답 (TP-10, TP-12, §7.2)
def load_runner_config(path: Path | None = None) -> dict:
    path = Path(os.environ.get("LLM_RUNNER_CONFIG") or path or RUNNER_CONFIG)
    return json.loads(path.read_text(encoding="utf-8"))


class LlamaLibRunner:
    """확인 프로그램(core_port/llm_probe)의 물음 받기 모드를 띄워 놓고 묻는다. 요청은 한 번에 하나다.
    설정과 문법은 에이전트에 걸리고 프롬프트 캐시는 꺼져 있다(§7.2에서 같은 입력에 같은 답이 확인된 길)."""

    def __init__(self, config: dict | None = None):
        self.config = config or load_runner_config()
        self.identity = {"runner": self.config["runner"], "version": self.config["version"],
                         "backend": self.config["backend"], "model": Path(self.config["model"]).name,
                         "options": self.config["options"], "cachePrompt": bool(self.config.get("cachePrompt", False))}
        self.timeout = self.config.get("timeoutSeconds", 180)
        self.load_ms: int | None = None
        self._proc: subprocess.Popen | None = None
        self._lines: queue.Queue | None = None
        self._reader: threading.Thread | None = None
        self._next = 0

    def _path(self, value: str) -> Path:
        path = Path(value)
        return path if path.is_absolute() else ROOT / path

    def _start(self) -> None:
        exe, model = self._path(self.config["exe"]), self._path(self.config["model"])
        if not exe.exists() or not model.exists():
            raise RuntimeError(f"실행기나 모델 파일이 없습니다: {exe if not exe.exists() else model}")
        env = {**os.environ, "LLM_PROBE_CACHE": "1" if self.identity["cachePrompt"] else "0"}
        self._proc = subprocess.Popen([str(exe), str(model), "serve"], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                      stderr=subprocess.DEVNULL, env=env)
        self._lines = queue.Queue()
        self._reader = threading.Thread(target=self._read, args=(self._proc, self._lines), daemon=True)
        self._reader.start()
        message, problem = self._wait(lambda m: m.get("ready") is True, START_TIMEOUT_S)
        if message is None:
            self.close(kill=True)
            raise RuntimeError(f"실행기가 준비되지 않았습니다({problem})")
        self.load_ms = message.get("loadMs")

    @staticmethod
    def _read(proc: subprocess.Popen, lines: queue.Queue) -> None:
        for raw in proc.stdout:
            text = raw.decode("utf-8", errors="replace").rstrip("\r\n")
            if text.startswith(REPLY_MARK):
                try:
                    lines.put(json.loads(text[len(REPLY_MARK):]))
                except json.JSONDecodeError:
                    pass
        lines.put(None)                              # 프로세스가 끝났다

    def _wait(self, accept, timeout: float) -> tuple[dict | None, str]:
        deadline = time.monotonic() + timeout
        while True:
            left = deadline - time.monotonic()
            if left <= 0:
                return None, "timeout"
            try:
                message = self._lines.get(timeout=left)
            except queue.Empty:
                return None, "timeout"
            if message is None:
                return None, "runner"
            if accept(message):
                return message, ""

    def ask(self, system: str, user: str, schema: dict) -> dict:
        """요청 하나. {"ok", "content", "ms", …} 또는 {"ok": False, "kind": timeout|runner|request, "error"}."""
        started = time.perf_counter()

        def failed(kind: str, error: str) -> dict:
            return {"ok": False, "kind": kind, "error": error, "ms": round((time.perf_counter() - started) * 1000)}

        try:
            if self._proc is None or self._proc.poll() is not None:
                self._start()
                started = time.perf_counter()        # 모델을 올린 시간은 요청 지연에 넣지 않는다
            self._next += 1
            ident = self._next
            body = {"id": ident, "system": system, "user": user, "schema": schema, **self.config["options"]}
            self._proc.stdin.write(json.dumps(body, ensure_ascii=False).encode("utf-8") + b"\n")
            self._proc.stdin.flush()
        except (OSError, RuntimeError) as error:
            self.close(kill=True)
            return failed("runner", str(error))
        message, problem = self._wait(lambda m: m.get("id") == ident, self.timeout)
        if message is None:
            self.close(kill=True)                    # 다음 요청에서 다시 띄운다
            return failed(problem, "응답 없음")
        if not message.get("ok"):
            return failed("request", str(message.get("error", "")))
        return {"ok": True, "content": message.get("content") or "", "ms": message.get("ms"),
                "wallMs": round((time.perf_counter() - started) * 1000),
                "tokensEvaluated": message.get("tokensEvaluated"), "tokensPredicted": message.get("tokensPredicted"),
                # 시간 내역: 입력을 읽는 데 든 시간과 답을 쓰는 데 든 시간(실행기가 잰 값)
                "promptMs": message.get("promptMs"), "predictedMs": message.get("predictedMs"),
                "stop": message.get("stop")}

    def close(self, kill: bool = False) -> None:
        proc, self._proc = self._proc, None
        if proc is None:
            return
        try:
            if not kill and proc.poll() is None:
                proc.stdin.write(b'{"quit":true}\n')
                proc.stdin.flush()
                proc.wait(timeout=10)
        except (OSError, subprocess.TimeoutExpired):
            pass
        if proc.poll() is None:
            proc.kill()
        try:
            proc.wait(timeout=10)
        except subprocess.TimeoutExpired:
            pass
        self._reader.join(timeout=5)                 # 프로세스가 끝나면 읽는 스레드도 입력 끝을 보고 끝난다
        for stream in (proc.stdin, proc.stdout):
            try:
                stream.close()
            except OSError:
                pass


class AnswerCache:
    """저장한 답. 열쇠 = 실행기·모델·조건·지시문·화면·형식 글자 전체의 SHA256. 파일에는 줄을 덧붙이기만 한다.
    path가 None이면 메모리에만 둔다(시험용)."""

    def __init__(self, path: Path | None = None):
        self.path = path
        self._items: dict[str, dict] | None = None
        self.skipped = 0                 # 읽지 못해 건너뛴 줄(쓰는 도중에 PC가 꺼지면 끝줄이 깨진다)
        self._torn = False               # 파일이 줄바꿈으로 끝나지 않는다: 다음에 덧붙일 때 줄부터 바꾼다

    @staticmethod
    def key(identity: dict, system: str, user: str, schema: dict) -> str:
        whole = json.dumps({"runner": identity, "system": system, "user": user, "schema": schema},
                           ensure_ascii=False, sort_keys=True)
        return hashlib.sha256(whole.encode("utf-8")).hexdigest()

    def _load(self) -> dict[str, dict]:
        if self._items is None:
            self._items = {}
            if self.path is not None and self.path.exists():
                # 깨진 줄은 건너뛴다. 2026-12-05에 PC가 갑자기 꺼져 파일 끝이 0으로 채워진 일이 있었다. 그 줄의 답은
                # 다시 물으면 된다(같은 입력에 같은 답). 파일은 고치지 않고 그대로 둔다.
                raw = self.path.read_bytes()
                self._torn = bool(raw) and not raw.endswith(b"\n")
                for line in raw.split(b"\n"):
                    if not line.strip(b" \t\r\x00"):
                        self.skipped += bool(line)
                        continue
                    try:
                        item = json.loads(line.decode("utf-8"))
                        self._items[item["key"]] = item
                    except (UnicodeDecodeError, json.JSONDecodeError, KeyError, TypeError):
                        self.skipped += 1
        return self._items

    def get(self, key: str) -> dict | None:
        return self._load().get(key)

    def put(self, key: str, content: str, meta: dict) -> None:
        item = {"key": key, "content": content, **meta}
        self._load()[key] = item
        if self.path is not None:
            self.path.parent.mkdir(parents=True, exist_ok=True)
            with self.path.open("a", encoding="utf-8", newline="\n") as handle:
                handle.write(("\n" if self._torn else "") + json.dumps(item, ensure_ascii=False) + "\n")
            self._torn = False


def cache_path(identity: dict) -> Path:
    """실행기·방식·모델·조건마다 파일 하나."""
    digest = hashlib.sha256(json.dumps(identity, ensure_ascii=False, sort_keys=True).encode("utf-8")).hexdigest()[:12]
    return CACHE_DIR / f"{identity['runner']}{identity['version']}_{identity['backend']}_{digest}.jsonl"


_SHARED: dict = {}


def shared_runner() -> LlamaLibRunner:
    """판마다 정책을 새로 만들어도 실행기 프로세스는 하나를 계속 쓴다."""
    if "runner" not in _SHARED:
        _SHARED["runner"] = LlamaLibRunner()
        atexit.register(_SHARED["runner"].close)
    return _SHARED["runner"]


def shared_cache(identity: dict) -> AnswerCache:
    path = cache_path(identity)
    return _SHARED.setdefault(("cache", str(path)), AnswerCache(path))


def _stable_int(text: str) -> int:
    return int(hashlib.sha256(text.encode("utf-8")).hexdigest()[:16], 16)


# ---------------------------------------------------------------- 정책
class PickerPolicy(GameAIPolicy):
    """게임 AI 복제에서 고르는 부분만 바꾼 정책. 후보 만들기·점수·유닛 순서는 복제 그대로다."""

    def __init__(self, picker: str, *, delta: int | None = None, persona: str | None = None, rescore: int | None = None,
                 runner=None, cache="shared", label: str | None = None):
        """picker = rand | rule | llm. delta = 허용 범위의 폭(None이면 바닥 없는 설정: 제자리 + 후보 전체).
        rescore = picker가 rule일 때 다시 매길 위협 회피 %. persona = picker가 llm이고 바닥이 있을 때 reckless | cautious.
        runner·cache = LLM 실행기와 저장한 답(주지 않으면 설정 파일의 것). cache=None이면 저장하지 않는다."""
        super().__init__("asset")
        self.floor = delta is not None
        if picker not in ("rand", "rule", "llm"):
            raise ValueError(f"모르는 고르는 이: {picker}")
        if self.floor and delta < 0:
            raise ValueError(f"허용 범위의 폭은 0 이상이어야 합니다: {delta}")
        if picker == "rule" and (not self.floor or rescore is None or rescore < 0):
            raise ValueError("룰 성격은 허용 범위 안에서만 고르고 위협 회피 %가 있어야 합니다")
        if picker == "llm" and self.floor != (persona is not None):
            raise ValueError("바닥 있는 LLM은 성격이 있어야 하고, 바닥 없는 LLM은 성격이 없어야 합니다")
        if persona not in PROMPT_FILES:
            raise ValueError(f"모르는 성격: {persona}")
        self.picker, self.delta, self.persona, self.rescore = picker, delta, persona, rescore
        self.label = label or picker
        self.name = f"enemy-{self.label}"
        self.orders = ORDERS if self.floor else ORDERS[:1]
        self.system = self.system_sha256 = None
        self.runner = self.cache = None
        if picker == "llm":
            raw = (PROMPTS / PROMPT_FILES[persona]).read_bytes()
            self.system, self.system_sha256 = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
            self.runner = runner if runner is not None else shared_runner()
            self.cache = shared_cache(self.runner.identity) if cache == "shared" else cache
        self._seed = 0
        self._out: Path | None = None
        self._stage = self._player = ""
        self.decisions: list[dict] = []          # 실행 폴더가 없을 때(시험)만 여기에 쌓는다
        self.requests: list[dict] = []
        self._reset()

    # ---- 판과 실행 폴더 ----
    def _reset(self) -> None:
        self.stats = Counter()
        self.errors = Counter()
        self.llm_ms = 0

    def begin_battle(self, seed: int) -> None:
        self._seed = seed
        self._reset()

    def attach_run(self, out: Path, stage: str, player: str) -> None:
        """실행 폴더와 판 이름을 받는다(sim/run.py의 연결 줄). 결정·요청 기록을 그 폴더에 남긴다."""
        self._out, self._stage, self._player = Path(out), stage, player
        path = self._out / "picker_run.json"
        known = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
        if self.name not in known:
            known[self.name] = self.describe()
            path.write_bytes((json.dumps(known, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))

    def describe(self) -> dict:
        info = {"picker": self.picker, "delta": self.delta, "floor": self.floor, "persona": self.persona,
                "rescoreThreatPercent": self.rescore, "orders": list(self.orders)}
        if self.picker == "llm":
            info.update(prompt=PROMPT_FILES[self.persona], promptSha256=self.system_sha256,
                        runner=getattr(self.runner, "identity", None),
                        answer="scores+choice")
        return info

    def battle_summary(self) -> dict:
        """판 기록의 planner 칸에 싣는 요약(sim/run.py의 연결 줄)."""
        summary = {"picker": self.label, **{key: self.stats[key] for key in
                                           ("decisions", "multi", "single", "picked", "adopted", "disagree", "error",
                                            "unsupported", "requests", "cached", "choiceNotMax")}}
        summary["errors"] = dict(self.errors)
        summary["llm_seconds"] = round(self.llm_ms / 1000, 3)
        return summary

    def _write(self, name: str, row: dict, memory: list) -> None:
        if self._out is None:
            memory.append(row)
            return
        with (self._out / name).open("a", encoding="utf-8", newline="\n") as handle:
            handle.write(json.dumps(row, ensure_ascii=False) + "\n")

    # ---- 고르는 자리 ----
    def choose(self, decision, actor: Unit, field, hold: Scored, options: list, kept: list) -> Scored | None:
        rule = super().choose(decision, actor, field, hold, options, kept)
        if self.floor:
            if not kept:
                return None
            top = max(o.total for o in kept)
            listed = [o for o in kept if o.total >= top - self.delta]
        else:
            if not options:
                return None
            listed = list(options)
        if not decision.blocked:
            # 정밀 미리보기가 켜진 결정은 화면을 만들지 않는다(지금 편성에서는 생기지 않는다). 룰의 선택을 둔다.
            self.stats["decisions"] += 1
            self.stats["unsupported"] += 1
            return rule
        view = build_view(decision, actor, field, None if self.floor else hold, listed, blast=self.self_destruct)
        groups = view.groups
        rule_index = next((i for i, g in enumerate(groups) if rule is not None and any(m is rule for m in g.members)), 0)
        if len(groups) == 1:
            picked, how = 0, "single"
        else:
            self.stats["multi"] += 1
            picked, how = self._pick(decision, actor, view, listed, rule_index)
        self.stats["decisions"] += 1
        self.stats[how] += 1
        self._write("decisions.jsonl", {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name,
            "round": decision.state.round, "uid": actor.uid, "unit": actor.name,
            "options": len(options), "kept": len(kept),
            "listed": [{"kind": "hold" if g.hold else g.members[0].kind, "n": len(g.members),
                        "total": hold.total if g.hold else g.best.total, "threat": g.threat, "dies": g.dies,
                        "steps": g.steps, "at": None if g.hold else _where(g.best)} for g in groups],
            "rule": rule_index, "picked": picked, "how": how}, self.decisions)
        chosen = groups[picked]
        if chosen.hold:
            decision.reasons[actor.uid] = "picked_hold"
            return None
        return chosen.best

    def _pick(self, decision, actor: Unit, view: View, listed: list, rule_index: int) -> tuple[int, str]:
        groups = view.groups
        if self.picker == "rand":
            rng = random.Random(_stable_int(f"{self._seed}|{view.render('fwd')[0]}"))
            return rng.randrange(len(groups)), "picked"
        if self.picker == "rule":
            weights = dict(self.weights_for(actor), threatPercent=self.rescore)
            best = min(listed, key=lambda o: (-(terms(o.facts, weights)["total"] + o.detail.get("extraPenalty", 0)),
                                              o.intent()))
            return next(i for i, g in enumerate(groups) if any(m is best for m in g.members)), "picked"
        picks = []
        for order in self.orders:
            index = self._ask(decision, actor, view, order, rule_index)
            if index is None:
                return rule_index, "error"           # 형식 오류·응답 없음·시간 초과는 룰의 선택(TP-11)
            picks.append(index)
        if len(set(picks)) == 1:
            return picks[0], "adopted" if self.floor else "picked"
        return rule_index, "disagree"                # 순서에 따라 바뀌는 답은 두지 않는다(LB7)

    def _ask(self, decision, actor: Unit, view: View, order: str, rule_index: int) -> int | None:
        """한 순서로 묻는다. 고른 묶음 번호, 못 읽으면 None."""
        text, indexes = view.render(order)
        aliases = [f"c{place + 1}" for place in range(len(indexes))]
        schema = answer_schema(aliases)
        key = AnswerCache.key(self.runner.identity, self.system, text, schema)
        saved = self.cache.get(key) if self.cache is not None else None
        if saved is not None:
            reply = {"ok": True, "content": saved["content"], "ms": None}
            self.stats["cached"] += 1
        else:
            reply = self.runner.ask(self.system, text, schema)
            self.stats["requests"] += 1
            self.llm_ms += reply.get("wallMs") or reply.get("ms") or 0
        scores = alias = None
        kind = "" if reply["ok"] else reply.get("kind", "request")
        if not kind:
            scores, alias, kind = read_answer(reply["content"], aliases)
        if not kind and saved is None and self.cache is not None:
            self.cache.put(key, reply["content"], {"ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                                                   "tokensPredicted": reply.get("tokensPredicted")})
        index = indexes[aliases.index(alias)] if not kind else None
        not_max = bool(not kind and scores[aliases.index(alias)] != max(scores))
        self.stats["choiceNotMax"] += not_max
        if kind:
            self.errors[kind] += 1
        self._write("llm_requests.jsonl", {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name,
            "round": decision.state.round, "uid": actor.uid, "unit": actor.name, "order": order,
            "prompt": PROMPT_FILES[self.persona], "user": text,
            "aliases": {alias_: _action_text(view.groups[i]) for alias_, i in zip(aliases, indexes)},
            "ruleAlias": aliases[indexes.index(rule_index)],
            "content": reply.get("content"), "scores": scores, "choice": alias, "choiceIsMax": None if kind else not not_max,
            "error": kind, "errorDetail": reply.get("error", ""), "ms": reply.get("ms"), "wallMs": reply.get("wallMs"),
            "promptMs": reply.get("promptMs"), "predictedMs": reply.get("predictedMs"),
            "tokensEvaluated": reply.get("tokensEvaluated"), "tokensPredicted": reply.get("tokensPredicted"),
            "cached": saved is not None, "key": key}, self.requests)
        return index


def _where(option: Scored):
    """그 후보의 칸: 공격이면 조준, 이동이면 도착 칸(기록용. 화면에는 없다)."""
    if isinstance(option.action, Attack):
        aim = option.action.aim
        return list(aim) if isinstance(aim, tuple) else str(aim)
    return list(option.endpoint)


def _action_text(group: Group) -> str:
    if group.hold:
        return "hold"
    return f"{group.best.kind} {_where(group.best)}" + (f" (+{len(group.members) - 1})" if len(group.members) > 1 else "")


def picker_from_name(name: str, runner=None, cache="shared") -> PickerPolicy:
    """band<Δ>:rand | band<Δ>:t<위협 회피 %> | band<Δ>:llm:reckless | band<Δ>:llm:cautious | pick:rand | llm."""
    head, *rest = name.split(":")
    if name == "pick:rand":
        return PickerPolicy("rand", label=name)
    if name == "llm":
        return PickerPolicy("llm", runner=runner, cache=cache, label=name)
    if head.startswith("band") and head[4:].isdigit():
        delta = int(head[4:])
        if rest == ["rand"]:
            return PickerPolicy("rand", delta=delta, label=name)
        if len(rest) == 1 and rest[0][:1] == "t" and rest[0][1:].isdigit():
            return PickerPolicy("rule", delta=delta, rescore=int(rest[0][1:]), label=name)
        if len(rest) == 2 and rest[0] == "llm" and rest[1] in ("reckless", "cautious"):
            return PickerPolicy("llm", delta=delta, persona=rest[1], runner=runner, cache=cache, label=name)
    raise ValueError(f"모르는 고르는 이 이름: {name} (band<Δ>:rand, band<Δ>:t0, band<Δ>:t60, band<Δ>:llm:reckless, "
                     "band<Δ>:llm:cautious, pick:rand, llm)")
