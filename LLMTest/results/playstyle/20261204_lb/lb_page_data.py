"""LLM 단계의 그림 자료(JSON). 설계 docs/2026-12-04-llm-unit-choice-design.md §4.3, 계획 TP-20.

판 P22·P25·P30·P34 × 상대 plan8:c1 × 씨앗 1, 처음 네 적 턴(재기 전에 정함).
묶음 둘: 계수로 준 성격(룰 무모·기준·룰 신중)과 말로 준 성격(LLM 무모·기준·LLM 신중). 값과 판정은 싣지 않는다.
사용(LLMTest에서):
  python results/playstyle/20261204_lb/lb_page_data.py <출력 JSON> base=<무늬> t0=<무늬> t60=<무늬> reckless=<무늬> cautious=<무늬>
      [seed=1] [player=plan8:c1] [delta=<폭>] [stages=P22,P25,P30,P34]
무늬 = results/sim 아래 폴더 이름의 무늬(예: 20261204T…Z_lbd_bt0_g*). reckless·cautious가 없으면 그 묶음은 뺀다(도구를 돌려 볼 때).
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim import look  # noqa: E402
from sim.targeting import Side  # noqa: E402

STAGES = ("P22", "P25", "P30", "P34")
TURNS = 4


def unit_row(unit):
    return {"id": unit.uid, "side": "P" if unit.side is Side.PLAYER else "E", "cat": unit.defn.category.name,
            "x": unit.cell[0], "y": unit.cell[1], "hp": unit.hp, "max": unit.max_hp}


def board(state):
    return {"units": [unit_row(u) for u in state.living()],
            "hq": [list(cell) for s in state.structures.values() if s.alive for cell in s.cells],
            "cliffs": [list(cell) for cell in sorted(state.cliffs)]}


def actions(start, segment):
    """적 유닛의 이동·공격만, 자리까지(12-04 가름 실험 페이지와 같은 꼴)."""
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


def groups(given):
    width = f"(폭 {given['delta']})" if "delta" in given else ""
    made = [("계수로 준 성격 — 룰이 범위 안에서 다른 계수로 고른다",
             f"룰의 바닥과 허용 범위{width} 안의 후보를 위협 회피 0%(무모)와 60%(신중)로 다시 점수 매겨 최고점을 고릅니다. "
             "기준은 지금 게임 AI 복제입니다(위협 회피 20%, 범위 없음).",
             [("룰 무모", "범위 안 · 위협 회피 0%", given["t0"]), ("기준", "게임 AI 복제", given["base"]),
              ("룰 신중", "범위 안 · 위협 회피 60%", given["t60"])])]
    if "reckless" in given and "cautious" in given:
        made.append(("말로 준 성격 — LLM이 범위 안에서 성격 설명대로 고른다",
                     f"같은 바닥과 허용 범위{width} 안의 후보를 성격 설명을 받은 LLM이 고릅니다. 두 순서로 물어 답이 같을 때만 "
                     "그 후보를 두고, 다르면 룰의 선택을 둡니다.",
                     [("LLM 무모", "범위 안 · 무모 설명", given["reckless"]), ("기준", "게임 AI 복제", given["base"]),
                      ("LLM 신중", "범위 안 · 신중 설명", given["cautious"])]))
    return made


def main():
    out = Path(sys.argv[1])
    given = dict(item.split("=", 1) for item in sys.argv[2:])
    for name in ("base", "t0", "t60"):
        if name not in given:
            raise SystemExit(__doc__)
    seed, player = int(given.get("seed", 1)), given.get("player", "plan8:c1")
    stages = tuple(given["stages"].split(",")) if "stages" in given else STAGES     # 도구를 돌려 볼 때만 바꾼다
    data = []
    for short in stages:
        stage = "Combat_LD_" + short
        first, definition, made = None, None, []
        for name, note, columns in groups(given):
            runs = look.collect([(label, pattern) for label, _, pattern in columns], stage, seed, player, TURNS, look.RESULTS)
            if first is None:
                first = runs[0][2][0][1]
                definition = first.board.stage
            for label, _, enemy in runs:                       # 모든 설정이 같은 판에서 출발하는지 확인한다
                if board(enemy[0][1]) != board(first):
                    raise SystemExit(f"{short} {name} {label}: 첫 적 턴 시작 판이 다릅니다")
            cols = []
            for (label, sub, _), (_, record, enemy) in zip(columns, runs):
                turns = [{"round": round_, **board(end), "actions": actions(start, segment)} for round_, start, end, segment in enemy]
                cols.append({"label": label, "sub": sub, "enemy": record["enemy"].replace("enemy-", ""),
                             "outcome": record["outcome"], "rounds": record["rounds"], "turns": turns})
            made.append({"name": name, "note": note, "columns": cols})
        data.append({"stage": short, "player": player, "seed": seed, "w": definition.width, "h": definition.height,
                     "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain],
                     "first": board(first), "groups": made})
    out.write_bytes(json.dumps({"stages": data}, ensure_ascii=False, separators=(",", ":")).encode("utf-8"))
    sys.stdout.reconfigure(encoding="utf-8")
    for stage in data:
        print(stage["stage"], [(g["name"][:9], [(c["label"], c["outcome"], c["rounds"]) for c in g["columns"]]) for g in stage["groups"]])
    print("바이트", out.stat().st_size)


if __name__ == "__main__":
    main()
