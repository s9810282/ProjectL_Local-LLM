"""하네스(Unity 밖의 Core)의 새 룰 기록과 시뮬레이터를 맞대 본다.

하네스의 `tac` · `tacllm` 모드가 적는 기록 파일(JSONL, 결정마다 결정 직전 판 + Core의 결정 기록)을 읽어, 줄마다 시뮬레이터를 같은 판에 세우고
결정 · 고른 후보의 항과 사실 · 턴 상태를 견준다. LLM 종류의 줄은 고르는 층의 줄과 화면 글자도 견준다
(설계 docs/2026-12-09-tac-llm-unity-design.md §5의 U2 · U3을 하네스의 시험 판에서 미리 보는 것).
Unity의 운영 스테이지에서 보는 것은 결정 내보내기와 `tools/core_compare.py tac`이 한다. 이 도구는 Unity 없이 돈다.

  dotnet run --project LLMTest/core_port/harness/Harness --no-build -- tacllm <판> <씨앗> <기록 파일> <적 턴 수>
  python LLMTest/tools/core_tac_harness.py <기록 파일> [--show 6]

시험 판은 에셋이 없어서 유닛 정의를 기록의 판에서 만든다(하네스의 TacBoardJson이 적는 칸). 판에 시뮬레이터가 읽지 않는 것
(도발, 여러 칸 유닛, 기믹)은 없다. 묶음(판, 씨앗, 종류, 가짜 묻는 길)마다 한 줄을 적고, 다른 것이 있는 묶음 수가 종료 값이다.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import random
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(ROOT / "tools"))

import core_tac_compare as tool  # noqa: E402
from sim.assets import (Category, ChoiceAngle, ChoiceMode, Objective, Owner, Shape, Splash, StageDef, Targeting, TerrainDef,  # noqa: E402
                        TerrainKind, TerrainPlacement, Trait, UnitDef, WallDelivery, WallPropagation)
from sim.state import ActionUse, BattleState, StaticBoard, Structure, Unit  # noqa: E402
from sim.tac_ai import tac_from_name  # noqa: E402
from sim.targeting import Side  # noqa: E402

USE = {"Deferred": ActionUse.DEFERRED, "Available": ActionUse.AVAILABLE, "Moved": ActionUse.MOVED, "Attacked": ActionUse.ATTACKED}
KINDS = {"HighGround": TerrainKind.HIGH_GROUND, "Sandstorm": TerrainKind.SANDSTORM, "WeakGround": TerrainKind.WEAK_GROUND,
         "Cliff": TerrainKind.CLIFF}


def build(board: dict) -> BattleState:
    """기록의 판(하네스 TacBoardJson) → 시뮬레이터 상태. 적 턴의 판이다."""
    terrain = [TerrainPlacement(TerrainDef("wall", TerrainKind.WALL, 0), tuple(cell), 100 + index, (1, 2))
               for index, cell in enumerate(board["walls"])]
    for index, tile in enumerate(board.get("terrain", [])):
        if tile["kind"] in ("HighGround", "Sandstorm", "WeakGround"):
            terrain.append(TerrainPlacement(TerrainDef(tile["kind"], KINDS[tile["kind"]], tile["threshold"]), tuple(tile["cell"]),
                                            500 + index, (1, 2)))
    cliffs = frozenset(tuple(tile["cell"]) for tile in board.get("terrain", []) if tile["kind"] == "Cliff")
    weak = {tuple(tile["cell"]): tile["entries"] for tile in board.get("terrain", [])
            if tile["kind"] == "WeakGround" and tile["entries"] < tile["threshold"]}
    stage = StageDef(name="fixture", width=board["w"], height=board["h"], objective=Objective.BOSS, enemy_level=1, seed=0,
                     enemies=(), headquarters=None, headquarters_anchor=None, deployment_cells=frozenset(), terrain=tuple(terrain),
                     reinforcement=None, rail_cells=(), gimmicks=frozenset(), corner_cut_ticks=board["cut"])
    state = BattleState(board=StaticBoard(stage), units={}, structures={}, cliffs=cliffs, weak_entries=weak,
                        turn_side=Side.ENEMY, round=1, rng=random.Random(0))
    for unit in board["units"]:
        targeting = Targeting("m", Shape(unit["shape"]), ChoiceMode(unit["choice"]), Splash(unit["splash"]), unit["splashPercent"],
                              ChoiceAngle(unit["angle"]))
        # 시험 판은 에셋이 없다. 유닛 이름은 기록의 유닛 키 이름으로 만들되, 에셋 파일 이름이 다른 유닛은 그 이름을 쓴다(화면의 이름).
        defn = UnitDef(name=tool.SCREEN_NAMES.get(unit["key"], unit["key"]), key=0, owner=Owner.BOTH,
                       category=Category(unit["category"]), max_hp=unit["maxHp"],
                       defense=unit["defense"], attack=unit["attack"], attack_range=unit["range"], move=unit["move"],
                       targeting=targeting, wall_delivery=WallDelivery(unit["delivery"]),
                       wall_propagation=WallPropagation(unit["propagation"]), can_move=unit["canMove"], can_attack=unit["canAttack"],
                       forced_move_immune=False, footprint=(1, 1),
                       traits=tuple(Trait(name, {}) for name in unit["traits"] if name == "Leap"))
        statuses = {}
        if unit["bind"]:
            statuses["bind"] = 1
        if unit["disarm"]:
            statuses["disarm"] = 1
        if unit["use"] == "Moved":
            statuses["moved"] = 1
        state.units[unit["id"]] = Unit(uid=unit["id"], defn=defn, side=Side.PLAYER if unit["owner"] == "Player" else Side.ENEMY,
                                       cell=tuple(unit["cell"]), hp=unit["hp"], max_hp=unit["maxHp"], attack=unit["attack"],
                                       defense=unit["defense"], use=USE[unit["use"]], is_main=unit["main"], statuses=statuses)
    for structure in board["structures"]:
        state.structures[structure["id"]] = Structure(
            sid=structure["id"], name="hq", side=Side.PLAYER if structure["owner"] == "Player" else Side.ENEMY,
            cells=tuple(tuple(cell) for cell in structure["cells"]), hp=structure["hp"], max_hp=structure["maxHp"])
    return state


def core_action(text: str) -> tuple:
    """하네스가 적은 결정 글자 → (종류, 유닛, 도착 칸 또는 조준)."""
    text = text.split(" taunt ")[0]
    if text == "End":
        return ("end", 0, None)
    head, rest = text.split(" ", 1)
    kind, actor = head.split("#")
    if kind == "Move":
        last = rest.split("path ")[1].split(">")[-1]
        return ("move", int(actor), tuple(int(value) for value in last.split(",")))
    aim = rest.split("aim ")[1]
    if aim.startswith("Cell@"):
        return ("attack", int(actor), tuple(int(value) for value in aim[5:].split("/")[0].split(",")))
    if aim.startswith("Direction/"):
        return ("attack", int(actor), aim.split("/")[1])
    return ("attack", int(actor), None)


def run(path: Path, show: int = 6) -> int:
    totals: dict[tuple, dict] = {}
    policies: dict[tuple, object] = {}
    previous = None
    for text in path.read_text(encoding="utf-8").splitlines():
        row = json.loads(text)
        kind, fake = row["kind"], row.get("fake")
        key = (row["fixture"], row["seed"], kind, fake)
        tally = totals.setdefault(key, {"n": 0, "same": 0, "detail": 0, "state": 0, "checked": 0, "picks": 0, "screens": 0,
                                        "screensSame": 0, "notes": []})
        record = row["tac"]
        llm = tool.LLM_MODELS.get(kind)
        if (kind, fake) not in policies:
            policies[(kind, fake)] = (tool.ReplayPicker(llm, fake) if llm
                                      else tac_from_name(tool.PERSONA_NAME[tool.MODEL_PERSONA[kind]]))
        policy = policies[(kind, fake)]
        state = build(row["board"])
        action = core_action(row["decision"])
        # Core의 턴 상태 관리: 앞 줄에서 시뮬레이터가 낸 뒤의 상태가 이 줄에 Core가 적은 결정 전 상태와 같은가
        if previous is not None and previous[0] == key:
            tally["checked"] += 1
            expected = previous[1] if previous[2] == row["turn"] else tool.fresh_turn(tool.next_stall(previous[1]))
            diffs = tool.state_diffs(record["state"], expected)
            tally["state"] += not diffs
            if diffs:
                tally["notes"].append(f"#{row['ordinal']} 턴 상태 {diffs}")
        try:
            found = (tool.compare_llm_decision(policy, state, action, record) if llm
                     else tool.compare_decision(policy, state, action, record))
        except Exception as error:      # noqa: BLE001
            tally["n"] += 1
            tally["notes"].append(f"#{row['ordinal']} {type(error).__name__}: {error}")
            previous = None
            continue
        tally["n"] += 1
        same = found["result"] == "same"
        tally["same"] += same
        if not same:
            tally["notes"].append(f"#{row['ordinal']} 행동: core {found['core']} / sim {found['sim']}")
        detail = found["held"]
        if found["chosen"] is not None:
            detail = detail and not found["chosen"] and not found["rule"] and found["options"] and found["win"] and found["how"]
        elif record.get("how") not in ("end", "fallback") or found["sim"][0] != "end":
            detail = detail and found["sim"][0] == "end" and record.get("how") == "end"
        tally["detail"] += bool(detail)
        if not detail and same:
            tally["notes"].append(f"#{row['ordinal']} 기록: chosen {found['chosen']} rule {found['rule']} options {found['options']} "
                                  f"win {found['win']} how {found['how']} held {found['held']}")
        if llm:
            tally["picks"] += not found["picks"]
            if found["picks"]:
                tally["notes"].append(f"#{row['ordinal']} 고르는 층 {found['picks']}: core "
                                      f"{[(p['unit'], p['how'], p['rule'], p['picked']) for p in record.get('picks') or []]} / sim "
                                      f"{[(p['uid'], p['how'], p['rule'], p['picked']) for p in policy.picks]}")
            tally["screens"] += found["screens"][0]
            tally["screensSame"] += found["screens"][1]
            if found["screenDiff"] is not None:
                tally["notes"].append(f"#{row['ordinal']} 화면: core {found['screenDiff']['core'][:300]} / sim "
                                      f"{found['screenDiff']['sim'][:300]}")
        previous = (key, found["post"], row["turn"]) if same else None
    bad = 0
    sums = {"n": 0, "same": 0, "screens": 0, "screensSame": 0, "llm": 0, "picks": 0}
    for key, tally in totals.items():
        llm = key[2] in tool.LLM_MODELS
        ok = (tally["same"] == tally["n"] and tally["detail"] == tally["n"] and tally["state"] == tally["checked"]
              and (not llm or (tally["picks"] == tally["n"] and tally["screens"] == tally["screensSame"])))
        bad += not ok
        for name in ("n", "same", "screens", "screensSame"):
            sums[name] += tally[name]
        if llm:
            sums["llm"] += tally["n"]
            sums["picks"] += tally["picks"]
        layer = f" picks {tally['picks']:3} screens {tally['screensSame']}/{tally['screens']}" if llm else ""
        print(f"{key[0]:5} {key[1]:3} {key[2]:19} {str(key[3] or '-'):13} decisions {tally['n']:3} same action {tally['same']:3} "
              f"same record {tally['detail']:3} state {tally['state']}/{tally['checked']}{layer} {'OK' if ok else 'DIFF'}")
        for note in tally["notes"][:show]:
            print("     ", note)
    print(f"합: 결정 {sums['same']}/{sums['n']} 같음, LLM 종류의 고르는 층 {sums['picks']}/{sums['llm']} 같음, "
          f"화면 글자 {sums['screensSame']}/{sums['screens']} 같음")
    print("다른 것이 있는 묶음:", bad, "/", len(totals))
    return bad


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("records", help="하네스 tac · tacllm 모드가 적은 기록 파일(JSONL)")
    parser.add_argument("--show", type=int, default=6, help="묶음마다 보일 다른 줄 수")
    args = parser.parse_args()
    return run(Path(args.records), args.show)


if __name__ == "__main__":
    sys.exit(min(main(), 255))
