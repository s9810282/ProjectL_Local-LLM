"""의도 층 실증의 눈으로 보기 자료(JSON). 계획 TP-16: P22·P30·P34 × 상대 plan8:c1 × 씨앗 1, 처음 네 적 턴.

열은 기준 · 가중치 j1:u1 · 의도 rush. 이름은 가리지 않는다. 의도 열에는 턴마다 국면 시간표(판 기록)를 붙인다.
사용(LLMTest에서): python <이 파일> <의도 층 기록 폴더 무늬> <출력 JSON>
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim import look  # noqa: E402
from sim.targeting import Side  # noqa: E402

STAGES = ("P22", "P30", "P34")
PLAYER, SEED, TURNS = "plan8:c1", 1, 4
BASE = ("기준", "20261202T000516Z_ms_i025vb_g*")
WEIGHTS = ("가중치 j1:u1", "20261202T022652Z_pad_j1u1_g*")


def unit_row(unit):
    return {"id": unit.uid, "side": "P" if unit.side is Side.PLAYER else "E", "cat": unit.defn.category.name,
            "x": unit.cell[0], "y": unit.cell[1], "hp": unit.hp, "max": unit.max_hp}


def board(state):
    return {"units": [unit_row(u) for u in state.living()],
            "hq": [list(cell) for s in state.structures.values() if s.alive for cell in s.cells],
            "cliffs": [list(cell) for cell in sorted(state.cliffs)]}


def actions(start, segment):
    """적 유닛의 이동·공격만, 자리까지(12-02 눈 점검 페이지와 같은 꼴)."""
    at = {uid: unit.cell for uid, unit in start.units.items()}
    out = []
    for entry in segment:
        unit = start.units.get(entry.get("uid"))
        if entry["type"] == "move" and entry.get("path") and entry.get("uid") in at:
            at[entry["uid"]] = tuple(entry["path"][-1])
        if unit is None or unit.side is not Side.ENEMY:
            continue
        if entry["type"] == "move" and entry.get("path"):
            out.append({"t": "move", "id": unit.uid, "cat": unit.defn.category.name,
                        "path": [list(cell) for cell in entry["path"]]})
        elif entry["type"] in ("attack", "self_destruct"):
            hits = []
            for hit in entry.get("hits", []):
                if hit.get("kind", "unit") != "unit" or hit["target"] not in start.units:
                    continue
                target = start.units[hit["target"]]
                hits.append({"id": target.uid, "side": "P" if target.side is Side.PLAYER else "E",
                             "cat": target.defn.category.name, "x": at[target.uid][0], "y": at[target.uid][1],
                             "killed": bool(hit.get("killed"))})
            out.append({"t": "attack", "id": unit.uid, "cat": unit.defn.category.name,
                        "x": at[unit.uid][0], "y": at[unit.uid][1], "hits": hits,
                        "self": entry["type"] == "self_destruct"})
    return out


def phase_of(record, round_, start):
    """그 라운드의 국면 시간표 한 줄(의도 층이 없는 설정은 None). 주 대상은 순서의 첫 유닛을 카테고리와 함께."""
    turns = ((record.get("planner") or {}).get("enemy") or {}).get("intent", {}).get("turns", [])
    entry = next((t for t in turns if t["round"] == round_), None)
    if entry is None:
        return None
    main = None
    if entry["phase"] == "rush" and entry["order"]:
        unit = start.units.get(entry["order"][0])
        if unit is not None:
            main = {"id": unit.uid, "cat": unit.defn.category.name, "x": unit.cell[0], "y": unit.cell[1]}
    return {"phase": entry["phase"], "triggers": entry["triggers"], "group": entry["group"], "strikers": entry["strikers"],
            "rally": entry["rally"], "main": main, "relaxed": entry["relaxed"]}


def main():
    pattern, out = sys.argv[1], Path(sys.argv[2])
    named = [BASE, WEIGHTS, ("의도 rush", pattern)]
    data = []
    for short in STAGES:
        stage = "Combat_LD_" + short
        runs = look.collect(named, stage, SEED, PLAYER, TURNS, look.RESULTS)
        first = runs[0][2][0][1]
        definition = first.board.stage
        columns = []
        for name, record, enemy in runs:
            turns = [{"round": round_, **board(end), "actions": actions(start, segment),
                      "phase": phase_of(record, round_, start)} for round_, start, end, segment in enemy]
            columns.append({"label": name, "enemy": record["enemy"].replace("enemy-", ""), "outcome": record["outcome"],
                            "rounds": record["rounds"], "turns": turns})
        data.append({"stage": short, "player": PLAYER, "seed": SEED, "w": definition.width, "h": definition.height,
                     "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain],
                     "first": board(first), "columns": columns})
    out.write_bytes(json.dumps(data, ensure_ascii=False, separators=(",", ":")).encode("utf-8"))
    sys.stdout.reconfigure(encoding="utf-8")
    for stage in data:
        print(stage["stage"], [(c["label"], c["outcome"], c["rounds"], [t["phase"]["phase"] if t["phase"] else "-" for t in c["turns"]])
                               for c in stage["columns"]])
    print("바이트", out.stat().st_size)


main()
