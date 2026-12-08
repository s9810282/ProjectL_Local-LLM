"""게임 Core 결정 내보내기(Assets/ResearchEnemyPlanner/CoreDecisionDump)와 게임 AI 복제(sim/game_ai.py)를 맞대 본다.

  python tools/core_compare.py placements <out.tsv>                  # 시뮬레이터 배치 칸을 Core 시험이 읽을 표로
  python tools/core_compare.py definitions <dump 폴더>               # Core가 읽은 유닛 정의와 시뮬레이터 에셋 읽기 견주기
  python tools/core_compare.py compare <dump 폴더> [--out <폴더>]    # 같은 판에서 복제 결정과 비교
  python tools/core_compare.py transitions <dump 폴더>               # Core 행동을 시뮬레이터 엔진에 넣어 다음 판과 비교
  python tools/core_compare.py tac <dump 폴더> [--out <폴더>]        # 새 룰(Tactical)로 내보낸 결정을 시뮬레이터 tac과 비교

설계·결과: docs/2026-11-30-core-replica-decision-compare.md
"""

from __future__ import annotations

import argparse
import gzip
import json
import random
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from sim.assets import DB_ROOT, PROJECT_ROOT, GameAssets, TerrainKind  # noqa: E402
from sim.game_ai import GameAIPolicy  # noqa: E402
from sim import planner as sim_planner  # noqa: E402
from sim.evaluate import Evaluator  # noqa: E402
from sim.planner import planner_from_name  # noqa: E402
from sim.player import deployment  # noqa: E402
from sim.policy import Policy  # noqa: E402
from sim.rules import Attack, EndTurn, Move, RuleError, apply, has_trait, start_battle  # noqa: E402
from sim.state import ActionUse, BattleState, StaticBoard, Structure, Unit, category_traits, new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402

MEASURED = [f"Combat_LD_P{n}" for n in range(20, 35)]
ENTITY_KEY_FILE = (PROJECT_ROOT / "Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator"
                   / "Contracts/Ids/EntityKey.cs")
USE = {"Deferred": ActionUse.DEFERRED, "Available": ActionUse.AVAILABLE, "Moved": ActionUse.MOVED,
       "Attacked": ActionUse.ATTACKED}
TERMS = ("attack", "hazard", "playerRisk", "progress", "followup", "nextTurn", "bind", "selfDestructPosition", "total")


def stage_keys() -> dict[str, int]:
    """전투 에셋 이름 → 스테이지 키(Stage/Root 에셋의 stageKey)."""
    guid_to_name = {}
    for meta in (DB_ROOT / "Stage" / "Combat").glob("*.asset.meta"):
        match = re.search(r"^guid: (\w+)", meta.read_text(encoding="utf-8"), re.M)
        if match:
            guid_to_name[match.group(1)] = meta.name[: -len(".asset.meta")]
    keys = {}
    for root in (DB_ROOT / "Stage" / "Root").glob("*.asset"):
        text = root.read_text(encoding="utf-8")
        key = re.search(r"^\s*stageKey: (\d+)", text, re.M)
        if not key:
            continue
        for guid in re.findall(r"guid: (\w+)", text):
            if guid in guid_to_name:
                keys[guid_to_name[guid]] = int(key.group(1))
    return keys


def entity_keys() -> dict[str, int]:
    text = ENTITY_KEY_FILE.read_text(encoding="utf-8-sig")
    return {name: int(value) for name, value in re.findall(r"^\s*(\w+)\s*=\s*(\d+)", text, re.M)}


def read_lines(folder: Path, name: str) -> list[str]:
    """내보낸 JSONL 줄. 저장소에는 .gz로 둔다(결정 파일이 12MB쯤이라)."""
    plain, packed = folder / name, folder / (name + ".gz")
    if plain.is_file():
        return plain.read_text(encoding="utf-8").splitlines()
    with gzip.open(packed, "rt", encoding="utf-8") as handle:
        return handle.read().splitlines()


# ---------------------------------------------------------------- 배치 칸
def cmd_placements(args) -> int:
    assets = GameAssets()
    loadout = assets.player_loadout()
    keys = stage_keys()
    names = {value: name for name, value in entity_keys().items()}
    roster = [loadout.main, *loadout.subs]
    lines = []
    for name in MEASURED:
        stage = assets.stage(name)
        for index, cell in sorted(deployment(stage, loadout).items()):
            lines.append(f"{keys[name]}\t{names[roster[index].key]}\t{cell[0]}\t{cell[1]}")
    Path(args.out).write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"{len(lines)}줄 → {args.out} (구성: {[u.name for u in roster]})")
    return 0


# ---------------------------------------------------------------- 판 만들기 (Core 내보내기 → 시뮬레이터 상태)
class Definitions:
    """EntityKey 이름 → 시뮬레이터 유닛 정의. 그 판(스테이지·아군 구성)에 나오는 에셋을 먼저 쓰고, 없으면 유닛 폴더에서 찾는다."""

    def __init__(self, assets: GameAssets):
        self.assets = assets
        self.keys = entity_keys()
        self.loadout = assets.player_loadout()
        self._all: dict[int, list] | None = None

    def _scan(self) -> dict[int, list]:
        if self._all is None:
            self._all = defaultdict(list)
            for path in (self.assets.db_root / "Unit" / "Item").rglob("*.asset"):
                try:
                    defn = self.assets.unit_named(path.stem)
                except Exception:      # noqa: BLE001 (유닛이 아닌 에셋·같은 이름 둘)
                    continue
                self._all[defn.key].append(defn)
        return self._all

    def for_stage(self, stage) -> dict[int, object]:
        found = {}
        pool = [p.unit for p in stage.enemies] + [self.loadout.main, *self.loadout.subs]
        if stage.reinforcement is not None:
            pool += [defn for defn, _ in stage.reinforcement.pool]
        for defn in pool:
            found.setdefault(defn.key, defn)
        return found

    def get(self, stage_defs: dict, key_name: str):
        key = self.keys[key_name]
        if key in stage_defs:
            return stage_defs[key]
        matches = self._scan().get(key, [])
        if len(matches) != 1:
            raise KeyError(f"{key_name}({key}) 정의를 하나로 찾지 못했습니다: {[m.name for m in matches]}")
        return matches[0]


def status_map(unit: dict, notes: list) -> tuple[dict, int]:
    statuses, shield = {}, 0
    for entry in unit.get("statuses") or []:
        kind = entry.get("Key")
        if kind == "Shield":
            shield += int(entry.get("RemainingBudget") or 0)
        elif kind == "Disarm":
            statuses["disarm"] = int(entry.get("RemainingAffectedSideTurnEnds") or 1)
        elif kind == "Bind":
            statuses["bind"] = int(entry.get("RemainingAffectedSideTurnEnds") or 1)
        elif kind == "WeaknessExposure":
            statuses["mark"] = int(entry.get("RemainingAffectedSideTurnEnds") or 1)
            statuses["mark_pct"] = int(entry.get("IncreasePercent") or 0)
        elif kind == "DefenseDecrease":
            statuses["armor"] = statuses.get("armor", 0) + int(entry.get("ReductionPercent") or 0)
        else:
            notes.append(f"시뮬레이터에 없는 상태 {kind}({entry.get('type')}) @ {unit['key']}#{unit['id']}")
    if unit["use"] == "Moved":
        statuses["moved"] = 1
    return statuses, shield


def build_state(stage, defs: Definitions, stage_defs: dict, line: dict) -> tuple[BattleState, list]:
    notes: list[str] = []
    board = StaticBoard(stage)
    if (line["board"]["w"], line["board"]["h"]) != (stage.width, stage.height):
        notes.append(f"판 크기 다름: Core {line['board']} / 에셋 {stage.width}x{stage.height}")
    terrain = line["terrain"]
    cliffs = frozenset(tuple(t["cell"]) for t in terrain if t["kind"] == "Cliff" and t["active"])
    weak = {tuple(t["cell"]): int(t["entries"]) for t in terrain
            if t["kind"] == "WeakGround" and t["active"] and int(t["entries"]) < int(t["threshold"])}
    core_walls = {tuple(t["cell"]) for t in terrain if t["kind"] == "Wall" and t["active"]}
    sim_walls = {p.cell for p in stage.terrain if p.terrain.kind is TerrainKind.WALL}
    if core_walls != sim_walls:
        notes.append(f"벽 다름: Core에만 {sorted(core_walls - sim_walls)}, 에셋에만 {sorted(sim_walls - core_walls)}")
    for t in terrain:
        if t["kind"] not in ("Cliff", "WeakGround", "Wall", "HighGround", "Sandstorm") and t["active"]:
            notes.append(f"시뮬레이터에 없는 환경 {t['kind']}")
    state = BattleState(board=board, units={}, structures={}, cliffs=cliffs,
                        weak_entries={c: n for c, n in weak.items() if c in board.weak_threshold},
                        turn_side=Side.ENEMY, completed_turns=int(line["turn"]["completedController"]),
                        round=int(line["round"]), rng=random.Random(0))
    objective = line.get("objective") or {}
    top = 0
    for unit in sorted(line["units"], key=lambda u: u["id"]):
        top = max(top, unit["id"])
        if unit["area"] != "Field" or unit["hp"] <= 0 or unit["cell"] is None:
            continue
        defn = defs.get(stage_defs, unit["key"])
        side = Side.PLAYER if unit["owner"] == "Player" else Side.ENEMY
        if len(unit["cells"]) != 1:
            notes.append(f"여러 칸 유닛 {unit['key']}#{unit['id']}")
        statuses, shield = status_map(unit, notes)
        if unit["effectiveAttack"] != unit["attack"]:
            notes.append(f"공격력 보정 {unit['key']}#{unit['id']}: {unit['attack']} → {unit['effectiveAttack']}")
        if unit["move"] != defn.move or unit["range"] != defn.attack_range:
            notes.append(f"이동·사거리 다름 {unit['key']}#{unit['id']}: Core {unit['move']}/{unit['range']}"
                         f" / 에셋 {defn.move}/{defn.attack_range}")
        if unit["maxHp"] != defn.max_hp or unit["attack"] != defn.attack or unit["defense"] != defn.defense:
            notes.append(f"능력치 다름 {unit['key']}#{unit['id']}: Core {unit['maxHp']}/{unit['attack']}/{unit['defense']}"
                         f" / 에셋 {defn.max_hp}/{defn.attack}/{defn.defense}")
        state.units[unit["id"]] = Unit(
            uid=unit["id"], defn=defn, side=side, cell=tuple(unit["cell"]), hp=int(unit["hp"]), max_hp=int(unit["maxHp"]),
            attack=int(unit["attack"]), defense=int(unit["defense"]), use=USE[unit["use"]],
            is_main=unit.get("role") == "Main", victory_target=objective.get("target") == unit["id"],
            statuses=statuses, shield=shield)
    for structure in sorted(line["structures"], key=lambda s: s["id"]):
        top = max(top, structure["id"])
        if structure["destroyed"]:
            continue
        name = (stage.headquarters.name if stage.headquarters is not None and structure["key"] == "Structure_Headquarters"
                else structure["key"])
        state.structures[structure["id"]] = Structure(
            sid=structure["id"], name=name, side=Side.PLAYER if structure["owner"] == "Player" else Side.ENEMY,
            cells=tuple(tuple(c) for c in structure["cells"]), hp=int(structure["hp"]), max_hp=int(structure["maxHp"]))
    state.next_id = top + 1
    return state, notes


# ---------------------------------------------------------------- 결정 비교
def core_action(decision: dict) -> tuple:
    kind = decision["kind"]
    if kind == "Attack":
        aim = (tuple(decision["aimCell"]) if decision["aimKind"] == "Cell"
               else decision["aimDirection"] if decision["aimKind"] == "Direction" else None)
        return ("attack", decision["actor"], aim)
    if kind == "Move":
        return ("move", decision["actor"], tuple(decision["path"][-1]))
    return ("end", 0, None)


def sim_action(action) -> tuple:
    if isinstance(action, Attack):
        return ("attack", action.uid, action.aim)
    if isinstance(action, Move):
        return ("move", action.uid, action.path[-1])
    if isinstance(action, EndTurn):
        return ("end", 0, None)
    raise TypeError(action)


def classify(core: tuple, sim: tuple) -> str:
    if core == sim:
        return "same"
    if core[0] == "end":
        return "core_ends"
    if sim[0] == "end":
        return "replica_ends"
    if core[1] != sim[1]:
        return "actor"
    if core[0] != sim[0]:
        return "kind"
    return "aim" if core[0] == "attack" else "endpoint"


def core_records(line: dict) -> dict[int, dict]:
    """행위자 → 마지막 평가 기록. 후보는 (종류, 조준·종점) → 항."""
    out = {}
    for record in line["records"]:
        options = {}
        for candidate in record["candidates"]:
            kind, _, target = core_action(candidate["action"])
            options[(kind, target)] = {**candidate["terms"], "lethal": candidate["lethal"], "precise": candidate["precise"],
                                       "tier": candidate["tier"]}
        out[record["actor"]] = {"hold": record["hold"], "holdLethal": record["holdLethal"],
                                "holdReason": record["holdReason"], "options": options}
    return out


def sim_records(trace: dict) -> dict[int, dict]:
    out = {}
    for uid, entry in trace.items():
        if not isinstance(uid, int):
            continue
        options = {}
        for (kind, target, total, precise, lethal), detail in zip(entry["options"], entry["details"]):
            options[(kind, target)] = {**{k: detail.get(k, 0) for k in TERMS}, "total": total, "lethal": lethal,
                                       "precise": precise}
        hold = {k: entry["holdDetail"].get(k, 0) for k in TERMS}
        hold["total"] = entry["hold"]
        out[uid] = {"hold": hold, "holdLethal": entry["holdLethal"], "options": options}
    return out


def term_diffs(core: dict, sim: dict) -> list[str]:
    return [k for k in TERMS if int(core.get(k, 0)) != int(sim.get(k, 0))]


def cmd_compare(args) -> int:
    folder = Path(args.dump)
    out = Path(args.out) if args.out else folder / "compare"
    out.mkdir(parents=True, exist_ok=True)
    assets = GameAssets()
    defs = Definitions(assets)
    key_to_stage = {key: name for name, key in stage_keys().items()}
    policy = GameAIPolicy()
    counts = Counter()
    by_stage = defaultdict(Counter)
    by_script = defaultdict(Counter)
    by_kind = defaultdict(Counter)
    note_counts = Counter()
    term_stats = Counter()
    set_stats = Counter()
    mismatches = []
    errors = []
    for number, text in enumerate(read_lines(folder, "decisions.jsonl"), 1):
        if True:
            line = json.loads(text)
            stage_name = key_to_stage[line["stage"]]
            if args.stages and stage_name.replace("Combat_LD_", "") not in args.stages.split(","):
                continue
            stage = assets.stage(stage_name)
            stage_defs = defs.for_stage(stage)
            tag = f"{stage_name}/{line['script']}/r{line['round']}#{line['ordinal']}"
            try:
                state, notes = build_state(stage, defs, stage_defs, line)
                action = policy.act(state)
            except Exception as error:      # noqa: BLE001
                errors.append(f"{tag}: {type(error).__name__}: {error}")
                counts["error"] += 1
                continue
            for note in set(re.sub(r"#\d+", "", n) for n in notes):
                note_counts[note] += 1
            core, sim = core_action(line["decision"]), sim_action(action)
            result = classify(core, sim)
            counts[result] += 1
            by_stage[stage_name][result] += 1
            by_script[line["script"]][result] += 1
            by_kind[core[0]][result] += 1
            if line["rejects"]:
                counts["core_rejects"] += 1
            # 후보·항 맞대기: 두 쪽이 모두 평가한 행위자만
            core_rec, sim_rec = core_records(line), sim_records(policy.last_decision)
            detail = []
            for actor in sorted(set(core_rec) & set(sim_rec)):
                c, s = core_rec[actor], sim_rec[actor]
                hold = term_diffs(c["hold"], s["hold"])
                term_stats["hold"] += 1
                if hold or c["holdLethal"] != s["holdLethal"]:
                    term_stats["hold_diff"] += 1
                    for k in hold:
                        term_stats[f"hold:{k}"] += 1
                    if c["holdLethal"] != s["holdLethal"]:
                        term_stats["hold:lethal"] += 1
                    detail.append({"actor": actor, "what": "hold", "core": c["hold"], "sim": s["hold"],
                                   "coreLethal": c["holdLethal"], "simLethal": s["holdLethal"]})
                shared = set(c["options"]) & set(s["options"])
                set_stats["core_only"] += len(set(c["options"]) - shared)
                set_stats["sim_only"] += len(set(s["options"]) - shared)
                set_stats["shared"] += len(shared)
                for key in sorted(shared, key=str):
                    co, so = c["options"][key], s["options"][key]
                    diff = term_diffs(co, so)
                    term_stats[f"option:{key[0]}"] += 1
                    if diff or co["lethal"] != so["lethal"]:
                        term_stats[f"option_diff:{key[0]}"] += 1
                        for k in diff:
                            term_stats[f"{key[0]}:{k}"] += 1
                        if co["lethal"] != so["lethal"]:
                            term_stats[f"{key[0]}:lethal"] += 1
                        detail.append({"actor": actor, "what": f"{key[0]} {key[1]}", "core": co, "sim": so})
                only_core = sorted(str(k) for k in set(c["options"]) - shared)
                only_sim = sorted(str(k) for k in set(s["options"]) - shared)
                if only_core or only_sim:
                    detail.append({"actor": actor, "what": "candidates", "coreOnly": only_core, "simOnly": only_sim})
            set_stats["actors_core_only"] += len(set(core_rec) - set(sim_rec))
            set_stats["actors_sim_only"] += len(set(sim_rec) - set(core_rec))
            if result != "same" or (args.all_details and detail):
                names = {u["id"]: u["key"] for u in line["units"]}
                mismatches.append({"line": number, "tag": tag, "result": result,
                                   "core": [core[0], names.get(core[1]), core[1], core[2]],
                                   "sim": [sim[0], names.get(sim[1]), sim[1], sim[2]],
                                   "previewCalls": line["previewCalls"], "notes": notes, "detail": detail})
    order = ["same", "endpoint", "aim", "kind", "actor", "core_ends", "replica_ends", "error"]
    total = sum(counts[k] for k in order)
    lines = [f"# Core 결정 대 복제 결정 ({folder.name})", "",
             f"결정 {total}개: 같음 {counts['same']} ({counts['same'] / max(1, total):.1%}), Core 거절 뒤 재결정 {counts['core_rejects']}", "",
             "| 묶음 | " + " | ".join(order) + " | 같음 비율 |", "|---|" + "---:|" * (len(order) + 1)]

    def row(name, counter):
        n = sum(counter[k] for k in order)
        return f"| {name} | " + " | ".join(str(counter[k]) for k in order) + f" | {counter['same'] / max(1, n):.1%} |"

    lines.append(row("전체", counts))
    for name in sorted(by_script):
        lines.append(row(f"각본 {name}", by_script[name]))
    for name in sorted(by_kind):
        lines.append(row(f"Core 행동 {name}", by_kind[name]))
    for name in sorted(by_stage):
        lines.append(row(name.replace("Combat_LD_", ""), by_stage[name]))
    lines += ["", "## 후보·항 맞대기 (두 쪽이 모두 평가한 행위자)", "",
              f"- 후보: 같이 있는 것 {set_stats['shared']}, Core에만 {set_stats['core_only']}, 복제에만 {set_stats['sim_only']}",
              f"- 행위자: Core만 평가 {set_stats['actors_core_only']}, 복제만 평가 {set_stats['actors_sim_only']}",
              f"- 제자리(hold): {term_stats['hold']}개 중 다름 {term_stats['hold_diff']}",
              f"- 공격 후보: {term_stats['option:attack']}개 중 다름 {term_stats['option_diff:attack']}",
              f"- 이동 후보: {term_stats['option:move']}개 중 다름 {term_stats['option_diff:move']}", "",
              "| 항 | 제자리 | 공격 | 이동 |", "|---|---:|---:|---:|"]
    for k in (*TERMS, "lethal"):
        lines.append(f"| {k} | {term_stats[f'hold:{k}']} | {term_stats[f'attack:{k}']} | {term_stats[f'move:{k}']} |")
    lines += ["", "## 판을 옮기며 남긴 메모(결정 수)", ""]
    lines += [f"- {note}: {n}" for note, n in note_counts.most_common(30)] or ["- 없음"]
    if errors:
        lines += ["", "## 오류", ""] + [f"- {e}" for e in errors[:30]]
    (out / "summary.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    with (out / "mismatches.jsonl").open("w", encoding="utf-8") as sink:
        for item in mismatches:
            sink.write(json.dumps(item, ensure_ascii=False, default=str) + "\n")
    print("\n".join(lines))
    return 0


# ---------------------------------------------------------------- 엔진 견주기 (행동 하나의 결과)
def snapshot(state: BattleState) -> dict:
    watched = ("disarm", "bind", "mark", "mark_pct", "armor")
    units = {u.uid: {"cell": u.cell, "hp": u.hp, "shield": u.shield, "use": u.use.value,
                     **{k: u.statuses[k] for k in watched if k in u.statuses}}
             for u in state.units.values() if u.alive}
    return {"units": units, "structures": {s.sid: s.hp for s in state.structures.values() if s.alive},
            "cliffs": sorted(state.cliffs), "weak": dict(sorted(state.weak_entries.items()))}


def cmd_transitions(args) -> int:
    """같은 적 턴 안의 이어진 두 결정에서: 앞 판에 Core가 고른 행동을 시뮬레이터 엔진으로 적용한 판 = 뒤 판인가."""
    folder = Path(args.dump)
    assets = GameAssets()
    defs = Definitions(assets)
    key_to_stage = {key: name for name, key in stage_keys().items()}
    lines = [json.loads(text) for text in read_lines(folder, "decisions.jsonl")]
    counts, fields, by_actor, examples = Counter(), Counter(), Counter(), []
    for current, following in zip(lines, lines[1:]):
        same_turn = all(current[k] == following[k] for k in ("stage", "script", "round")) and following["ordinal"] == current["ordinal"] + 1
        if not same_turn or current["decision"]["kind"] == "EndEnemyPhase":
            continue
        stage = assets.stage(key_to_stage[current["stage"]])
        stage_defs = defs.for_stage(stage)
        tag = f"{stage.name}/{current['script']}/r{current['round']}#{current['ordinal']}"
        before, _ = build_state(stage, defs, stage_defs, current)
        expected, _ = build_state(stage, defs, stage_defs, following)
        decision = current["decision"]
        actor = before.units[decision["actor"]]
        kind, _, target = core_action(decision)
        action = Attack(actor.uid, target) if kind == "attack" else Move(actor.uid, tuple(tuple(c) for c in decision["path"]))
        counts["all"] += 1
        counts[kind] += 1
        try:
            after = apply(before, action)
        except RuleError as error:
            counts["rejected"] += 1
            by_actor[(actor.name, kind, "거절")] += 1
            if len(examples) < 40:
                examples.append(f"{tag} {actor.name} {kind} {target}: 시뮬레이터가 거절 — {error}")
            continue
        got, want = snapshot(after), snapshot(expected)
        if got == want:
            counts["same"] += 1
            continue
        diffs = []
        for uid in sorted(set(got["units"]) | set(want["units"])):
            g, w = got["units"].get(uid), want["units"].get(uid)
            name = (after.units.get(uid) or expected.units.get(uid)).name
            if g is None or w is None:
                diffs.append((name, "alive", "죽음" if g is None else g["hp"], "죽음" if w is None else w["hp"]))
                continue
            for key in sorted(set(g) | set(w)):
                if g.get(key) != w.get(key):
                    diffs.append((name, key, g.get(key), w.get(key)))
        for key in ("structures", "cliffs", "weak"):
            if got[key] != want[key]:
                diffs.append((key, key, got[key], want[key]))
        for name, key, _, _ in diffs:
            fields[key] += 1
        by_actor[(actor.name, kind, ",".join(sorted({d[1] for d in diffs})))] += 1
        if len(examples) < 40:
            examples.append(f"{tag} {actor.name}#{actor.uid} {kind} {target}: " +
                            "; ".join(f"{n}.{k} 시뮬레이터 {g} / Core {w}" for n, k, g, w in diffs[:6]))
    print(f"행동 {counts['all']}개(공격 {counts['attack']}, 이동 {counts['move']}): 결과 같음 {counts['same']}"
          f" ({counts['same'] / max(1, counts['all']):.1%}), 시뮬레이터 거절 {counts['rejected']}")
    print("다른 칸:", dict(fields.most_common()))
    for key, count in by_actor.most_common(20):
        print(f"  {count:4d} {key}")
    for text in examples[: args.examples]:
        print("  -", text)
    boundaries(lines, assets, defs, key_to_stage, args.examples)
    player_actions(folder, assets, defs, key_to_stage, args.examples)
    return 0


def player_actions(folder: Path, assets, defs, key_to_stage, limit: int) -> None:
    """플레이어 행동 하나의 결과: 내보내기가 적은 앞 판에 그 행동을 시뮬레이터 엔진으로 적용한 판 = 뒤 판인가.
    처치 연쇄·끌어오기·부채꼴·충격 볼트·표식처럼 적 행동에는 없는 규칙을 본다."""
    try:
        lines = [json.loads(text) for text in read_lines(folder, "player_actions.jsonl")]
    except FileNotFoundError:
        return
    counts, fields, by_actor, examples = Counter(), Counter(), Counter(), []
    for line in lines:
        stage = assets.stage(key_to_stage[line["stage"]])
        stage_defs = defs.for_stage(stage)
        tag = f"{stage.name}/{line['script']}/r{line['round']}"
        before, _ = build_state(stage, defs, stage_defs, {**line["before"], "round": line["round"]})
        expected, _ = build_state(stage, defs, stage_defs, {**line["after"], "round": line["round"]})
        before.turn_side = expected.turn_side = Side.PLAYER
        actor = before.units[line["actor"]]
        detail = line["action"]
        if line["kind"] == "move":
            action, target = Move(actor.uid, tuple(tuple(c) for c in detail["path"])), tuple(detail["path"][-1])
        else:
            target = (tuple(detail["aimCell"]) if detail["aimKind"] == "Cell"
                      else detail["aimDirection"] if detail["aimKind"] == "Direction" else None)
            action = Attack(actor.uid, target)
        counts["all"] += 1
        counts[line["kind"]] += 1
        try:
            after = apply(before, action)
        except RuleError as error:
            counts["rejected"] += 1
            by_actor[(actor.name, line["kind"], "거절")] += 1
            if len(examples) < 60:
                examples.append(f"{tag} {actor.name} {line['kind']} {target}: 시뮬레이터가 거절 — {error}")
            continue
        got, want = snapshot(after), snapshot(expected)
        if got == want:
            counts["same"] += 1
            by_actor[(actor.name, line["kind"], "같음")] += 1
            continue
        if line["kind"] == "attack" and has_trait(actor, "KillChainAttack") and chain_seed(before, action, want) is not None:
            counts["chain"] += 1
            by_actor[(actor.name, line["kind"], "연쇄 대상만 다름")] += 1
            continue
        diffs = []
        for uid in sorted(set(got["units"]) | set(want["units"])):
            g, w = got["units"].get(uid), want["units"].get(uid)
            name = (after.units.get(uid) or expected.units.get(uid)).name
            if g is None or w is None:
                diffs.append((name, "alive", "죽음" if g is None else g["hp"], "죽음" if w is None else w["hp"]))
                continue
            for key in sorted(set(g) | set(w)):
                if g.get(key) != w.get(key):
                    diffs.append((name, key, g.get(key), w.get(key)))
        for key in ("structures", "cliffs", "weak"):
            if got[key] != want[key]:
                diffs.append((key, key, got[key], want[key]))
        for _, key, _, _ in diffs:
            fields[key] += 1
        by_actor[(actor.name, line["kind"], ",".join(sorted({d[1] for d in diffs})))] += 1
        if len(examples) < 60:
            examples.append(f"{tag} {actor.name}#{actor.uid} {line['kind']} {target}: " +
                            "; ".join(f"{n}.{k} 시뮬레이터 {g} / Core {w}" for n, k, g, w in diffs[:6]))
    explained = counts["same"] + counts["chain"]
    print(f"플레이어 행동 {counts['all']}개(공격 {counts['attack']}, 이동 {counts['move']}): 결과 같음 {counts['same']}"
          f" ({counts['same'] / max(1, counts['all']):.1%}), 처치 연쇄가 고른 대상만 다름 {counts['chain']}"
          f"(시뮬레이터 난수 씨앗을 바꾸면 Core와 같은 결과가 나옴), 규칙이 다름 {counts['all'] - explained - counts['rejected']},"
          f" 시뮬레이터 거절 {counts['rejected']}")
    print("다른 칸:", dict(fields.most_common()))
    for key, count in sorted(by_actor.items(), key=lambda item: (item[0][0], item[0][1], -item[1])):
        print(f"  {count:4d} {key}")
    for text in examples[:limit]:
        print("  -", text)


def chain_seed(before: BattleState, action, want: dict, tries: int = 4000):
    """처치 연쇄는 살아 있는 적 하나를 무작위로 고른다(Core `KillChainAttackCalculator`, 시뮬레이터 `_kill_chain`).
    Core의 난수 순서는 따라 할 수 없으므로, 시뮬레이터의 씨앗을 바꿔 가며 Core와 같은 결과가 나오는 씨앗을 찾는다.
    찾으면 규칙(후보·피해·이어짐)은 같고 고른 대상만 다른 것이다. 못 찾으면 None."""
    kept = before.rng
    try:
        for seed in range(1, tries + 1):
            before.rng = random.Random(seed)
            if snapshot(apply(before, action)) == want:
                return seed
        return None
    finally:
        before.rng = kept


def boundaries(lines, assets, defs, key_to_stage, limit: int) -> None:
    """턴 경계: Hold 각본(아군이 아무것도 안 함)에서 적 턴 끝 → 플레이어 턴 끝 → 다음 적 턴 첫 결정의 판.
    경계 전부터 있던 유닛만 견준다(증원은 난수라 빼고 본다). 재생·보호막 채우기·상태 지속·행동 사용 단계를 본다."""
    counts, fields, examples = Counter(), Counter(), []
    for current, following in zip(lines, lines[1:]):
        if (current["script"] != "Hold" or following["script"] != "Hold" or current["stage"] != following["stage"]
                or following["round"] != current["round"] + 1 or following["ordinal"] != 1
                or current["decision"]["kind"] != "EndEnemyPhase"):
            continue
        stage = assets.stage(key_to_stage[current["stage"]])
        stage_defs = defs.for_stage(stage)
        before, _ = build_state(stage, defs, stage_defs, current)
        expected, _ = build_state(stage, defs, stage_defs, following)
        counts["all"] += 1
        try:
            after = apply(apply(before, EndTurn()), EndTurn())
        except RuleError as error:
            counts["rejected"] += 1
            examples.append(f"{stage.name}/r{current['round']}: {error}")
            continue
        got, want = snapshot(after)["units"], snapshot(expected)["units"]
        diffs = []
        for uid in sorted(before.units):
            g, w = got.get(uid), want.get(uid)
            name = before.units[uid].name
            if g is None or w is None:
                if (g is None) != (w is None):
                    diffs.append((name, "alive", g, w))
                continue
            for key in sorted(set(g) | set(w)):
                if g.get(key) != w.get(key):
                    diffs.append((name, key, g.get(key), w.get(key)))
        if not diffs:
            counts["same"] += 1
            continue
        for name, key, _, _ in diffs:
            fields[(name, key)] += 1
        if len(examples) < 40:
            examples.append(f"{stage.name}/r{current['round']}→r{following['round']}: " +
                            "; ".join(f"{n}.{k} 시뮬레이터 {g} / Core {w}" for n, k, g, w in diffs[:5]))
    print(f"턴 경계 {counts['all']}개(Hold 각본): 같음 {counts['same']}, 거절 {counts['rejected']}")
    for key, count in fields.most_common(15):
        print(f"  {count:4d} {key}")
    for text in examples[:limit]:
        print("  -", text)


# ---------------------------------------------------------------- 정의 견주기
# ---------------------------------------------------------------- 계획 AI 비교
ROOT_TERMS = (("assets", "assets"), ("opponentAssets", "opponentAssets"), ("risk", "risk"), ("opportunity", "opportunity"),
              ("stepPenalty", "stepPenalty"), ("goal", "goalStep"), ("total", "total"))


def planner_name(style: dict) -> str:
    """Core 성향 값(meta.json의 style) → 시뮬레이터 계획 AI 이름. 옮길 수 없는 값이면 멈춘다."""
    fixed = {"fear": 0.5, "opportunity": 0.5, "mainWeight": 3, "stepPenalty": 10, "reinforcementDiscount": 0.5,
             "perUnit": 6, "moveOnly": 3}
    for key, value in fixed.items():
        if abs(float(style[key]) - value) > 1e-9:
            raise SystemExit(f"시뮬레이터 이름으로 옮기지 않은 성향 값: {key}={style[key]}")
    name = f"plan{int(style['beam'])}"
    if int(style["rerank"]) != int(style["beam"]):
        name += f":r{int(style['rerank'])}"
    if float(style["goalStepPercent"]) > 0:
        name += f":g{float(style['goalStepPercent']):g}"
    if style["lookahead"]:
        name += ":l1"
    if float(style["mustAct"]) > 0:
        name += f":i{float(style['mustAct']):g}"
    if style["stepAnchor"]:
        name += ":v1"
    if style["pooledChance"]:
        name += ":b1"
    return name


def set_reinforcement(state: BattleState, stage, defs: Definitions, stage_defs: dict, line: dict, notes: list) -> None:
    """남은 증원 수: 스테이지의 처음 수에서 지금까지 나온 증원(개체 번호가 가장 큰 적 유닛 records개)을 뺀다.
    내보내기에는 남은 수가 없고 나온 횟수만 있다. 증원이 꺼졌으면 비운다."""
    block = line.get("reinforcement") or {}
    if stage.reinforcement is None or not block.get("enabled"):
        state.reinforcement_pool = {}
        return
    pool = Counter()
    for defn, count in stage.reinforcement.pool:
        pool[defn.name] += count
    enemies = sorted((u for u in line["units"] if u["owner"] == "Enemy"), key=lambda u: -u["id"])
    for unit in enemies[:int(block.get("records", 0))]:
        name = defs.get(stage_defs, unit["key"]).name
        if pool.get(name, 0) <= 0:
            notes.append(f"증원 후보에 없는 유닛을 증원으로 셈: {name}#{unit['id']}")
            continue
        pool[name] -= 1
    state.reinforcement_pool = {name: count for name, count in pool.items()}


class CoreHqEvaluator(Evaluator):
    """본부 가치를 Core 판 계획 AI의 정의로 바꾼 평가기(견줄 때만 쓴다).
    Core 판은 "입력의 모든 적 캐릭터(죽은 유닛·이미 나온 증원 포함)의 공격력 × 최대 HP 합"이고(Core 이식 설계 TP-1),
    시뮬레이터는 스테이지에 처음 배치된 적만 센다. 증원이 나올수록 Core 쪽 본부 가치가 커진다."""
    core_hq: float | None = None

    def __init__(self, base, config=None, side=None):
        super().__init__(base, *(() if config is None else (config,)), side=side)
        if CoreHqEvaluator.core_hq is not None:
            self.hq_value = CoreHqEvaluator.core_hq


def plan_values(policy, state: BattleState, actions: list):
    """그 판에서 행동 순서를 시뮬레이터 엔진으로 돌린 끝 판을 시뮬레이터 계획 AI의 식으로 값 매긴다.
    (빠른 값 − 행동 규칙 벌점, 깊은 값 − 벌점, 끝 판 서명). 계획 AI가 계획을 고를 때 쓰는 값과 같은 식·같은 예측 씨앗이다.
    엔진이 행동을 거절하면 (None, None, 거절 문구)."""
    seed = sim_planner.prediction_seed(state, Side.ENEMY)
    root = state.clone()
    root.rng = random.Random(seed)
    evaluator = sim_planner.Evaluator(root, policy.config, Side.ENEMY)
    movable = frozenset(u.uid for u in root.living(Side.ENEMY) if u.use in (ActionUse.AVAILABLE, ActionUse.MOVED))
    board, acted = root, set()
    for action in actions:
        if board.outcome is not None:
            break
        try:
            board = apply(board, action)
        except RuleError as error:
            return None, None, str(error)
        acted.add(action.uid)
    node = sim_planner._Node(board, movable - acted, [], evaluator.value(board, Side.ENEMY))
    idle = policy.idle_cost(node)
    deep = evaluator.deep_breakdown(board, Side.ENEMY, seed)["total"] - idle
    return node.value - idle, deep, sim_planner.signature(board)


def core_actions(steps: list) -> list:
    """내보낸 계획의 행동(Core의 경로 그대로) → 시뮬레이터 행동."""
    actions = []
    for decision in steps:
        kind, uid, target = core_action(decision)
        if kind == "attack":
            actions.append(Attack(uid, target))
        elif kind == "move":
            actions.append(Move(uid, tuple(tuple(c) for c in decision["path"])))
    return actions


def cross_class(core_values, sim_values) -> str:
    """교차 평가 분류. 값은 시뮬레이터 계획 AI의 식으로 매긴 것이다."""
    if core_values[0] is None:
        return "rejected"
    if core_values[2] == sim_values[2]:
        return "same_end"
    delta = core_values[1] - sim_values[1]
    if abs(delta) <= 1e-6:
        return "tie"
    if delta > 0:
        return "core_better"
    return "core_worse_small" if delta > -35 else "core_worse"


CROSS_LABELS = (("same_end", "끝 판이 같음(행동 순서나 경로만 다름)"),
                ("tie", "깊은 값이 같음(값이 같은 다른 자리)"),
                ("core_better", "시뮬레이터 식으로도 Core 계획이 더 좋음(시뮬레이터 탐색이 못 찾은 계획)"),
                ("core_worse_small", "시뮬레이터 식으로 Core 계획이 조금 낮음(35점 미만 = 공격력 7 유닛의 체력 5 미만)"),
                ("core_worse", "시뮬레이터 식으로 Core 계획이 뚜렷이 낮음(35점 이상)"),
                ("rejected", "시뮬레이터 엔진이 Core 계획의 행동을 거절"))


def strike_diffs(evaluator, root: BattleState, made: dict, side: Side) -> list:
    """위험·기회 항의 재료를 한 건씩: Core 평가기가 낸 (공격자, 대상, 닿는 비율, 예상 피해)와 시뮬레이터 평가기의 값.
    다른 건만 [(공격자 이름, 대상 이름, 무엇이, Core 값, 시뮬레이터 값, 대상 상태)]로 돌려준다."""
    block = made.get("playerStrikes" if side is Side.PLAYER else "enemyStrikes")
    if block is None:
        return []
    own = side is Side.ENEMY
    targets = evaluator._targets(root, side)
    names = {}
    for target in targets:
        names[target.uid if isinstance(target, Unit) else -target.sid] = target
    diffs = []
    for row in block:
        attacker = root.units.get(row["attacker"])
        if attacker is None:
            diffs.append(("?", "?", "attacker", row["attacker"], None, ""))
            continue
        can = attacker.defn.can_attack and attacker.statuses.get("disarm", 0) <= (1 if own else 0)
        if can != bool(row["canStrike"]):
            diffs.append((attacker.name, "", "canStrike", row["canStrike"], can, dict(attacker.statuses)))
            continue
        core = {strike["target"]: strike for strike in row["strikes"]}
        mine = {}
        if can:
            reach = evaluator.reach(attacker, attacker.cell)
            for key, target in names.items():
                cells = (target.cell,) if isinstance(target, Unit) else target.cells
                percent = max((reach.get(c, 0) for c in cells), default=0)
                if percent > 0:
                    mine[key] = (percent, evaluator.estimate(root, attacker, target, percent))
        for key in sorted(set(core) | set(mine)):
            target = names.get(key)
            label = target.name if target is not None else str(key)
            state = (dict(target.statuses), target.shield) if isinstance(target, Unit) else ""
            c, m = core.get(key), mine.get(key)
            if c is None or m is None:
                diffs.append((attacker.name, label, "reach", None if c is None else c["percent"], None if m is None else m[0], state))
            elif c["percent"] != m[0]:
                diffs.append((attacker.name, label, "percent", c["percent"], m[0], state))
            elif c["damage"] != m[1]:
                diffs.append((attacker.name, label, "damage", c["damage"], m[1], state))
    return diffs


def unit_plan(steps: list) -> dict:
    """행동 순서 → 유닛마다 (이동 종점, 공격 조준). 순서를 빼고 견줄 때 쓴다."""
    result: dict = {}
    for kind, uid, target in steps:
        move, attack = result.get(uid, (None, None))
        if kind == "move":
            move = target
        elif kind == "attack":
            attack = ("aim", target)
        result[uid] = (move, attack)
    return result


def cmd_plans(args) -> int:
    """Core 판 계획 AI가 턴마다 세운 계획과, 같은 판에서 시뮬레이터 계획 AI가 세운 계획을 견준다.
    시작 판의 빠른 V와 그 항(자산·위험·기회·걸음 벌점·승리 대상 걸음)도 맞대 본다."""
    folder = Path(args.dump)
    meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
    if meta.get("decisionModel") != "TurnPlanner":
        raise SystemExit("계획 AI로 내보낸 폴더가 아닙니다(meta.json decisionModel).")
    name = planner_name(meta["style"])
    assets = GameAssets()
    defs = Definitions(assets)
    key_to_stage = {key: stage_name for stage_name, key in stage_keys().items()}
    lines = [json.loads(text) for text in read_lines(folder, "decisions.jsonl")]
    wanted = set(args.stages.split(",")) if args.stages else None
    if args.core_hq:
        sim_planner.Evaluator = CoreHqEvaluator      # 계획 AI가 만드는 평가기를 바꿔 끼운다(이 실행 동안만)
        name_note = " · 본부 가치를 Core 정의로 맞춤"
    else:
        name_note = ""
    counts, by_stage, term_counts, examples = Counter(), defaultdict(Counter), Counter(), []
    term_worst: dict = {}
    deltas: list = []
    strike_counts, strike_examples = Counter(), {}
    kind_counts = Counter()
    seconds_core, rows = 0.0, []
    for line in lines:
        made = (line.get("plan") or {}).get("made")
        if not made:
            continue
        stage = assets.stage(key_to_stage[line["stage"]])
        short = stage.name.replace("Combat_LD_", "")
        if wanted and short not in wanted:
            continue
        stage_defs = defs.for_stage(stage)
        tag = f"{short}/{line['script']}/r{line['round']}#{line['ordinal']}"
        state, notes = build_state(stage, defs, stage_defs, line)
        set_reinforcement(state, stage, defs, stage_defs, line, notes)
        if args.core_hq:
            CoreHqEvaluator.core_hq = float(sum(u["attack"] * u["maxHp"] for u in line["units"] if u["owner"] == "Enemy"))
        policy = planner_from_name(Side.ENEMY, name)
        sim_actions = [a for a, _, _ in policy._make_plan(state)]
        sim_steps = [sim_action(a) for a in sim_actions]
        core_steps = [core_action(d) for d in made["steps"]]
        counts["plans"] += 1
        by_stage[short]["plans"] += 1
        seconds_core += float(made["stats"]["ms"]) / 1000
        same_plan = core_steps == sim_steps
        same_first = core_steps[:1] == sim_steps[:1]
        same_units = unit_plan(core_steps) == unit_plan(sim_steps)
        same_actors = [a for _, a, _ in core_steps] == [a for _, a, _ in sim_steps]
        for key, flag in (("same_plan", same_plan), ("same_first", same_first), ("same_units", same_units)):
            counts[key] += flag
            by_stage[short][key] += flag
        counts["same_attacks"] += ({(u, t) for k, u, t in core_steps if k == "attack"} ==
                                   {(u, t) for k, u, t in sim_steps if k == "attack"})
        counts["same_actor_order"] += same_actors
        counts["core_flipped"] += bool(made["stats"]["flipped"])
        counts["sim_flipped"] += bool(policy.last_plan.get("flipped"))
        # 시작 판의 빠른 V와 항
        root = state.clone()
        root.rng = random.Random(sim_planner.prediction_seed(state, Side.ENEMY))
        breakdown = sim_planner.Evaluator(root, policy.config, Side.ENEMY).breakdown(root, Side.ENEMY)
        root_same = True
        for core_key, sim_key in ROOT_TERMS:
            c, v = float(made["root"][core_key]), float(breakdown.get(sim_key, 0.0))
            if abs(c - v) > 1e-6:
                term_counts[core_key] += 1
                root_same = False
                if core_key not in term_worst or abs(c - v) > abs(term_worst[core_key][1] - term_worst[core_key][2]):
                    term_worst[core_key] = (tag, c, v)
        counts["root_same"] += root_same
        by_stage[short]["root_same"] += root_same
        strike_kind = None
        if "playerStrikes" in made:
            counts["strike_plans"] += 1
            checker = sim_planner.Evaluator(root, policy.config, Side.ENEMY)
            found = strike_diffs(checker, root, made, Side.PLAYER) + strike_diffs(checker, root, made, Side.ENEMY)
            counts["strike_plans_diff"] += bool(found)
            whats = {what for _, _, what, _, _, _ in found}
            strike_kind = ("same" if not whats else "damage" if whats == {"damage"} else
                           "reach" if whats <= {"reach", "percent"} else "both" if whats <= {"reach", "percent", "damage"} else "other")
            kind_counts[(strike_kind, root_same, same_plan)] += 1
            for attacker, target, what, core_value, sim_value, status in found:
                strike_counts[(attacker, target, what)] += 1
                strike_examples.setdefault((attacker, target, what), (tag, core_value, sim_value, status))
        if args.noise:
            # 난수만 달라도 계획이 갈리는 정도: 시뮬레이터 계획을 예측 씨앗 하나만 바꿔 다시 세워 견준다.
            original = sim_planner.prediction_seed
            sim_planner.prediction_seed = lambda st, side: (original(st, side) + 7919) & 0xFFFFFFFF
            try:
                other = [sim_action(a) for a, _, _ in planner_from_name(Side.ENEMY, name)._make_plan(state)]
            finally:
                sim_planner.prediction_seed = original
            counts["noise_same_plan"] += other == sim_steps
            counts["noise_same_units"] += unit_plan(other) == unit_plan(sim_steps)
            counts["noise_same_first"] += other[:1] == sim_steps[:1]
        cross, core_values, sim_values = None, None, None
        if not same_plan:
            core_values = plan_values(policy, state, core_actions(made["steps"]))
            sim_values = plan_values(policy, state, sim_actions)
            cross = cross_class(core_values, sim_values)
            counts["cross_" + cross] += 1
            by_stage[short]["cross_" + cross] += 1
            if core_values[0] is not None:
                deltas.append((core_values[1] - sim_values[1], tag))
        rows.append({"tag": tag, "samePlan": same_plan, "sameFirst": same_first, "sameUnits": same_units, "rootSame": root_same,
                     "core": core_steps, "sim": sim_steps, "coreRoot": made["root"],
                     "simRoot": {k: breakdown.get(v) for k, v in ROOT_TERMS}, "cross": cross, "strikeKind": strike_kind,
                     "coreValues": core_values, "simValues": sim_values, "notes": notes})
        if not same_plan and len(examples) < args.examples and cross in ("core_better", "core_worse", "rejected"):
            examples.append(f"{tag} [{cross}] 시작 V Core {made['root']['total']:.1f} / 시뮬 {breakdown['total']:.1f}, "
                            f"시뮬레이터 식의 값(빠른·깊은) Core 계획 {core_values[:2]} / 시뮬 계획 {sim_values[:2]}\n"
                            f"      Core {core_steps}\n      시뮬 {sim_steps}")
    total = max(1, counts["plans"])
    out = folder / ("plans_corehq" if args.core_hq else "plans")
    out.mkdir(exist_ok=True)
    with (out / "plans.jsonl").open("w", encoding="utf-8", newline="\n") as f:
        for row in rows:
            f.write(json.dumps(row, ensure_ascii=False, default=str) + "\n")
    text = [f"# Core 판 계획 AI 대 시뮬레이터 계획 AI ({name}{name_note})", "",
            f"- 턴 계획 {counts['plans']}개(Core 계획 시간 합 {seconds_core:.0f}초, 평균 {seconds_core / total:.1f}초)",
            f"- 계획 전체가 같음(행동·순서까지): {counts['same_plan']} ({counts['same_plan'] / total:.1%})",
            f"- 유닛마다 한 일이 같음(순서 무시): {counts['same_units']} ({counts['same_units'] / total:.1%})",
            f"- 첫 행동이 같음: {counts['same_first']} ({counts['same_first'] / total:.1%})",
            f"- 공격(누가 어디를)이 같음: {counts['same_attacks']} ({counts['same_attacks'] / total:.1%})",
            f"- 행동한 유닛 순서가 같음: {counts['same_actor_order']} ({counts['same_actor_order'] / total:.1%})",
            f"- 시작 판의 빠른 V와 항이 모두 같음: {counts['root_same']} ({counts['root_same'] / total:.1%})",
            f"- 다시 매김이 빠른 V 1등을 뒤집은 계획: Core {counts['core_flipped']}, 시뮬레이터 {counts['sim_flipped']}"]
    if args.noise:
        text.append(f"- (참고) 시뮬레이터 계획을 예측 씨앗만 바꿔 다시 세웠을 때: 전체 같음 {counts['noise_same_plan'] / total:.1%}, "
                    f"유닛마다 같음 {counts['noise_same_units'] / total:.1%}, 첫 행동 같음 {counts['noise_same_first'] / total:.1%}")
    different = counts["plans"] - counts["same_plan"]
    text += ["", f"## 계획이 다른 {different}개를 시뮬레이터 식으로 값 매기면", "",
             "Core의 계획을 (Core의 경로 그대로) 시뮬레이터 엔진으로 돌린 끝 판을, 시뮬레이터 계획 AI가 계획을 고를 때 쓰는 값"
             "(한 턴 더 본 깊은 값 − 행동 규칙 벌점)으로 매겨 시뮬레이터가 고른 계획의 값과 견준다.", "",
             "| 분류 | 수 | 다른 계획 중 |", "|---|---:|---:|"]
    for key, label in CROSS_LABELS:
        text.append(f"| {label} | {counts['cross_' + key]} | {counts['cross_' + key] / max(1, different):.1%} |")
    if deltas:
        ordered = sorted(d for d, _ in deltas)
        text += ["", f"값 차이(Core 계획 − 시뮬레이터 계획, 시뮬레이터 식): 가운데 값 {ordered[len(ordered) // 2]:.1f}, "
                 f"가장 낮음 {ordered[0]:.1f}({min(deltas)[1]}), 가장 높음 {ordered[-1]:.1f}({max(deltas)[1]})"]
    text += ["", "## 시작 판 값에서 다른 항", "", "| 항 | 다른 계획 수 | 가장 큰 차이(자리, Core, 시뮬레이터) |", "|---|---:|---|"]
    for core_key, _ in ROOT_TERMS:
        worst = term_worst.get(core_key)
        text.append(f"| {core_key} | {term_counts[core_key]} | {f'{worst[0]}: {worst[1]:.2f} / {worst[2]:.2f}' if worst else ''} |")
    if counts["strike_plans"]:
        text += ["", "## 예상 피해(위험·기회 항의 재료)", "",
                 f"계획 {counts['strike_plans']}개의 시작 판에서 공격자마다·대상마다 닿는 비율과 예상 피해를 견줬다. "
                 f"다른 건이 하나라도 있는 판 {counts['strike_plans_diff']}개.", "",
                 "| 공격자 | 대상 | 다른 것 | 건수 | 예(자리: Core / 시뮬레이터, 대상 상태) |", "|---|---|---|---:|---|"]
        for key, count in strike_counts.most_common(30):
            tag_, core_value, sim_value, status = strike_examples[key]
            text.append(f"| {key[0]} | {key[1]} | {key[2]} | {count} | {tag_}: {core_value} / {sim_value}, {status} |")
        text += ["", "### 평가 차이가 계획 차이로 이어지나", "",
                 "시작 판의 예상 피해가 어떻게 다른가로 판을 나눠, 시작 값(빠른 V)이 같은 판 수와 계획 전체가 같은 판 수를 센다.", "",
                 "| 시작 판의 예상 피해 | 판 | 시작 값 같음 | 계획 전체 같음 |", "|---|---:|---:|---:|"]
        for kind, label in (("same", "모두 같음"), ("damage", "예상 피해만 다름(표식 증폭)"), ("reach", "닿는 비율만 다름(도달 표)"),
                            ("both", "둘 다 다름"), ("other", "그 밖")):
            total = sum(v for (k, _, _), v in kind_counts.items() if k == kind)
            if total:
                text.append(f"| {label} | {total} | {sum(v for (k, r, _), v in kind_counts.items() if k == kind and r)} | "
                            f"{sum(v for (k, _, sp), v in kind_counts.items() if k == kind and sp)} |")
    text += ["", "## 판별", "", "| 판 | 계획 | 전체 같음 | 유닛마다 같음 | 첫 행동 같음 | 시작 값 같음 |", "|---|---:|---:|---:|---:|---:|"]
    for short in sorted(by_stage):
        c = by_stage[short]
        text.append(f"| {short} | {c['plans']} | {c['same_plan']} | {c['same_units']} | {c['same_first']} | {c['root_same']} |")
    (out / "summary.md").write_text("\n".join(text) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(text))
    for example in examples:
        print("  -", example)
    return 0


# ---------------------------------------------------------------- Core 안의 판 결과
def sign_p(a: int, b: int) -> float:
    """양측 부호 검정(정확 이항)."""
    from math import comb
    n = a + b
    return 1.0 if n == 0 else min(1.0, 2 * sum(comb(n, i) for i in range(min(a, b) + 1)) / 2 ** n)


def run_table(folder: Path) -> dict:
    """(스테이지 키, 각본) → 그 판의 요약. 판 결과는 runs.tsv, 나머지는 결정 줄에서 센다.
    kill_round = 메인이 쓰러진 라운드(안 쓰러졌으면 라운드 수 + 1). 유닛 수는 마지막 적 결정 직전 판 기준이다."""
    import csv
    with (folder / "runs.tsv").open(encoding="utf-8") as f:
        runs = {(int(r["stage"]), r["script"]): r for r in csv.DictReader(f, delimiter="\t")}
    meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
    limit = int(meta["rounds"])
    table = {}
    for key, run in runs.items():
        defeat = run["outcome"] == "Defeat"
        table[key] = {"outcome": run["outcome"], "rounds": int(run["rounds"]), "kill_round": int(run["rounds"]) if defeat else limit + 1,
                      "decisions": int(run["decisions"]), "error": run["error"], "attacks": 0, "moves": 0, "turns": 0,
                      "plans": 0, "replans": 0, "cap": 0, "plan_ms": 0.0, "enemy_lost": 0, "player_lost": 0, "main_hp": None}
    turns = set()
    for text in read_lines(folder, "decisions.jsonl"):
        line = json.loads(text)
        row = table.get((line["stage"], line["script"]))
        if row is None:
            continue
        kind = line["decision"]["kind"]
        row["attacks"] += kind == "Attack"
        row["moves"] += kind == "Move"
        turn = (line["stage"], line["script"], line["round"])
        if turn not in turns:
            turns.add(turn)
            row["turns"] += 1
        plan = line.get("plan")
        if plan:
            row["cap"] += int(plan.get("capHits") or 0)
            if plan.get("made"):
                row["plans"] += 1
                row["replans"] += line["ordinal"] > 1      # 턴의 첫 결정이 아닌데 다시 계획 = 판이 예측과 달랐다
                row["plan_ms"] += float(plan["made"]["stats"]["ms"])
        units = line["units"]
        row["enemy_lost"] = sum(1 for u in units if u["owner"] == "Enemy" and u["hp"] <= 0)
        row["player_lost"] = sum(1 for u in units if u["owner"] == "Player" and u["hp"] <= 0)
        mains = [u["hp"] for u in units if u.get("role") == "Main"]
        row["main_hp"] = mains[0] if mains else None
    return table


def run_summary(name: str, table: dict) -> list[str]:
    rows = list(table.values())
    n = max(1, len(rows))
    defeats = sum(r["outcome"] == "Defeat" for r in rows)
    turns = max(1, sum(r["turns"] for r in rows))
    text = [f"### {name}", "",
            f"- 판 {len(rows)}개, 메인을 잡은 판 {defeats}({defeats / n:.1%}), 메인이 쓰러진 라운드 평균 {sum(r['kill_round'] for r in rows) / n:.2f}"
            f"(안 쓰러진 판은 라운드 수 + 1로 셈), 오류 {sum(bool(r['error']) for r in rows)}",
            f"- 적 턴 {turns}개, 턴당 공격 {sum(r['attacks'] for r in rows) / turns:.2f}·이동 {sum(r['moves'] for r in rows) / turns:.2f}, "
            f"마지막 판 기준 잃은 적 평균 {sum(r['enemy_lost'] for r in rows) / n:.2f}·잃은 아군 평균 {sum(r['player_lost'] for r in rows) / n:.2f}"]
    plans = sum(r["plans"] for r in rows)
    if plans:
        text.append(f"- 계획 {plans}개(그중 턴 도중 다시 세운 것 {sum(r['replans'] for r in rows)}), 계획이 실패해 게임 AI로 고른 결정 "
                    f"{sum(r['cap'] for r in rows)}, 계획 하나 평균 {sum(r['plan_ms'] for r in rows) / plans / 1000:.1f}초")
    by_script = defaultdict(list)
    for (_, script), r in table.items():
        by_script[script].append(r)
    text.append("- 각본별 메인을 잡은 판·평균 라운드: " + ", ".join(
        f"{script} {sum(r['outcome'] == 'Defeat' for r in rs)}/{len(rs)}·{sum(r['kill_round'] for r in rs) / len(rs):.2f}"
        for script, rs in sorted(by_script.items())))
    return text + [""]


def cmd_runs(args) -> int:
    """Core 안에서 돌린 판의 결과 요약. 폴더를 둘 주면 같은 판(스테이지 × 각본)끼리 짝 비교한다(뒤 폴더가 더 빨리 잡았나)."""
    folders = [Path(f) for f in args.dumps]
    tables = [run_table(f) for f in folders]
    text = []
    for folder, table in zip(folders, tables):
        meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
        label = f"{folder.name} — {meta['decisionModel']}, 기믹 {'켬' if meta.get('gimmicks', True) else '끔'}"
        if meta["decisionModel"] == "TurnPlanner":
            label += f", {planner_name(meta['style'])}"
            if meta["style"].get("hazardWeight") is not None:
                label += f", 기믹 무게 {meta['style']['hazardWeight']:g}"
        text += run_summary(label, table)
    for index in range(1, len(tables)):
        base, new = tables[0], tables[index]
        keys = sorted(set(base) & set(new))
        faster = sum(new[k]["kill_round"] < base[k]["kill_round"] for k in keys)
        slower = sum(new[k]["kill_round"] > base[k]["kill_round"] for k in keys)
        text += [f"### 짝 비교: {folders[0].name} → {folders[index].name} ({len(keys)}판)", "",
                 f"- 메인을 더 빨리 잡음 {faster}, 더 늦음 {slower}, 같음 {len(keys) - faster - slower} (부호 검정 p {sign_p(faster, slower):.4f})"]
        scripts = sorted({k[1] for k in keys})
        text.append("- 각본별(빠름 대 늦음): " + ", ".join(
            f"{sc} {sum(new[k]['kill_round'] < base[k]['kill_round'] for k in keys if k[1] == sc)} 대 "
            f"{sum(new[k]['kill_round'] > base[k]['kill_round'] for k in keys if k[1] == sc)}" for sc in scripts))
        key_to_stage = {key: stage_name.replace("Combat_LD_", "") for stage_name, key in stage_keys().items()}
        text += ["", "| 판 | " + " | ".join(scripts) + " |", "|---|" + "---|" * len(scripts)]
        for stage in sorted({k[0] for k in keys}):
            cells = []
            for sc in scripts:
                a, b = base.get((stage, sc)), new.get((stage, sc))
                cells.append("" if a is None or b is None else f"{a['kill_round']} → {b['kill_round']}")
            text.append(f"| {key_to_stage.get(stage, stage)} | " + " | ".join(cells) + " |")
        text.append("")
    output = "\n".join(text)
    print(output)
    if args.out:
        Path(args.out).write_text(output + "\n", encoding="utf-8", newline="\n")
    return 0


# ---------------------------------------------------------------- 결과 수준 비교
class ReplayPlayer(Policy):
    """각본 플레이어: 1라운드에 정해 둔 이동만 하고(Advance) 그 뒤로는 아무것도 하지 않는다. 이동이 없으면 Hold다."""

    def __init__(self, name: str, first_round: list):
        self.name = name
        self._first = list(first_round)

    def act(self, state: BattleState):
        if state.round == 1 and self._first:
            return self._first.pop(0)
        return EndTurn()


def advance_moves(lines: list, stage_key: int, state: BattleState, notes: list) -> list:
    """Core가 기록한 Advance 각본의 1라운드 이동을 시뮬레이터 유닛 번호로 옮긴다(같은 종류·같은 칸의 유닛).
    1라운드 플레이어 턴은 적이 움직이기 전이라 Core와 시뮬레이터의 판이 같다."""
    moves = []
    for line in lines:
        if line["stage"] != stage_key or line["script"] != "Advance" or line["round"] != 1 or line["kind"] != "move":
            continue
        actor = next(u for u in line["before"]["units"] if u["id"] == line["actor"])
        path = tuple(tuple(c) for c in line["action"]["path"])
        unit = next((u for u in state.living(Side.PLAYER) if u.cell == path[0] and u.name == actor["key"]), None)
        if unit is None:
            unit = next((u for u in state.living(Side.PLAYER) if u.cell == path[0]), None)
        if unit is None:
            notes.append(f"{stage_key}: 이동을 옮길 유닛을 찾지 못함 {actor['key']}@{path[0]}")
            continue
        moves.append(Move(unit.uid, path))
    return moves


def cmd_outcomes(args) -> int:
    """Core에서 돌린 Hold·Advance 각본을 시뮬레이터에서 같은 적 AI로 돌려, 메인이 쓰러진 라운드를 견준다.
    시뮬레이터는 씨앗을 바꿔 여러 번 돌린다(증원이 무엇이 어디에 나오는지와 처치 연쇄의 대상이 난수라서)."""
    from sim.enemy import make_enemy_policy
    from sim.run import run_battle
    folder = Path(args.dump)
    meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
    if meta.get("gimmicks", True):
        raise SystemExit("기믹을 켠 내보내기입니다. 시뮬레이터는 기믹을 돌리지 않으므로 기믹을 끈 내보내기와만 견줍니다.")
    enemy_name = planner_name(meta["style"]) if meta["decisionModel"] == "TurnPlanner" else "game"
    limit = int(meta["rounds"])
    core = run_table(folder)
    actions = [json.loads(text) for text in read_lines(folder, "player_actions.jsonl")]
    assets = GameAssets()
    key_to_stage = {key: name for name, key in stage_keys().items()}
    notes: list = []
    rows = []
    for (stage_key, script), run in sorted(core.items()):
        if script not in ("Hold", "Advance"):
            continue
        stage = assets.stage(key_to_stage[stage_key])
        kills = []
        for seed in range(args.seeds):
            loadout = assets.player_loadout()
            probe = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
            first = advance_moves(actions, stage_key, probe, notes) if script == "Advance" else []
            record, _ = run_battle(stage, assets, ReplayPlayer(f"player-{script}", first), make_enemy_policy(enemy_name), seed,
                                   max_rounds=limit)
            kills.append(record.rounds if record.outcome == "enemy_win" else limit + 1)
        rows.append((stage.name.replace("Combat_LD_", ""), script, run["kill_round"], kills))
    exact = sum(core_kill in kills for _, _, core_kill, kills in rows)
    inside = sum(min(kills) <= core_kill <= max(kills) for _, _, core_kill, kills in rows)
    core_mean = sum(r[2] for r in rows) / max(1, len(rows))
    sim_mean = sum(sum(r[3]) / len(r[3]) for r in rows) / max(1, len(rows))
    faster = sum(core_kill < min(kills) for _, _, core_kill, kills in rows)
    slower = sum(core_kill > max(kills) for _, _, core_kill, kills in rows)
    text = [f"# 결과 수준 비교: Core {meta['decisionModel']} 대 시뮬레이터 `{enemy_name}` (각본 Hold·Advance, {limit}라운드, 씨앗 {args.seeds}개)", "",
            f"- 판 {len(rows)}개. 메인이 쓰러진 라운드 평균: Core {core_mean:.2f} / 시뮬레이터 {sim_mean:.2f}(안 쓰러지면 {limit + 1})",
            f"- Core의 값이 시뮬레이터 씨앗들 중 하나와 같음 {exact}, 씨앗들의 범위 안 {inside}, "
            f"범위보다 빠름 {faster}, 범위보다 늦음 {slower}", "",
            "| 판 | 각본 | Core | 시뮬레이터(씨앗마다) |", "|---|---|---:|---|"]
    for stage_name, script, core_kill, kills in rows:
        text.append(f"| {stage_name} | {script} | {core_kill} | {' '.join(str(k) for k in kills)} |")
    if notes:
        text += ["", "참고: " + "; ".join(sorted(set(notes)))]
    output = "\n".join(text)
    print(output)
    if args.out:
        Path(args.out).write_text(output + "\n", encoding="utf-8", newline="\n")
    return 0


# ---------------------------------------------------------------- 기믹으로 잃은 유닛
def rail_cells(stage_name: str) -> set:
    """스테이지 전투 에셋의 선로 칸(시뮬레이터는 기믹을 읽지 않으므로 에셋에서 바로 읽는다)."""
    path = DB_ROOT / "Stage" / "Combat" / f"{stage_name}.asset"
    if not path.is_file():
        return set()
    found = re.search(r"railCells:\r?\n((?:    - x: \d+\r?\n      y: \d+\r?\n)+)", path.read_text(encoding="utf-8"))
    return {(int(x), int(y)) for x, y in re.findall(r"- x: (\d+)\r?\n      y: (\d+)", found.group(1))} if found else set()


def hazard_table(folder: Path) -> dict:
    """(스테이지 키, 각본) → 플레이어가 공격하지 않는 각본(Hold·Advance)에서 적이 잃은 것.
    이 각본들에서는 적이 잃는 유닛·체력이 기믹이나 자기 편 범위 피해에서만 나온다.
    deaths = [(라운드, 유닛 키, 죽기 전 칸, 선로 칸인가)], hp = 마지막 적 결정 직전 판에서 적이 잃은 체력 합.
    exposed = 계획을 세울 때(시작 판) 예보가 손실을 답한 우리 유닛 수의 합(내보내기에 hazards 칸이 있을 때만)."""
    key_to_stage = {key: name for name, key in stage_keys().items()}
    rails: dict = {}
    table: dict = {}
    previous: dict = {}
    for text in read_lines(folder, "decisions.jsonl"):
        line = json.loads(text)
        if line["script"] not in ("Hold", "Advance"):
            continue
        key = (line["stage"], line["script"])
        row = table.setdefault(key, {"deaths": [], "hp": 0, "exposed": 0, "plans": 0})
        if line["stage"] not in rails:
            rails[line["stage"]] = rail_cells(key_to_stage.get(line["stage"], ""))
        enemies = {u["id"]: u for u in line["units"] if u["owner"] == "Enemy"}
        for uid, unit in enemies.items():
            before = previous.get(key, {}).get(uid)
            if before and before["hp"] > 0 and unit["hp"] <= 0:
                cell = tuple(before.get("cell") or ())
                row["deaths"].append((line["round"], unit["key"], cell, cell in rails[line["stage"]]))
        previous[key] = enemies
        row["hp"] = sum(u["maxHp"] - max(0, u["hp"]) for u in enemies.values())
        made = (line.get("plan") or {}).get("made")
        if made:
            row["plans"] += 1
            for unit in ((made.get("hazards") or {}).get("units") or []):
                row["exposed"] += unit["owner"] == "Enemy" and unit["scored"] > 0
    return table


def cmd_hazards(args) -> int:
    """기믹을 켠 내보내기에서, 플레이어가 공격하지 않는 30판(Hold·Advance)의 적 손실을 센다. 폴더가 여럿이면 나란히 낸다."""
    folders = [Path(f) for f in args.dumps]
    tables = [hazard_table(f) for f in folders]
    key_to_stage = {key: name.replace("Combat_LD_", "") for name, key in stage_keys().items()}
    text = ["# 기믹으로 잃은 적 유닛 (Hold·Advance 각본)", ""]
    for folder, table in zip(folders, tables):
        meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
        deaths = [d for row in table.values() for d in row["deaths"]]
        label = f"{meta['decisionModel']}, 기믹 {'켬' if meta.get('gimmicks', True) else '끔'}"
        weight = (meta.get("style") or {}).get("hazardWeight")
        if meta["decisionModel"] == "TurnPlanner" and weight is not None:
            label += f", 기믹 무게 {weight:g}"
        text.append(f"- `{folder.name}` ({label}): 판 {len(table)}개, 잃은 적 유닛 {len(deaths)}기(선로 칸 위 "
                    f"{sum(d[3] for d in deaths)}기), 적이 잃은 체력 {sum(row['hp'] for row in table.values())}, "
                    f"계획 때 예보 손실이 있던 우리 유닛 {sum(row['exposed'] for row in table.values())}")
    keys = sorted({k for table in tables for k, row in table.items() if row["deaths"] or row["hp"]})
    if keys:
        text += ["", "| 판 | 각본 | " + " | ".join(f.name for f in folders) + " |", "|---|---|" + "---|" * len(folders)]
        for key in keys:
            cells = []
            for table in tables:
                row = table.get(key)
                if row is None:
                    cells.append("")
                    continue
                marks = ", ".join(f"r{rd} {name.replace('Unit_', '')}@{cell[0]},{cell[1]}{'(선로)' if on else ''}"
                                  for rd, name, cell, on in row["deaths"])
                cells.append(f"{len(row['deaths'])}기 · 체력 {row['hp']}" + (f" · {marks}" if marks else ""))
            text.append(f"| {key_to_stage.get(key[0], key[0])} | {key[1]} | " + " | ".join(cells) + " |")
    output = "\n".join(text)
    print(output)
    if args.out:
        Path(args.out).write_text(output + "\n", encoding="utf-8", newline="\n")
    return 0


# ---------------------------------------------------------------- 새 룰(Tactical) 대 시뮬레이터 tac
def cmd_tac(args) -> int:
    """설계 docs/2026-12-08-tac-core-port-design.md FP13 · V3~V5. 본체는 tools/core_tac_compare.py다."""
    import core_tac_compare
    folder = Path(args.dump)
    default = folder / ("tac_compare_haboob_rule" if args.haboob_rule else "tac_compare")
    return core_tac_compare.run_tac(folder, Path(args.out) if args.out else default, args.stages,
                                    sys.modules[__name__], haboob_rule=args.haboob_rule)


def cmd_gimmick(args) -> int:
    """설계 docs/2026-12-08-tac-core-port-design.md §12 H4. 본체는 tools/core_gimmick_loss.py다."""
    import core_gimmick_loss
    return core_gimmick_loss.run_gimmick([Path(name) for name in args.dumps], sys.modules[__name__])


# ---------------------------------------------------------------- 두 내보내기가 같은가
def cmd_same(args) -> int:
    """두 내보내기의 적 결정이 줄마다 같은지 본다(회귀 확인). 견주는 것은 (스테이지, 각본, 라운드, 순번, 고른 행동)과,
    둘 다 계획을 새로 세운 줄이면 계획의 행동 순서다. 시간·진단 칸은 견주지 않는다.
    --stages를 주면 그 스테이지 키만 본다(한쪽이 일부 판만 돌린 실행일 때). 다르면 종료 값 1."""
    wanted = {int(k) for k in args.stages.split(",")} if args.stages else None

    def load(folder: Path) -> list:
        lines = [json.loads(text) for text in read_lines(folder, "decisions.jsonl")]
        return [line for line in lines if wanted is None or line["stage"] in wanted]

    def key(line: dict) -> tuple:
        return (line["stage"], line["script"], line["round"], line["ordinal"], json.dumps(line["decision"], sort_keys=True))

    left, right = load(Path(args.left)), load(Path(args.right))
    same = plans = plans_same = 0
    first = None
    for a, b in zip(left, right):
        if key(a) == key(b):
            same += 1
        elif first is None:
            first = (key(a)[:4], a["decision"], b["decision"])
        made_a, made_b = (a.get("plan") or {}).get("made"), (b.get("plan") or {}).get("made")
        if made_a or made_b:
            plans += 1
            plans_same += bool(made_a) and bool(made_b) and made_a["steps"] == made_b["steps"]
    total = max(len(left), len(right))
    print(f"결정 줄 {len(left)} / {len(right)}, 같은 줄 {same}/{total}, 계획 {plans}개 중 행동 순서가 같은 것 {plans_same}")
    if first is not None:
        print(f"처음 다른 줄 {first[0]}: {first[1]} / {first[2]}")
    return 0 if same == total and plans_same == plans else 1


def cmd_definitions(args) -> int:
    folder = Path(args.dump)
    assets = GameAssets()
    defs = Definitions(assets)
    key_to_stage = {key: name for name, key in stage_keys().items()}
    seen = {}
    problems = Counter()
    for text in read_lines(folder, "definitions.jsonl"):
        line = json.loads(text)
        stage = assets.stage(key_to_stage[line["stage"]])
        stage_defs = defs.for_stage(stage)
        for unit in line["units"]:
            try:
                defn = defs.get(stage_defs, unit["key"])
            except KeyError as error:
                problems[f"정의 없음: {error}"] += 1
                continue
            core_traits = sorted(t["type"].removesuffix("TraitSpec") for t in unit["traits"])
            sim_traits = sorted({t.kind for t in defn.traits} | set(category_traits(defn)))
            row = (unit["key"], defn.name, unit["owned"])
            facts = {"maxHp": (unit["maxHp"], defn.max_hp), "attack": (unit["attack"], defn.attack),
                     "defense": (unit["defense"], defn.defense), "range": (unit["range"], defn.attack_range),
                     "category": (unit["category"].upper(), defn.category.name), "traits": (core_traits, sim_traits)}
            seen[row] = (facts, unit.get("method"))
            # 특성 수치: Core가 읽은 값과 시뮬레이터가 읽은 값(같은 이름의 칸만). 훈련 특성은 성장 정의의 1등급 값이어야 한다.
            for trait in unit["traits"]:
                kind = trait["type"].removesuffix("TraitSpec")
                mine = defn.trait(kind)
                if mine is None:
                    continue
                core_values = {k.lower(): v for k, v in trait.items() if k not in ("type", "TraitKey")}
                sim_values = {k.lower(): v for k, v in mine.data.items()}
                for key in sorted(set(core_values) & set(sim_values)):
                    if core_values[key] != sim_values[key]:
                        problems[f"{unit['key']} 특성 {kind}.{key}: Core {core_values[key]} / 시뮬레이터 {sim_values[key]}"] += 1
            for name, (core, sim) in facts.items():
                if core != sim:
                    problems[f"{unit['key']}({defn.name}, 아군 {unit['owned']}) {name}: Core {core} / 시뮬레이터 {sim}"] += 1
    print(f"유닛 정의 {len(seen)}종(키·소유 구분)")
    for (key, name, owned), (facts, method) in sorted(seen.items()):
        print(f"  {key:26s} {name:26s} {'아군' if owned else '적  '} HP {facts['maxHp'][0]:3d} 공 {facts['attack'][0]:2d} 방 {facts['defense'][0]:2d}"
              f" 사거리 {facts['range'][0]} {facts['category'][0]:7s} 특성 {','.join(facts['traits'][0]) or '-'}")
    print("다른 곳:" if problems else "다른 곳 없음")
    for text, count in problems.most_common():
        print(f"  {text} (전투 {count})")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    p = sub.add_parser("placements")
    p.add_argument("out")
    p.set_defaults(func=cmd_placements)
    p = sub.add_parser("definitions")
    p.add_argument("dump")
    p.set_defaults(func=cmd_definitions)
    p = sub.add_parser("transitions")
    p.add_argument("dump")
    p.add_argument("--examples", type=int, default=12)
    p.set_defaults(func=cmd_transitions)
    p = sub.add_parser("compare")
    p.add_argument("dump")
    p.add_argument("--out")
    p.add_argument("--stages", help="쉼표로 나눈 판 이름(P20,P21 …)만")
    p.add_argument("--all-details", action="store_true", help="같은 결정이어도 항이 다르면 mismatches.jsonl에 적는다")
    p.set_defaults(func=cmd_compare)
    p = sub.add_parser("tac")
    p.add_argument("dump")
    p.add_argument("--out")
    p.add_argument("--stages", help="쉼표로 나눈 판 이름(P20,P21 …)만")
    p.add_argument("--haboob-rule", action="store_true",
                   help="진단: 게임의 하붑 조준 규칙을 시뮬레이터에 덧씌우고 견준다(결과는 tac_compare_haboob_rule)")
    p.set_defaults(func=cmd_tac)
    p = sub.add_parser("gimmick", help="적 유닛이 전투가 아닌 일(기믹 · 지형)로 잃은 체력을 센다")
    p.add_argument("dumps", nargs="+")
    p.set_defaults(func=cmd_gimmick)
    p = sub.add_parser("outcomes")
    p.add_argument("dump")
    p.add_argument("--seeds", type=int, default=6)
    p.add_argument("--out")
    p.set_defaults(func=cmd_outcomes)
    p = sub.add_parser("same")
    p.add_argument("left")
    p.add_argument("right")
    p.add_argument("--stages", help="쉼표로 이은 스테이지 키. 주면 그 판만 견준다")
    p.set_defaults(func=cmd_same)
    p = sub.add_parser("hazards")
    p.add_argument("dumps", nargs="+", help="내보내기 폴더. 여럿이면 나란히")
    p.add_argument("--out")
    p.set_defaults(func=cmd_hazards)
    p = sub.add_parser("runs")
    p.add_argument("dumps", nargs="+", help="내보내기 폴더. 둘 이상이면 첫 폴더를 기준으로 짝 비교")
    p.add_argument("--out")
    p.set_defaults(func=cmd_runs)
    p = sub.add_parser("plans")
    p.add_argument("dump")
    p.add_argument("--stages", help="쉼표로 나눈 판 이름(예: P20,P23). 비우면 전부")
    p.add_argument("--examples", type=int, default=8)
    p.add_argument("--noise", action="store_true", help="시뮬레이터 계획을 예측 씨앗만 바꿔 다시 세워, 난수만으로 갈리는 정도를 함께 낸다")
    p.add_argument("--core-hq", action="store_true", help="시뮬레이터 평가기의 본부 가치를 Core 판의 정의(나온 증원 포함)로 맞추고 견준다")
    p.set_defaults(func=cmd_plans)
    args = parser.parse_args()
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
