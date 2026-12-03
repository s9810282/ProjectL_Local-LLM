"""모으는 턴의 이동이 "까닭 없는 후퇴"인지 센다(2026-12-03 사용자 눈 점검: "위험도 없고 적도 없는데 뒤로 가서 모이기만 함").
저장된 기록을 다시 돌려 읽기만 한다. 새 측정은 없다.

- 대상: 의도 층 2턴 상한 측정(IL-b, 360판)의 모으는 턴. 견줌: 같은 판의 기준(12-02)의 첫 적 턴(시작 판이 같다).
- 유닛: 턴 시작에 행동할 수 있고 공격·이동할 수 있는 적 유닛 가운데 턴 끝에 살아 있는 것.
- 거리: 턴 시작의 플레이어 유닛들까지 걷는 거리(가장 가까운 유닛). 뒤로 = 턴 끝 칸이 더 멀다.
- 위협: 턴 시작에 플레이어가 다음 턴에 (이동해서) 칠 수 있는 칸에 서 있었나.
사용(LLMTest에서): python results/playstyle/20261203_il_look2/il_retreat.py [프로세스 수]
"""
import json
from collections import Counter
from multiprocessing import Pool
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))

from sim.analysis import distance_field  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.playstyle import reach_table, replay_steps, threat_cells  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.targeting import Side  # noqa: E402

SIM = Path("results/sim")
RUSH, BASE = "20261203T050057Z_il_rush", "20261202T000516Z_ms_i025vb"


def files(prefix):
    return {path.name.split("__")[0] + "|" + "__".join(path.stem.split("__")[2:]): str(path)
            for folder in sorted(SIM.glob(prefix + "_g*")) if folder.is_dir() for path in (folder / "battles").glob("*.json")}


def unit_rows(turn, rally=None):
    start, end = turn.start, turn.end
    players = [p.cell for p in start.living(Side.PLAYER)]
    if not players:
        return []
    field = distance_field(start, players)
    threat = threat_cells(reach_table(start, Side.PLAYER))
    attackers = {e["uid"] for e in turn.segment if e["type"] in ("attack", "self_destruct")}
    rows = []
    for unit in start.living(Side.ENEMY):
        defn = unit.defn
        if unit.use is ActionUse.DEFERRED or not defn.can_attack or not defn.can_move or defn.move <= 0 or "bind" in unit.statuses:
            continue
        last = end.units[unit.uid]
        before, after = field.get(unit.cell), field.get(last.cell) if last.alive else None
        if before is None or after is None:
            continue
        rows.append({"threatened": unit.cell in threat, "before": before, "delta": after - before,
                     "attacked": unit.uid in attackers,
                     "rally_behind": None if rally is None else field.get(tuple(rally), before) > before})
    return rows


def analyze(job):
    key, rush_path, base_path = job
    out = {"gather_first": [], "gather_all": [], "base_first": []}
    data = json.loads(Path(rush_path).read_text(encoding="utf-8"))
    record = data["record"]
    table = {t["round"]: t for t in record["planner"]["enemy"]["intent"]["turns"]}
    turns, _, _ = replay_steps(initial_state(record), data["actions"][:-1])
    first_gather = False
    for index, turn in enumerate(turns):
        entry = table.get(turn.round)
        if entry is None or entry["phase"] != "gather":
            continue
        rows = unit_rows(turn, entry["rally"])
        out["gather_all"] += rows
        if index == 0:
            out["gather_first"] += rows
            first_gather = True
    if first_gather:
        data = json.loads(Path(base_path).read_text(encoding="utf-8"))
        turns, _, _ = replay_steps(initial_state(data["record"]), data["actions"][:-1])
        if turns:
            out["base_first"] += unit_rows(turns[0])
    return out


def show(label, rows):
    n = len(rows)
    if not n:
        print(f"{label}: 유닛 없음")
        return
    def part(sub, name):
        c = Counter("뒤로" if r["delta"] > 0 else "앞으로" if r["delta"] < 0 else "그대로" for r in sub)
        m = len(sub)
        back = [r["delta"] for r in sub if r["delta"] > 0]
        print(f"  {name} {m}명({m / n:.0%}): 뒤로 {c['뒤로']}({c['뒤로'] / m:.0%}) · 그대로 {c['그대로']}({c['그대로'] / m:.0%}) · "
              f"앞으로 {c['앞으로']}({c['앞으로'] / m:.0%})" + (f" · 뒤로 간 걸음 평균 {statistics.mean(back):.1f}" if back else ""))
    print(f"{label}: 유닛 {n}명, 공격한 유닛 {sum(r['attacked'] for r in rows)}명")
    part(rows, "전체")
    safe = [r for r in rows if not r["threatened"]]
    part(safe, "위협 밖에서 시작") if safe else None
    part([r for r in rows if r["threatened"]], "위협 안에서 시작") if len(safe) < n else None
    far = [r for r in safe if r["before"] >= 6]
    part(far, "위협 밖이고 가장 가까운 플레이어까지 6걸음 이상") if far else None
    back = [r for r in rows if r["delta"] > 0]
    if back:
        gaps = sorted(r["before"] for r in back)
        count = Counter(min(g, 7) for g in gaps)
        print(f"  뒤로 간 유닛 {len(back)}명이 출발할 때 가장 가까운 플레이어까지: 중앙 {statistics.median(gaps):g}걸음 · "
              + " · ".join(f"{g}{'걸음 이상' if g == 7 else '걸음'} {count[g]}" for g in sorted(count))
              + f" · 3걸음 이상 {sum(g >= 3 for g in gaps) / len(gaps):.0%}")
    known = [r for r in rows if r["rally_behind"] is not None]
    if known:
        print(f"  집결 칸이 그 유닛보다 플레이어에서 먼 쪽(뒤)에 있던 유닛: {sum(r['rally_behind'] for r in known)}/{len(known)} = "
              f"{sum(r['rally_behind'] for r in known) / len(known):.0%}")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    rush, base = files(RUSH), files(BASE)
    jobs = [(key, rush[key], base[key]) for key in sorted(rush)]
    with Pool(int(sys.argv[1]) if len(sys.argv) > 1 else 4) as pool:
        results = pool.map(analyze, jobs, chunksize=4)
    merged = {name: [row for r in results for row in r[name]] for name in ("gather_first", "base_first", "gather_all")}
    print(f"판 {len(jobs)}, 첫 적 턴이 모으기였던 판 {sum(bool(r['gather_first']) for r in results)}")
    show("[1] 첫 적 턴 — 의도 층(모으기)", merged["gather_first"])
    show("[2] 같은 판의 첫 적 턴 — 기준", merged["base_first"])
    show("[3] 모으는 턴 전부 — 의도 층", merged["gather_all"])
