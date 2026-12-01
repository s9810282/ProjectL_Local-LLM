"""계획 AI 내보내기의 다시 매김 진단(plan.made.rerank)을 읽는다(기믹 경고 읽기 계획 GF-0).

다시 매김 후보마다, 그 판에서 적 턴 끝과 플레이어 턴 끝을 엔진으로 지났을 때 죽는 우리(적) 유닛을 센다.
계획마다 한 줄: 후보별 선로 위 유닛 수, 두 경계까지의 사망 수, 고른 후보, 깊은 값.

사용(LLMTest에서):
    python core_port/decision_dump/rerank_read.py <내보내기 폴더> [-v]

-v를 주면 Fight 각본의 계획도 줄로 낸다(요약 수는 늘 모든 각본을 센다).
"""
from __future__ import annotations

import json
import sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
import core_compare  # noqa: E402  (선로 칸·내보내기 줄 읽기는 견주기 도구의 것을 쓴다)


def deaths(block, rails: set):
    """그 경계까지 죽은 적 유닛 [(번호, 죽기 전 칸, 선로/밖)]. 정산이 없으면 None."""
    if not block:
        return None
    return [(x["id"], tuple(x["cell"]), "선로" if tuple(x["cell"]) in rails else "밖")
            for x in block["changed"] if x["hpAfter"] <= 0 and x["owner"] == "Enemy"]


def main() -> int:
    folder = Path(sys.argv[1])
    verbose = "-v" in sys.argv[2:]
    summary = Counter()
    key_to_stage = {key: name for name, key in core_compare.stage_keys().items()}
    for text in core_compare.read_lines(folder, "decisions.jsonl"):
        line = json.loads(text)
        made = (line.get("plan") or {}).get("made")
        candidates = (made or {}).get("rerank") or []
        if not candidates:
            continue
        rails = core_compare.rail_cells(key_to_stage.get(line["stage"], ""))
        on_rail = [sum(tuple(u["cell"]) in rails for u in c["units"]) for c in candidates]
        enemy_end = [deaths(c["turnEnd"], rails) for c in candidates]
        player_end = [deaths(c["playerEnd"], rails) for c in candidates]
        counts = [len(d) if d is not None else -1 for d in player_end]
        summary["plans"] += 1
        if not any(player_end):
            continue
        known = [n for n in counts if n >= 0]
        chosen = next(i for i, c in enumerate(candidates) if c["chosen"])
        summary["plans_with_boundary_death"] += 1
        # 겹치지 않는 세 갈래: 후보가 모두 잃음 / 안 잃는 후보가 있고 고른 것도 안 잃음 / 안 잃는 후보가 있는데 고른 것이 잃음.
        if min(known) > 0:
            summary["all_candidates_lose"] += 1
            summary["all_lose_but_chosen_not_least"] += counts[chosen] > min(known)
        elif counts[chosen] > 0:
            summary["safe_exists_chosen_loses"] += 1
        else:
            summary["safe_exists_chosen_safe"] += 1
        if line["script"] != "Fight" or verbose:
            print(f"{line['stage']}/{line['script']}/r{line['round']}#{line['ordinal']} 선로 위 {on_rail} | 적 턴 끝 사망 "
                  f"{[len(d or []) for d in enemy_end]} | 플레이어 턴 끝까지 사망 {counts} | 고른 것 {chosen} | "
                  f"deep {[round(c['deep']) for c in candidates]}")
            print(f"     사망 자리(고른 것): {player_end[chosen]}")
    print(dict(summary))
    return 0


if __name__ == "__main__":
    sys.exit(main())
