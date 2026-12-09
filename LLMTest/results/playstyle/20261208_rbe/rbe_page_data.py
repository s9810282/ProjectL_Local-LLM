"""RB-e 본 측정의 그림 자료(JSON). 설계 docs/2026-12-08-tac-llm-layer-design.md §5.4.

룰 다시 짜기의 도구(results/playstyle/20261207_rbi/rbi_page_data.py)를 복사해 열과 묶음만 바꿨다.
판 P22·P25·P30·P34 × 상대 plan8:c1 × 씨앗 25, 처음 네 적 턴(재기 전에 정함).
묶음 둘: 계수로 준 성격(룰 무모 · 새 룰 · 룰 신중)과 말로 준 성격(LLM 무모 · 새 룰 · LLM 신중).
값과 판정은 싣지 않는다.
사용(LLMTest에서): python <이 파일> <CPU 설정의 접두> <LLM 무모의 접두> <LLM 신중의 접두> <출력 JSON>
  접두 뒤에 _tac · _rreck · _rcaut · _lreck · _lcaut 과 _g*가 붙은 폴더를 읽는다.
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim import look  # noqa: E402
from sim.targeting import Side  # noqa: E402

STAGES = ("P22", "P25", "P30", "P34")
PLAYER, SEED, TURNS = "plan8:c1", 25, 4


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


def groups(cpu, reckless, cautious):
    rule = ("새 룰", "성격 없음(룰의 선택)", f"{cpu}_tac_g*")
    return [
        ("계수로 준 성격 — 허용 범위 안에서 룰이 계수를 바꿔 다시 매겨 고른다",
         "세 열 모두 새 룰의 후보와 점수를 씁니다. 룰 무모와 룰 신중은 최고점에서 100‰ 안의 후보만 놓고 "
         "잃는 것의 무게와 전진 값을 바꿔 다시 매긴 뒤 가장 높은 것을 둡니다.", [
            ("룰 무모", "잃는 것 × 0.5 · 전진 × 1.5", f"{cpu}_rreck_g*"),
            rule,
            ("룰 신중", "잃는 것 × 1.5 · 전진 × 0.7", f"{cpu}_rcaut_g*")]),
        ("말로 준 성격 — 허용 범위 안에서 LLM이 성격 지시문을 받아 고른다",
         "같은 100‰ 안의 후보를 로컬 LLM(Qwen3.5-4B)에게 보이고 고르게 합니다. 두 순서로 물어 답이 같을 때만 그 수를 두고, "
         "다르면 룰의 선택을 둡니다. 무모의 지시문은 \"칠 수 있으면 친다, 못 치면 가장 가까이\", 신중은 \"가장 덜 맞는 칸\"입니다.", [
            ("LLM 무모", "지시문: 맞는 것을 보지 않는다", f"{reckless}_lreck_g*"),
            rule,
            ("LLM 신중", "지시문: 덜 맞는 칸을 먼저", f"{cautious}_lcaut_g*")]),
    ]


def main():
    cpu, reckless, cautious, out = sys.argv[1], sys.argv[2], sys.argv[3], Path(sys.argv[4])
    data = []
    for short in STAGES:
        stage = "Combat_LD_" + short
        first, definition, made = None, None, []
        for name, note, columns in groups(cpu, reckless, cautious):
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
