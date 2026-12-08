"""까닭 없는 움직임 검토의 그림 자료(JSON): (나)·(다) 꼴의 대표 사례를 그 턴 시작 판과 그 유닛의 행동으로 낸다.

results/playstyle/20261207_rbd/rbd_page_data.py를 복사해 고쳤다. 사례와 글은 이 파일에 적혀 있다(검토가 고른 것).
측정의 지표 값과 판정은 싣지 않는다. 결정 기록의 항별 점수는 '왜 그렇게 두었나'를 보이려고 싣는다.
사용(LLMTest에서): python <이 파일> <cases_tac.jsonl> <출력 JSON>
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))

import review_show  # noqa: E402
from review_patterns import PATTERNS  # noqa: E402
from sim.targeting import Side  # noqa: E402

SHORT = {"X1": "헛된 다음 턴", "X2": "대치", "C2": "제 편이 길을 막음", "A1": "잃는 것이 커서 안 침", "A2": "다음 턴의 대상",
         "A0": "번짐이 걸림", "B1n": "옆 상대를 두고 감", "C1": "칠 칸이 없음", "B2n": "위험 없이 빠짐"}
GROUP_NAME = {"다": "결함이나 빈틈으로 보이는 것", "나": "저울·규칙으로는 까닭이 있지만 판만 보면 보이지 않는 것"}

# (꼴, 판, 상대, 씨앗, 라운드, 유닛, 보이는 것, 까닭, 덧붙임 그림)
CASES = [
    ("X1", "P34", "rush", 1, 2, 4,
     "적 중장(4번)이 바로 옆의 플레이어 중장(11번)을 칠 수 있었는데 치지 않고, 본진 쪽으로 두 칸 올라갔습니다.",
     "위쪽 플레이어 기병(10번, 체력 3)을 다음 턴에 잡을 수 있다고 보고 그 옆으로 갔습니다(다음 턴 +382). 그런데 그 기병을 칠 수 있는 칸 "
     "(7, 11)·(8, 11)은 기병이 선 칸을 지나야 3걸음이고, 돌아가면 12걸음이 넘습니다. 실제로 닿는 대상만 세면 다음 턴 값은 +50이고 "
     "옆의 중장을 치는 수가 가장 높습니다.",
     {"phantom": {"target": 10, "cells": [[7, 11], [8, 11]]}}),
    ("X1", "P34", "rush", 1, 3, 4,
     "다음 적 턴에도 같은 중장이 그 자리에 그대로 서 있습니다. 한 걸음 옮기면 플레이어 중장(11번)을 칠 수 있었습니다.",
     "같은 기대(다음 턴 +382)가 그대로 남아 제자리가 최고점입니다. 플레이어 기병(10번)은 본진 옆에 그대로 있고, 칠 수 있는 칸으로 가는 길은 여전히 그 기병이 막고 있습니다.",
     {"phantom": {"target": 10, "cells": [[7, 11], [8, 11]]}}),
    ("X2", "P30", "plan8:c1", 3, 12, 14,
     "적 넷(포병 셋, 메인 직군 하나)이 혼자 남은 플레이어 메인(9번)을 두고 12라운드부터 20라운드까지 아무도 공격하지 않았고, 판은 시간 초과로 끝났습니다. "
     "포병(14번)은 두 칸만 다가가면 쏠 수 있었습니다.",
     "포병마다 '내가 들어가면 상대의 한 번뿐인 공격은 나에게 온다'로 봅니다(잃는 것 −330, 얻는 것 +124 + 공격 의지 +100). "
     "유닛 하나씩 한 턴만 보기 때문에, 넷이 함께 들어가면 이긴다는 것은 저울에 없습니다. 메인 직군(15번)은 외길에 선 제 편 포병(13번)에 막혀 있습니다.",
     {"blockers": [13]}),
    ("C2", "P33", "plan8:c1", 6, 9, 14,
     "적 메인 직군(14번)이 상대에게서 8걸음 떨어진 곳에서 움직이지 않았습니다. 같은 턴에 다른 적 유닛은 모두 전진했습니다.",
     "공격 칸으로 가는 다음 걸음 칸에 제 편 포병(13번)이 서 있었습니다. 메인 직군은 포병과 기병보다 먼저 두고(병종 순서), 걸음 지도는 유닛을 빼고 셉니다. "
     "그래서 돌아가는 칸은 걸음이 줄지 않아 점수가 같고, 동점이면 제자리입니다. 포병은 그 뒤에 자리를 비웠습니다.",
     {"blockers": [13]}),
    ("A1", "P34", "rush", 1, 1, 7,
     "첫 적 턴에 적 포병(7번)이 한 칸 옮기면 플레이어 기병과 중장을 한 번에 맞힐 수 있었는데, 쏘지 않고 뒤로 한 칸 물러났습니다.",
     "쏘는 칸은 상대 둘이 닿고 잡힐 수 있는 칸이라 잃는 것이 −465입니다. 얻는 것 +423과 공격 의지 +100을 더해도, 닿지 않는 뒤 칸(다음 턴 +161, 병종 자리 +200)에 31‰ 밀렸습니다.",
     {}),
    ("A1", "P30", "plan8:r0:c1", 5, 7, 17,
     "적 메인 직군(17번)이 바로 옆의 플레이어 중장(11번)을 칠 수 있었는데 치지 않고, 두 칸 뒤 구석으로 물러났습니다.",
     "서 있던 칸은 상대 둘이 닿고 잡힐 수 있는 칸입니다(잃는 것 −209). 치는 수는 얻는 것 +100 + 공격 의지 +100으로 41, 물러나는 수는 50이라 9‰ 차이로 물러났습니다. 체력은 14/20이었습니다.",
     {}),
    ("A2", "P27", "plan8:r0:c1", 2, 1, 1,
     "적 기병(1번)이 플레이어 중장(10번)을 칠 수 있는 칸으로 가지 않고, 아무도 치지 않는 가운데 칸으로 내려왔습니다.",
     "이번에 중장을 치면 얻는 것 +120 + 공격 의지 +100인데, 고른 칸에서는 다음 턴에 더 값진 대상을 칠 수 있다고 봤습니다(다음 턴 +500). "
     "기병은 도약하므로 걸음은 실제로 닿습니다. 다만 그 사이에 상대 턴이 있고, 고른 칸은 상대 넷이 닿는 칸입니다.",
     {}),
    ("A0", "P21", "rush", 7, 4, 12,
     "플레이어 중장(9번)이 적 본진 옆에 붙어 있는데, 세 칸 떨어진 적 포병(12번)이 쏘지 않고 서 있습니다.",
     "그 상대를 맞히는 조준이 모두 본진이나 제 편 기병에 번집니다. 제 편을 맞히는 공격은 조건(F1)으로 빠지므로 후보에 공격이 없었습니다.",
     {}),
    ("B1n", "P29", "plan8:c1", 2, 6, 14,
     "적 본진 바로 옆에 플레이어 중장(11번)이 있는데, 그 옆의 적 중장 둘(14번, 6번)이 모두 세 칸씩 아래로 떠났습니다.",
     "적 중장은 앞쪽(아래) 세 방향만 칩니다. 플레이어 중장의 위쪽 칸은 벽과 본진이라 설 수 없어, 이 상대를 칠 수 있는 칸이 판에 없습니다. "
     "칠 수 있는 칸이 있는 아래쪽 플레이어 메인 쪽으로 전진 +300을 받았습니다.",
     {}),
    ("C1", "P26", "plan8:r0:c1", 7, 12, 13,
     "적 중장 둘(13번, 15번)이 플레이어 메인(7번) 바로 옆에 붙어 선 채 공격하지 않습니다. 15번은 10~18라운드, 13번은 12~18라운드 동안 그대로였습니다.",
     "적 중장은 앞쪽(아래) 세 방향만 치는데 플레이어 메인의 위쪽 칸이 모두 벽이라, 판 어디에 서도 이 상대를 칠 수 없습니다. "
     "이런 유닛은 가장 가까운 상대 쪽으로 붙게 되어 있어(12-07 고침 2) 옆에 붙어 섭니다.",
     {}),
    ("B2n", "P24", "plan8:c1", 6, 3, 12,
     "체력이 가득한 적 중장(12번)이 공격 없이 본진 쪽으로 한 칸 물러났습니다.",
     "서 있던 칸은 상대 하나가 닿는 칸이고(잃는 것 −26) 한 칸 뒤는 닿지 않습니다. 이번 턴에 칠 수 있는 상대는 없었고, 26‰ 차이로 뒤 칸이 높았습니다.",
     {}),
]


def unit_row(unit):
    return {"id": unit.uid, "side": "P" if unit.side is Side.PLAYER else "E", "cat": unit.defn.category.name,
            "x": unit.cell[0], "y": unit.cell[1], "hp": unit.hp, "max": unit.max_hp}


def board(state):
    return {"units": [unit_row(u) for u in state.living()],
            "hq": [list(cell) for s in state.structures.values() if s.alive for cell in s.cells],
            "cliffs": [list(cell) for cell in sorted(state.cliffs)]}


def actions(start, segment):
    """그 적 턴의 적 유닛 이동·공격(자리까지)."""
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
                        "x": at[unit.uid][0], "y": at[unit.uid][1], "hits": hits})
    return out


def option(found: dict | None, label: str) -> dict | None:
    if found is None:
        return None
    return {"label": label, "cell": found["cell"], "move": found["move"], "attack": found["attack"],
            "total": found["total"], "terms": found["terms"]}


def main():
    rows = [json.loads(line) for line in Path(sys.argv[1]).read_text(encoding="utf-8").splitlines() if line]
    out = Path(sys.argv[2])
    made = []
    for code, stage, player, seed, round_, uid, see, why, extra in CASES:
        row = next(r for r in rows if (r["stage"], r["player"], r["seed"], r["round"], r["uid"]) == (stage, player, seed, round_, uid))
        if row["pattern"] != code:
            raise SystemExit(f"{stage} {player} {seed} {round_} {uid}: 꼴이 {row['pattern']}입니다({code}로 적었음)")
        record, turns = review_show.load_turns(row["enemy"], stage, player, seed)
        turn = next(t for t in turns if t.round == round_)
        start = turn.start
        definition = start.board.stage
        other = row.get("other")
        skipped = None
        if other is not None and other["attack"]:
            targets = [list(start.units[hit[0]].cell) for hit in other["hits"] if hit[0] in start.units and start.units[hit[0]].alive]
            skipped = {"from": other["cell"], "targets": targets}
        phantom = None
        if "phantom" in extra:
            phantom = {"target": list(start.units[extra["phantom"]["target"]].cell), "cells": extra["phantom"]["cells"]}
        again = row["recount"]["again"] if row.get("recount") and row["recount"]["changes"] else None
        if again is not None:
            again = {**again, "terms": {**again["terms"], "next": again["next_real"]}, "total": again["total_real"]}
        chosen = dict(row["chosen"])
        options = [option(chosen, "고른 수")]
        if again is not None:
            fixed = {**chosen, "terms": {**chosen["terms"], "next": row["recount"]["chosen_next_real"]}}
            fixed["total"] = sum(fixed["terms"].values())
            options += [option(fixed, "고른 수 — 실제로 닿는 대상만 센 다음 턴"), option(again, "다시 세면 가장 높은 수")]
        elif other is not None:
            options.append(option(other, {"A1": "가장 좋은 공격", "A2": "가장 좋은 공격", "X2": "가장 좋은 공격"}.get(code, "견준 수")))
        made.append({
            "code": code, "stage": stage, "player": player, "seed": seed, "round": round_, "uid": uid,
            "cat": row["cat"], "outcome": record["outcome"], "rounds": record["rounds"],
            "w": definition.width, "h": definition.height,
            "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain],
            "board": board(start), "actions": actions(start, turn.segment),
            "skipped": skipped, "phantom": phantom,
            "blockers": [list(start.units[b].cell) for b in extra.get("blockers", [])],
            "see": see, "why": why, "options": [o for o in options if o is not None],
        })
    used = []
    for case in made:
        if case["code"] not in used:
            used.append(case["code"])
    patterns = [{"code": code, "group": PATTERNS[code][0], "groupName": GROUP_NAME[PATTERNS[code][0]],
                 "name": PATTERNS[code][1], "short": f"({PATTERNS[code][0]}) {SHORT[code]}", "desc": PATTERNS[code][2]} for code in used]
    out.write_bytes(json.dumps({"patterns": patterns, "cases": made}, ensure_ascii=False, separators=(",", ":")).encode("utf-8"))
    sys.stdout.reconfigure(encoding="utf-8")
    print([(c["code"], c["stage"], c["round"], c["uid"], len(c["actions"])) for c in made])
    print("바이트", out.stat().st_size)


if __name__ == "__main__":
    main()
