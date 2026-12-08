"""룰 다시 짜기 RB-i(고침 한 바퀴 뒤 다시 재기)의 그림 자료(JSON). 계획 docs/2026-12-06-rule-ai-rebuild-plan.md TP-31.

12-04 가름 실험의 도구(results/playstyle/20261204_ra0/il_page_data.py)를 복사해 열만 바꿨다.
판 P22·P25·P30·P34 × 상대 plan8:c1 × 씨앗 9, 처음 네 적 턴(재기 전에 정함). 열은 복제·새 기준·무모·신중.
복제는 같은 씨앗으로 먼저 돌린 기록을 쓴다(<복제 접두>_game_g*. 새 룰과 무관해서 Q-RV2의 답을 기다리는 동안 돌렸다).
값과 판정은 싣지 않는다.
사용(LLMTest에서): python <이 파일> <측정 접두(예: 20261208T…Z_rbi)> <복제 접두(예: 20261207T125058Z_rbi)> <출력 JSON>
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim import look  # noqa: E402
from sim.targeting import Side  # noqa: E402

STAGES = ("P22", "P25", "P30", "P34")
PLAYER, SEED, TURNS = "plan8:c1", 9, 4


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


def groups(prefix, replica):
    return [
        ("새로 짠 룰 — 유닛 하나씩, 병종 수준의 저울로 고른다",
         "복제는 게임 Core 적 AI를 옮긴 것(지금까지의 기준)입니다. 새 기준은 새로 짠 룰이고, 무모와 신중은 새 기준에서 "
         "잃는 것의 무게와 전진 값만 바꾼 것입니다.", [
            ("복제", "게임 AI 복제", f"{replica}_game_g*"),
            ("새 기준", "새 룰(고친 뒤)", f"{prefix}_tac_g*"),
            ("무모", "잃는 것 × 0.5 · 전진 × 1.5", f"{prefix}_reckless_g*"),
            ("신중", "잃는 것 × 1.5 · 전진 × 0.7", f"{prefix}_cautious_g*")]),
    ]


def main():
    prefix, replica, out = sys.argv[1], sys.argv[2], Path(sys.argv[3])
    data = []
    for short in STAGES:
        stage = "Combat_LD_" + short
        first, definition, made = None, None, []
        for name, note, columns in groups(prefix, replica):
            runs = look.collect([(label, pattern) for label, _, pattern in columns], stage, SEED, PLAYER, TURNS, look.RESULTS)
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
        data.append({"stage": short, "player": PLAYER, "seed": SEED, "w": definition.width, "h": definition.height,
                     "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain],
                     "first": board(first), "groups": made})
    out.write_bytes(json.dumps({"stages": data}, ensure_ascii=False, separators=(",", ":")).encode("utf-8"))
    sys.stdout.reconfigure(encoding="utf-8")
    for stage in data:
        print(stage["stage"], [(g["name"][:6], [(c["label"], c["outcome"], c["rounds"]) for c in g["columns"]]) for g in stage["groups"]])
    print("바이트", out.stat().st_size)


if __name__ == "__main__":
    main()
